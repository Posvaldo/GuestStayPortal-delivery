namespace GuestStayPortal.Web.Shared.Database.Entities;

public class ReservationChange
{
    public Guid Id { get; set; }

    public Guid ReservationId { get; set; }

    public required string ChangedBy { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    public required string Field { get; set; }

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }
}
