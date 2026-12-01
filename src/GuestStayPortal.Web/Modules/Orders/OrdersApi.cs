using GuestStayPortal.Web.Shared.Database.Entities;

namespace GuestStayPortal.Web.Modules.Orders;

/// <summary>A service the guest can order right now, with what the order form needs to show.</summary>
public sealed record AvailableServiceDto(
    ServiceType Type,
    string Name,
    string? Description,
    string TermsText,
    string TermsVersion,
    IReadOnlyList<decimal> SuggestedAmounts,
    bool CustomAmountEnabled,
    decimal? Price,
    TimeOnly? ExtendedUntilLocal);

/// <summary>
/// <paramref name="Amount"/> is only read for the electricity contribution (the late check-out price is the server's).
/// <paramref name="TermsVersion"/> is the version the guest was shown and accepted.
/// </summary>
public sealed record CreateOrderInput(ServiceType Type, decimal? Amount, string? TermsVersion, bool AcceptTerms);

/// <summary>An order with the single line it was created with, exactly as it was accepted.</summary>
public sealed record OrderDto(
    Guid Id,
    Guid ReservationId,
    ServiceType ServiceType,
    string ServiceName,
    OrderStatus Status,
    bool IsExpired,
    decimal Total,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt,
    string TermsVersion,
    string TermsText,
    DateTimeOffset TermsAcceptedAt,
    TimeOnly? ExtendedUntilLocal);

/// <summary>Orders of the guest's reservation. Payments (stage 6) reads and marks them through this API.</summary>
public interface IOrderService
{
    /// <summary>Active services this reservation can order now; empty when the reservation is not confirmed.</summary>
    Task<IReadOnlyList<AvailableServiceDto>> ListAvailableAsync(Guid reservationId, CancellationToken ct);

    /// <summary>
    /// Creates a pending order with its snapshot. <c>AppError(Validation)</c> for the amount, <c>BusinessRule</c> when the
    /// terms are not accepted or the service is not available, <c>Conflict</c> when the terms changed or a late check-out
    /// order is already pending.
    /// </summary>
    Task<OrderDto> CreateAsync(Guid reservationId, CreateOrderInput input, CancellationToken ct);

    /// <summary>
    /// Creates one pending order per service in a single step: all of them are valid or none is stored.
    /// Same errors as <see cref="CreateAsync"/>; an empty list or a repeated service is <c>AppError(Validation)</c>.
    /// </summary>
    Task<IReadOnlyList<OrderDto>> CreateBatchAsync(Guid reservationId, IReadOnlyList<CreateOrderInput> inputs, CancellationToken ct);

    /// <summary>Null when the order does not exist or belongs to another reservation.</summary>
    Task<OrderDto?> GetAsync(Guid reservationId, Guid orderId, CancellationToken ct);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<OrderDto>> ListByReservationAsync(Guid reservationId, CancellationToken ct);

    /// <summary>
    /// The orders, in the requested order, if all of them can be charged now: own, pending, not expired, reservation
    /// confirmed, the service still active, and a late check-out still available. <c>AppError(Validation)</c> for an empty list, more than 10 or a
    /// repeated id; <c>NotFound</c> for a foreign or unknown id; <c>Conflict</c> when paid or cancelled;
    /// <c>BusinessRule</c> when expired or no longer available.
    /// </summary>
    Task<IReadOnlyList<OrderDto>> GetPayableAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct);

    /// <summary>Any reservation's order (for trusted callers such as the PayPal webhook); null when unknown.</summary>
    Task<OrderDto?> GetByIdAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// Pending or cancelled (late charge) to paid, idempotent, audited as <c>order.paid</c>. Locks the row
    /// (UPDLOCK, ROWLOCK) and saves, but opens no transaction: callers wrap it in theirs so the payment and the
    /// order commit together. False when the order was already paid (nothing changed).
    /// </summary>
    Task<bool> MarkPaidAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// Locks these orders (UPDLOCK, ROWLOCK) until the caller's transaction ends, so payments of the same order are
    /// serialized. Opens no transaction; outside one the lock is released at once.
    /// </summary>
    Task LockForPaymentAsync(IReadOnlyList<Guid> orderIds, CancellationToken ct);

    /// <summary>Marks expired pending orders as cancelled (housekeeping only: expiry already holds by definition). Returns how many.</summary>
    Task<int> CancelExpiredAsync(CancellationToken ct);
}
