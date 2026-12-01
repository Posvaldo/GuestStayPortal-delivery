namespace GuestStayPortal.Web.Shared.Database.Entities;

public class ServiceDateBlock
{
    public Guid Id { get; set; }

    public Guid ServiceId { get; set; }

    public DateOnly BlockedDate { get; set; }

    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
