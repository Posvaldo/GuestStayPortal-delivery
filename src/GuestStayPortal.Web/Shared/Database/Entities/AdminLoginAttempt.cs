namespace GuestStayPortal.Web.Shared.Database.Entities;

/// <summary>Persistent record behind the admin login rate limit.</summary>
public class AdminLoginAttempt
{
    public Guid Id { get; set; }

    /// <summary>HMAC of the client identifier; never the raw IP address.</summary>
    public required string IdentifierHash { get; set; }

    public DateTimeOffset AttemptedAt { get; set; }

    public bool Succeeded { get; set; }
}
