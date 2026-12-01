namespace GuestStayPortal.Web.Modules.Auth;

public sealed record AdminIdentity(Guid AdminUserId, string Email, Guid SessionId);

/// <summary>The token goes to the client once; the server keeps only its hash.</summary>
public sealed record LoginResult(string Token, DateTimeOffset ExpiresAt, bool Persistent = false);

/// <summary>The raw token exists only here, to be put in the emailed link; the database keeps its hash.</summary>
public sealed record PasswordResetTicket(string Email, string Token, TimeSpan ValidFor);

public interface IAdminAuth
{
    /// <summary>
    /// Throws <c>AppError(Unauthenticated)</c> with one generic message for any wrong credential,
    /// and <c>AppError(RateLimited)</c> when the client identifier has failed too often.
    /// <paramref name="rememberMe"/> makes a long session (<c>Admin:RememberDays</c>) with no idle limit.
    /// </summary>
    Task<LoginResult> LoginAsync(
        string email, string password, string clientIdentifier, CancellationToken ct, bool rememberMe = false);

    /// <summary>
    /// A one-use reset link, valid 30 minutes; a new one cancels the previous. Null (never an error) when the email
    /// is not an active administrator or too many links were asked for, so the caller answers the same either way.
    /// </summary>
    Task<PasswordResetTicket?> CreatePasswordResetAsync(string email, CancellationToken ct);

    /// <summary>
    /// Sets the new password, burns the link and closes every session. Returns the administrator's email.
    /// <c>AppError(Validation)</c> for an unknown, used or expired link, or a password that breaks the policy
    /// (the link stays usable in that case).
    /// </summary>
    Task<string> ResetPasswordAsync(string token, string newPassword, CancellationToken ct);

    /// <summary>
    /// <c>AppError(Unauthenticated)</c> when the current password is wrong, <c>AppError(Validation)</c> for a weak new
    /// one. Closes every session except the one making the change.
    /// </summary>
    Task ChangePasswordAsync(Guid adminUserId, Guid currentSessionId, string currentPassword, string newPassword, CancellationToken ct);

    /// <summary>Null when the session is unknown, revoked, expired, idle for too long or its user is inactive.</summary>
    Task<AdminIdentity?> ValidateAsync(string token, CancellationToken ct);

    Task LogoutAsync(string token, CancellationToken ct);
}

public interface IAdminBootstrap
{
    /// <summary>Creates the first administrator from configuration, if configured and none exists.</summary>
    Task RunAsync(CancellationToken ct);
}

/// <summary><paramref name="NotificationEmail"/> and <paramref name="NotificationCc"/> are null when not configured;
/// callers that send mail fall back to <paramref name="Email"/> and send no copy.</summary>
public sealed record AdminContact(Guid Id, string Email, string? NotificationEmail, string? NotificationCc);

public interface IAdminDirectory
{
    /// <summary>Active administrators, by email. Used to decide who gets notifications.</summary>
    Task<IReadOnlyList<AdminContact>> ListAsync(CancellationToken ct);

    /// <summary>Null if the administrator does not exist.</summary>
    Task<AdminContact?> GetAsync(Guid adminUserId, CancellationToken ct);

    /// <summary>
    /// Where this administrator's own notifications go. <c>AppError(Validation)</c> for a malformed address in
    /// either field (<paramref name="notificationCc"/> is comma-separated). An empty value clears the field.
    /// </summary>
    Task SetNotificationContactAsync(Guid adminUserId, string? notificationEmail, string? notificationCc, CancellationToken ct);
}
