namespace GuestStayPortal.Web.Shared.Database.Entities;

public class ServiceOrder
{
    public Guid Id { get; set; }

    public Guid ReservationId { get; set; }

    /// <summary>Denormalized: each MVP order has a single line.</summary>
    public ServiceType ServiceType { get; set; }

    public OrderStatus Status { get; set; }

    public string Currency { get; set; } = "USD";

    public decimal Subtotal { get; set; }

    public decimal Total { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
