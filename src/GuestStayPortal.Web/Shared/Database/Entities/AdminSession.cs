namespace GuestStayPortal.Web.Shared.Database.Entities;

public class AdminSession
{
    public Guid Id { get; set; }

    public Guid AdminUserId { get; set; }

    public required string TokenHash { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>"Keep me signed in": lives until <c>ExpiresAt</c> with no idle limit.</summary>
    public bool IsPersistent { get; set; }
}
