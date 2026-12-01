namespace GuestStayPortal.Web.Shared.Database.Entities;

/// <summary>One emailed password-reset link. Only the hash of the token is stored; a link works once.</summary>
public class AdminPasswordReset
{
    public Guid Id { get; set; }

    public Guid AdminUserId { get; set; }

    public required string TokenHash { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
