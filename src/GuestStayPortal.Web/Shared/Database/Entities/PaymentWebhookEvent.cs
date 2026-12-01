namespace GuestStayPortal.Web.Shared.Database.Entities;

public class PaymentWebhookEvent
{
    public Guid Id { get; set; }

    public required string ProviderEventId { get; set; }

    public required string EventType { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public WebhookProcessingStatus ProcessingStatus { get; set; }
}
