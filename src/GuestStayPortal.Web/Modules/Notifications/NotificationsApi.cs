namespace GuestStayPortal.Web.Modules.Notifications;

/// <summary>What the host is told about. No PayPal ids, tokens or response bodies ever go in here.</summary>
public sealed record NotificationContent(
    string EventType,
    string PropertyName,
    string ReservationCode,
    string? GuestFirstName,
    string? ServiceName,
    decimal? Amount);

public interface INotificationService
{
    /// <summary>
    /// Emails every administrator who has the event enabled. Best effort: a delivery failure is audited and never
    /// thrown, so a payment or a page never breaks because of an email. Only cancellation propagates.
    /// </summary>
    Task NotifyAsync(NotificationContent content, CancellationToken ct);
}

public interface IAccountMailer
{
    /// <summary>Best effort: a delivery failure is logged and never thrown. Only cancellation propagates.</summary>
    Task SendPasswordResetLinkAsync(string to, string link, TimeSpan validFor, CancellationToken ct);

    /// <summary>Tells the administrator the password changed, so an unexpected change gets noticed.</summary>
    Task SendPasswordChangedAsync(string to, CancellationToken ct);
}

public interface INotificationPreferences
{
    /// <summary>One entry per known event type; an event with no stored preference is enabled.</summary>
    Task<IReadOnlyDictionary<string, bool>> GetAsync(Guid adminUserId, CancellationToken ct);

    /// <summary><c>AppError(Validation)</c> for an event type that is not one of <c>NotificationEvents.All</c>.</summary>
    Task SetAsync(Guid adminUserId, string eventType, bool enabled, CancellationToken ct);
}

/// <summary>Event types the host can switch on or off; also the <c>NotificationPreference.EventType</c> values.</summary>
public static class NotificationEvents
{
    public const string PaymentCaptured = "payment.captured";
    public const string PaymentDuplicate = "payment.duplicate";
    public const string PaymentUncertain = "payment.uncertain";
    public const string WebhookDispute = "webhook.dispute";

    public static IReadOnlyList<string> All { get; } =
        [PaymentCaptured, PaymentDuplicate, PaymentUncertain, WebhookDispute];
}
