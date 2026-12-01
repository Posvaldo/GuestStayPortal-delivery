namespace GuestStayPortal.Web.Shared.Database.Entities;

public class Reservation
{
    public Guid Id { get; set; }

    public Guid PropertyId { get; set; }

    public required string GuestFirstName { get; set; }

    public required string GuestLastName { get; set; }

    /// <summary>Original text, kept for display.</summary>
    public required string ConfirmationCode { get; set; }

    public required string ConfirmationCodeNormalized { get; set; }

    public required string FirstNameNormalized { get; set; }

    public required string LastNameNormalized { get; set; }

    public DateTimeOffset CheckIn { get; set; }

    public DateTimeOffset CheckOut { get; set; }

    public ReservationStatus Status { get; set; }

    public ReservationSource Source { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
