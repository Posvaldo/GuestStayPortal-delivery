using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Auth.Domain;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Auth.Infrastructure;

internal sealed class AdminBootstrap(
    PortalDbContext db,
    IAuditLog audit,
    TimeProvider clock,
    IOptions<AdminBootstrapOptions> options,
    ILogger<AdminBootstrap> logger) : IAdminBootstrap
{
    public const int MinPasswordLength = 12;

    public async Task RunAsync(CancellationToken ct)
    {
        var email = options.Value.Email?.Trim().ToLowerInvariant();
        var password = options.Value.Password;

        // Not configured: the usual case after the first start. The database is not even queried.
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            return;
        }

        if (await db.AdminUsers.AnyAsync(ct))
        {
            if (options.Value.ForcePasswordReset)
            {
                await ForceResetAsync(email, password, ct);
                return;
            }

            logger.LogWarning(
                "An administrator already exists; Admin:BootstrapEmail and Admin:BootstrapPassword are ignored. Remove them from the configuration.");
            return;
        }

        // Messages name the key, never the value.
        if (!email.Contains('@'))
        {
            throw new InvalidOperationException("Admin:BootstrapEmail must be an email address.");
        }

        if (password.Length < MinPasswordLength)
        {
            throw new InvalidOperationException($"Admin:BootstrapPassword must have at least {MinPasswordLength} characters.");
        }

        var now = clock.GetUtcNow();
        var user = new AdminUser
        {
            Email = email,
            PasswordHash = PasswordHasher.Hash(password),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.AdminUsers.Add(user);
        audit.Add(new AuditEntry(ActorType.System, null, "admin.bootstrap", "AdminUser", user.Id.ToString()));
        await db.SaveChangesAsync(ct);
        logger.LogInformation(
            "First administrator created. Remove Admin:BootstrapEmail and Admin:BootstrapPassword from the configuration.");
    }

    /// <summary>Emergency exit for a forgotten password when the email reset cannot be used. Needs access to the server.</summary>
    private async Task ForceResetAsync(string email, string password, CancellationToken ct)
    {
        if (password.Length < MinPasswordLength)
        {
            throw new InvalidOperationException($"Admin:BootstrapPassword must have at least {MinPasswordLength} characters.");
        }

        var user = await db.AdminUsers.SingleOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            logger.LogWarning("Admin:ForcePasswordReset is set but no administrator has the email in Admin:BootstrapEmail; nothing changed.");
            return;
        }

        var now = clock.GetUtcNow();
        user.PasswordHash = PasswordHasher.Hash(password);
        user.UpdatedAt = now;
        await db.AdminSessions
            .Where(s => s.AdminUserId == user.Id && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        audit.Add(new AuditEntry(ActorType.System, null, "admin.password_reset_cli", "AdminUser", user.Id.ToString()));
        await db.SaveChangesAsync(ct);
        logger.LogInformation(
            "Administrator password replaced from configuration. Remove Admin:ForcePasswordReset, Admin:BootstrapEmail and Admin:BootstrapPassword.");
    }
}

/// <summary>Runs the bootstrap once, when the application starts.</summary>
internal sealed class AdminBootstrapHostedService(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAdminBootstrap>().RunAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
