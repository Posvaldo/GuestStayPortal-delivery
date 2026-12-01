using GuestStayPortal.Web.Modules.Payments.Domain;
using GuestStayPortal.Web.Shared.Database.Entities;

namespace GuestStayPortal.Web.Modules.Payments;

// Public surface of the Payments module.

/// <summary>What the guest sees after trying to pay.</summary>
public abstract record PaymentOutcome
{
    /// <summary>PayPal captured the money and every order is paid.</summary>
    public sealed record Paid : PaymentOutcome;

    /// <summary>The money may have moved but is not verified yet: "Estamos verificando tu pago".</summary>
    public sealed record Verifying : PaymentOutcome;

    /// <summary>Nothing was charged; <paramref name="Reason"/> is safe to show.</summary>
    public sealed record Rejected(string Reason) : PaymentOutcome;
}

/// <summary>Guest payments with PayPal. Amounts always come from the stored orders, never from the client.</summary>
public interface IPaymentService
{
    /// <summary>
    /// The PayPal order id to approve for these orders (all payable, see <c>IOrderService.GetPayableAsync</c>). Reuses the
    /// live PayPal order created for exactly these orders. <c>AppError(Conflict)</c> while a previous payment of one of
    /// them is being verified; <c>BusinessRule</c> when PayPal cannot be reached (nothing is stored then).
    /// </summary>
    Task<string> CreateAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct);

    /// <summary>
    /// Captures the approved PayPal order and, once verified, marks its payments captured and its orders paid in one
    /// transaction. <c>AppError(NotFound)</c> when the PayPal order is not one of this reservation's payments.
    /// </summary>
    Task<PaymentOutcome> CaptureAsync(Guid reservationId, string paypalOrderId, CancellationToken ct);

    /// <summary>
    /// For these orders' payments still created or approved after 2 minutes, reads each PayPal order once and applies
    /// the same verification as <see cref="CaptureAsync"/>, without ever capturing. Ids of other reservations are ignored.
    /// </summary>
    Task ReconcileAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct);

    /// <summary>
    /// A PayPal webhook delivery, body exactly as received. Only a verified <c>PAYMENT.CAPTURE.COMPLETED</c> settles,
    /// by reading the PayPal order and applying the same verification as <see cref="CaptureAsync"/>; the payload's
    /// amounts are never trusted. Throws on a transient failure (the event stays retryable, PayPal must retry).
    /// </summary>
    Task<WebhookResult> HandleWebhookAsync(IReadOnlyDictionary<string, string> headers, string rawBody, CancellationToken ct);

    /// <summary>
    /// What the guest page must explain about each of these orders beyond pending or paid. Only orders of this
    /// reservation appear in the result.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, PaymentState>> GetStatesAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct);
}

public enum PaymentState
{
    /// <summary>No payment, one not approved yet, or a captured one (the order itself says "paid").</summary>
    None,

    /// <summary>The payer approved and the outcome is not confirmed yet: it resolves by itself.</summary>
    Verifying,

    /// <summary>The payment failed verification; the host has to look at it, and the guest cannot start another.</summary>
    Declined,
}

public enum WebhookResult
{
    /// <summary>Applied (or there was nothing left to apply).</summary>
    Processed,

    /// <summary>This event id was already processed or ignored; nothing was done.</summary>
    Duplicate,

    /// <summary>Genuine but not about one of our captures; stored when it has an id, no state changed.</summary>
    Ignored,

    /// <summary>PayPal did not confirm the signature; nothing was stored.</summary>
    InvalidSignature,

    /// <summary>No <c>PayPal:WebhookId</c> configured, so no delivery can be verified.</summary>
    NotConfigured,
}

/// <summary>Thin port over the PayPal REST API; lets the service be tested without HTTP.</summary>
public interface IPaymentGateway
{
    Task<PayPalOrder> CreateOrderAsync(string requestId, IReadOnlyList<PayPalUnitRequest> units, CancellationToken ct);

    Task<PayPalOrder> GetOrderAsync(string paypalOrderId, CancellationToken ct);

    /// <summary>Captures an approved order; ORDER_ALREADY_CAPTURED returns the current order instead of failing.</summary>
    Task<PayPalOrder> CaptureOrderAsync(string paypalOrderId, string requestId, CancellationToken ct);

    /// <summary>True only when PayPal confirms the signature; false when no WebhookId is configured.</summary>
    Task<bool> VerifyWebhookAsync(IReadOnlyDictionary<string, string> headers, string rawBody, CancellationToken ct);
}

/// <summary>
/// PayPal call failed. OutcomeUnknown is true when the money may have moved anyway (capture timeout/5xx).
/// Messages never carry response bodies, secrets or tokens.
/// </summary>
public sealed class PaymentGatewayException : Exception
{
    public PaymentGatewayException(string message, bool outcomeUnknown)
        : base(message) => OutcomeUnknown = outcomeUnknown;

    public PaymentGatewayException(string message, bool outcomeUnknown, Exception innerException)
        : base(message, innerException) => OutcomeUnknown = outcomeUnknown;

    public bool OutcomeUnknown { get; }
}

/// <summary>Captured money of one service in a month: how many payments and their sum (USD).</summary>
public sealed record ServiceRevenue(int Count, decimal Total);

/// <summary>One captured payment. <paramref name="CapturedAtLocal"/> is in the time zone of the property.</summary>
public sealed record RevenuePayment(
    Guid ReservationId,
    string ConfirmationCode,
    ServiceType ServiceType,
    decimal Amount,
    DateTime CapturedAtLocal);

/// <summary>
/// Income of one calendar month of the property (v1.4 RF-18, §21.1). Only payments with status captured count;
/// pending, expired and failed orders never do. Refunds made directly in PayPal are not reflected (ADR 0004).
/// </summary>
public sealed record MonthlyRevenue(
    DateOnly Month,
    string Timezone,
    decimal Total,
    int PaymentCount,
    ServiceRevenue Electricity,
    ServiceRevenue LateCheckout,
    IReadOnlyList<RevenuePayment> Payments,
    bool IsCurrentMonth,
    DateOnly? PreviousMonth,
    DateOnly? NextMonth);

/// <summary>Read-only income figures for the host dashboard.</summary>
public interface IRevenueService
{
    /// <summary>
    /// The month that contains <paramref name="month"/> (null: the current one), in the time zone of the property.
    /// A month in the future becomes the current one; one before the first captured payment becomes the first month
    /// with payments. Null when the property has not been configured yet.
    /// </summary>
    Task<MonthlyRevenue?> GetMonthAsync(DateOnly? month, CancellationToken ct);
}
