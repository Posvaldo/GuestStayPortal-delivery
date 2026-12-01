using System.Security.Cryptography;
using System.Text;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Auth.Domain;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Security;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Auth.Infrastructure;

internal sealed class AdminAuthService(
    PortalDbContext db,
    IAuditLog audit,
    TimeProvider clock,
    IOptions<SecurityOptions> security,
    IOptions<AdminSessionOptions> session) : IAdminAuth
{
    private const string InvalidCredentials = "Correo o contraseña incorrectos.";
    private const string TooManyAttempts = "Demasiados intentos. Espera unos minutos e inténtalo de nuevo.";

    private static readonly TimeSpan LastSeenResolution = TimeSpan.FromSeconds(60);

    // Verified when the user does not exist, so both outcomes cost the same time.
    private static readonly Lazy<string> DummyHash = new(() => PasswordHasher.Hash(Guid.NewGuid().ToString()));

    private const string InvalidResetLink = "El enlace no es válido o ya caducó.";
    private static readonly TimeSpan ResetValidity = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ResetWindow = TimeSpan.FromMinutes(15);
    private const int ResetMaxPerWindow = 3;

    public async Task<LoginResult> LoginAsync(
        string email, string password, string clientIdentifier, CancellationToken ct, bool rememberMe = false)
    {
        var options = session.Value;
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var identifierHash = IdentifierHash(clientIdentifier);
        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Serializes attempts of one identifier, so concurrent requests cannot outrun the limit.
        var lockName = $"admin-login:{identifierHash}";
        await db.Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000",
            ct);

        var windowStart = now.AddMinutes(-options.LoginWindowMinutes);
        var attempts = db.AdminLoginAttempts.Where(a => a.IdentifierHash == identifierHash && a.AttemptedAt > windowStart);
        var lastSuccess = await attempts.Where(a => a.Succeeded).MaxAsync(a => (DateTimeOffset?)a.AttemptedAt, ct);
        var countFrom = lastSuccess ?? windowStart;
        var failures = await attempts.CountAsync(a => !a.Succeeded && a.AttemptedAt > countFrom, ct);
        if (failures >= options.LoginMaxFailures)
        {
            throw new AppError(ErrorCode.RateLimited, TooManyAttempts);
        }

        var user = await db.AdminUsers.SingleOrDefaultAsync(u => u.Email == normalizedEmail, ct);
        var passwordMatches = PasswordHasher.Verify(password, user?.PasswordHash ?? DummyHash.Value);
        var attempt = new AdminLoginAttempt { IdentifierHash = identifierHash, AttemptedAt = now, Succeeded = false };
        db.AdminLoginAttempts.Add(attempt);

        if (user is not { IsActive: true } || !passwordMatches)
        {
            audit.Add(new AuditEntry(ActorType.System, null, "admin.login_failed", "AdminUser", null));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            throw new AppError(ErrorCode.Unauthenticated, InvalidCredentials);
        }

        attempt.Succeeded = true;
        var (token, tokenHash) = SessionToken.Create();
        var adminSession = new AdminSession
        {
            AdminUserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = rememberMe ? now.AddDays(options.RememberDays) : now.AddHours(options.SessionHours),
            LastSeenAt = now,
            CreatedAt = now,
            IsPersistent = rememberMe,
        };
        db.AdminSessions.Add(adminSession);
        audit.Add(new AuditEntry(ActorType.Admin, user.Id.ToString(), "admin.login", "AdminSession", adminSession.Id.ToString()));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new LoginResult(token, adminSession.ExpiresAt, rememberMe);
    }

    public async Task<AdminIdentity?> ValidateAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var tokenHash = SessionToken.HashOf(token);
        var found = await (
            from s in db.AdminSessions
            join u in db.AdminUsers on s.AdminUserId equals u.Id
            where s.TokenHash == tokenHash && s.RevokedAt == null && u.IsActive
            select new { Session = s, u.Email }).SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var idleLimit = TimeSpan.FromMinutes(session.Value.SessionIdleMinutes);
        if (now >= found.Session.ExpiresAt || (!found.Session.IsPersistent && now - found.Session.LastSeenAt > idleLimit))
        {
            return null;
        }

        if (now - found.Session.LastSeenAt > LastSeenResolution)
        {
            found.Session.LastSeenAt = now;
            await db.SaveChangesAsync(ct);
        }

        return new AdminIdentity(found.Session.AdminUserId, found.Email, found.Session.Id);
    }

    public async Task<PasswordResetTicket?> CreatePasswordResetAsync(string email, CancellationToken ct)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await db.AdminUsers.SingleOrDefaultAsync(u => u.Email == normalizedEmail && u.IsActive, ct);
        if (user is null)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var since = now - ResetWindow;
        if (await db.AdminPasswordResets.CountAsync(r => r.AdminUserId == user.Id && r.CreatedAt > since, ct) >= ResetMaxPerWindow)
        {
            return null;
        }

        // shortcut: the unknown-email path is faster than this one (it skips the write and the email), so response time
        // can tell them apart; equalize it if that ever matters for more than one administrator.
        await db.AdminPasswordResets
            .Where(r => r.AdminUserId == user.Id && r.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.UsedAt, now), ct);
        var (token, tokenHash) = SessionToken.Create();
        db.AdminPasswordResets.Add(new AdminPasswordReset
        {
            AdminUserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = now + ResetValidity,
            CreatedAt = now,
        });
        audit.Add(new AuditEntry(ActorType.System, null, "admin.password_reset_requested", "AdminUser", user.Id.ToString()));
        await db.SaveChangesAsync(ct);
        return new PasswordResetTicket(user.Email, token, ResetValidity);
    }

    public async Task<string> ResetPasswordAsync(string token, string newPassword, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            throw new AppError(ErrorCode.Validation, InvalidResetLink);
        }

        var tokenHash = SessionToken.HashOf(token);
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var reset = await db.AdminPasswordResets.SingleOrDefaultAsync(
            r => r.TokenHash == tokenHash && r.UsedAt == null && r.ExpiresAt > now, ct);
        var user = reset is null
            ? null
            : await db.AdminUsers.SingleOrDefaultAsync(u => u.Id == reset.AdminUserId && u.IsActive, ct);
        if (reset is null || user is null)
        {
            throw new AppError(ErrorCode.Validation, InvalidResetLink);
        }

        if (PasswordPolicy.Check(newPassword) is { } weak)
        {
            throw new AppError(ErrorCode.Validation, weak);
        }

        // Burns the link atomically: of two concurrent uses only one updates the row.
        var claimed = await db.AdminPasswordResets
            .Where(r => r.Id == reset.Id && r.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.UsedAt, now), ct);
        if (claimed != 1)
        {
            throw new AppError(ErrorCode.Validation, InvalidResetLink);
        }

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        user.UpdatedAt = now;
        await db.AdminSessions
            .Where(s => s.AdminUserId == user.Id && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        audit.Add(new AuditEntry(ActorType.System, null, "admin.password_reset", "AdminUser", user.Id.ToString()));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return user.Email;
    }

    public async Task ChangePasswordAsync(
        Guid adminUserId, Guid currentSessionId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await db.AdminUsers.SingleOrDefaultAsync(u => u.Id == adminUserId && u.IsActive, ct)
            ?? throw new AppError(ErrorCode.Unauthenticated, InvalidCredentials);
        if (!PasswordHasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new AppError(ErrorCode.Unauthenticated, "La contraseña actual no es correcta.");
        }

        if (PasswordPolicy.Check(newPassword) is { } weak)
        {
            throw new AppError(ErrorCode.Validation, weak);
        }

        var now = clock.GetUtcNow();
        user.PasswordHash = PasswordHasher.Hash(newPassword);
        user.UpdatedAt = now;
        await db.AdminSessions
            .Where(s => s.AdminUserId == user.Id && s.Id != currentSessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        audit.Add(new AuditEntry(ActorType.Admin, user.Id.ToString(), "admin.password_changed", "AdminUser", user.Id.ToString()));
        await db.SaveChangesAsync(ct);
    }

    public async Task LogoutAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var tokenHash = SessionToken.HashOf(token);
        var adminSession = await db.AdminSessions.SingleOrDefaultAsync(s => s.TokenHash == tokenHash && s.RevokedAt == null, ct);
        if (adminSession is null)
        {
            return;
        }

        adminSession.RevokedAt = clock.GetUtcNow();
        audit.Add(new AuditEntry(
            ActorType.Admin, adminSession.AdminUserId.ToString(), "admin.logout", "AdminSession", adminSession.Id.ToString()));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The raw client identifier (an IP address) is never stored, only its keyed hash.</summary>
    private string IdentifierHash(string clientIdentifier)
    {
        var key = Encoding.UTF8.GetBytes(security.Value.AccessHmacSecret);
        var data = Encoding.UTF8.GetBytes($"admin-login|{clientIdentifier}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, data));
    }
}
