namespace GuestStayPortal.Web.Shared.Database.Entities;

public class NotificationPreference
{
    public Guid Id { get; set; }

    public Guid AdminUserId { get; set; }

    public required string EventType { get; set; }

    public bool Enabled { get; set; }
}
