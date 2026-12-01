namespace GuestStayPortal.Web.Shared.Database.Entities;

public class AdminUser
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string PasswordHash { get; set; }

    /// <summary>Where notifications go instead of <see cref="Email"/>. Null keeps using the login email.</summary>
    public string? NotificationEmail { get; set; }

    /// <summary>Comma-separated addresses Resend also copies on every notification. Null sends to no one.</summary>
    public string? NotificationCc { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
