using System.Security.Cryptography;
using System.Text;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.GuestAccess.Domain;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Security;
using GuestStayPortal.Web.Shared.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.GuestAccess.Infrastructure;

internal sealed class GuestAccessService(
    PortalDbContext db,
    IPropertyService properties,
    IReservationService reservations,
    IAuditLog audit,
    TimeProvider clock,
    IOptions<SecurityOptions> security,
    IOptions<GuestAccessOptions> guestAccess) : IGuestAccess
{
    private const string InvalidData = "No encontramos ninguna reserva con esos datos.";
    private const string TooManyAttempts = "Demasiados intentos. Espera unos minutos e inténtalo de nuevo.";

    public async Task<GuestLoginResult> AccessAsync(
        Guid propertyId, GuestAccessInput input, string clientIdentifier, CancellationToken ct)
    {
        var options = guestAccess.Value;
        var identifierHash = IdentifierHash(clientIdentifier);
        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // One lock per property: it serializes both the property-wide and the per-identifier counts.
        var lockName = $"guest-access:{propertyId}";
        await db.Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000",
            ct);

        var windowStart = now.AddMinutes(-options.WindowMinutes);
        var attemptsInWindow = db.GuestAccessAttempts.Where(a => a.PropertyId == propertyId && a.AttemptedAt > windowStart);
        var propertyFailures = await attemptsInWindow.CountAsync(a => !a.Succeeded, ct);
        var identifierFailures = await attemptsInWindow.CountAsync(a => !a.Succeeded && a.IdentifierHash == identifierHash, ct);
        if (propertyFailures >= options.MaxFailuresPerProperty || identifierFailures >= options.MaxFailuresPerIdentifier)
        {
            throw new AppError(ErrorCode.RateLimited, TooManyAttempts);
        }

        var normalizedCode = Normalizer.Code(input.ConfirmationCode);
        var reservation = await reservations.FindByConfirmationCodeAsync(propertyId, normalizedCode, ct);
        var matches = reservation is not null
            && reservation.Status == ReservationStatus.Confirmed
            && Normalizer.Name(reservation.GuestFirstName) == Normalizer.Name(input.GuestFirstName)
            && Normalizer.Name(reservation.GuestLastName) == Normalizer.Name(input.GuestLastName);

        (DateTimeOffset StartUtc, DateTimeOffset EndUtcExclusive) window = default;
        if (matches)
        {
            var property = await properties.GetAsync(ct);
            window = AccessWindow.Of(reservation!.CheckInLocal, reservation.CheckOutLocal, property!.Timezone);
            matches = AccessWindow.IsOpen(window.StartUtc, window.EndUtcExclusive, now);
        }

        db.GuestAccessAttempts.Add(new GuestAccessAttempt { PropertyId = propertyId, IdentifierHash = identifierHash, AttemptedAt = now, Succeeded = matches });

        if (!matches)
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            throw new AppError(ErrorCode.Unauthenticated, InvalidData);
        }

        var (token, tokenHash) = SessionToken.Create();
        var expiresAt = Min(now.AddHours(options.SessionHours), window.EndUtcExclusive);
        var session = new GuestSession
        {
            ReservationId = reservation!.Id,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            CreatedAt = now,
        };
        db.GuestSessions.Add(session);
        audit.Add(new AuditEntry(ActorType.Guest, reservation.Id.ToString(), "guest.access", "GuestSession", session.Id.ToString()));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new GuestLoginResult(token, expiresAt);
    }

    public async Task<GuestIdentity?> ValidateAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var tokenHash = SessionToken.HashOf(token);
        var session = await db.GuestSessions.SingleOrDefaultAsync(s => s.TokenHash == tokenHash && s.RevokedAt == null, ct);
        if (session is null || clock.GetUtcNow() >= session.ExpiresAt)
        {
            return null;
        }

        // Defense in depth: an explicit revoke already runs on edit/cancel (Pages/Admin/Reservations),
        // but a stale session must not keep working if that path were ever missed.
        var reservation = await reservations.GetAsync(session.ReservationId, ct);
        if (reservation is null || reservation.Status != ReservationStatus.Confirmed)
        {
            return null;
        }

        return new GuestIdentity(session.ReservationId, reservation.GuestFirstName);
    }

    public async Task LogoutAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var tokenHash = SessionToken.HashOf(token);
        var session = await db.GuestSessions.SingleOrDefaultAsync(s => s.TokenHash == tokenHash && s.RevokedAt == null, ct);
        if (session is null)
        {
            return;
        }

        session.RevokedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeSessionsAsync(Guid reservationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var revoked = await db.GuestSessions
            .Where(s => s.ReservationId == reservationId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);

        if (revoked > 0)
        {
            audit.Add(new AuditEntry(ActorType.System, null, "guest.sessions_revoked", "Reservation", reservationId.ToString()));
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, GuestAccessSummary>> AccessSummaryAsync(
        IReadOnlyCollection<Guid> reservationIds, CancellationToken ct)
    {
        if (reservationIds.Count == 0)
        {
            return new Dictionary<Guid, GuestAccessSummary>();
        }

        var ids = reservationIds.Select(id => id.ToString()).ToArray();
        var summaries = await audit.SummarizeAsync(ActorType.Guest, "guest.access", ids, ct);
        return reservationIds
            .Where(id => summaries.ContainsKey(id.ToString()))
            .ToDictionary(id => id, id =>
            {
                var s = summaries[id.ToString()];
                return new GuestAccessSummary(s.FirstAt, s.LastAt, s.Count);
            });
    }

    /// <summary>The raw client identifier (an IP address) is never stored, only its keyed hash.</summary>
    private string IdentifierHash(string clientIdentifier)
    {
        var key = Encoding.UTF8.GetBytes(security.Value.AccessHmacSecret);
        var data = Encoding.UTF8.GetBytes($"guest-access|{clientIdentifier}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, data));
    }

    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
