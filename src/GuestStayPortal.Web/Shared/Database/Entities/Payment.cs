namespace GuestStayPortal.Web.Shared.Database.Entities;

public class Payment
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public PaymentProvider Provider { get; set; }

    public string? ProviderOrderId { get; set; }

    public string? ProviderCaptureId { get; set; }

    public PaymentStatus Status { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public required string IdempotencyKey { get; set; }

    public DateTimeOffset? CapturedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
