namespace GuestStayPortal.Web.Modules.GuestAccess;

public sealed record GuestAccessInput(string GuestFirstName, string GuestLastName, string ConfirmationCode);

/// <summary>The token goes to the client once; the server keeps only its hash.</summary>
public sealed record GuestLoginResult(string Token, DateTimeOffset ExpiresAt);

public sealed record GuestIdentity(Guid ReservationId, string GuestFirstName);

/// <summary>Every successful entry to the guest portal for one reservation.</summary>
public sealed record GuestAccessSummary(DateTimeOffset FirstAccessAt, DateTimeOffset LastAccessAt, int Count);

public interface IGuestAccess
{
    /// <summary>
    /// Throws <c>AppError(Unauthenticated)</c> with one generic message for any failure (wrong
    /// data, cancelled reservation, outside the access window), and <c>AppError(RateLimited)</c>
    /// when the per-identifier or per-property limit was reached.
    /// </summary>
    Task<GuestLoginResult> AccessAsync(Guid propertyId, GuestAccessInput input, string clientIdentifier, CancellationToken ct);

    /// <summary>Null when the session is unknown, revoked, expired, or its reservation is no longer confirmed.</summary>
    Task<GuestIdentity?> ValidateAsync(string token, CancellationToken ct);

    Task LogoutAsync(string token, CancellationToken ct);

    /// <summary>Revokes every active guest session of that reservation. Called by the admin pages after an edit or a cancellation.</summary>
    Task RevokeSessionsAsync(Guid reservationId, CancellationToken ct);

    /// <summary>
    /// One row per reservation that has at least one successful access; reservations that were
    /// never entered are absent from the result. A single aggregated query over all given ids.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, GuestAccessSummary>> AccessSummaryAsync(IReadOnlyCollection<Guid> reservationIds, CancellationToken ct);
}
