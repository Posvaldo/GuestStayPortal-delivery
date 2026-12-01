using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Modules.Payments.Domain;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Payments.Infrastructure;

/// <summary>
/// Money rules (spec stage 6 §4): the server sets every amount; a PayPal order is captured only with the
/// idempotency key of its payments; a timeout is resolved by reading the order, never by a second payment; orders are
/// marked paid only after <see cref="CaptureVerifier"/> says Ok, in the same transaction as the payments.
/// </summary>
internal sealed class PaymentService(
    PortalDbContext db,
    IOrderService orders,
    IReservationService reservations,
    IPropertyService properties,
    INotificationService notifications,
    IPaymentGateway paypal,
    IAuditLog audit,
    IOptions<PayPalOptions> paypalOptions,
    TimeProvider clock,
    ILogger<PaymentService> logger) : IPaymentService
{
    private static readonly TimeSpan ReconcileAfter = TimeSpan.FromMinutes(2);

    private static readonly string[] DisputeEvents = ["PAYMENT.CAPTURE.REVERSED", "PAYMENT.CAPTURE.DENIED", "CUSTOMER.DISPUTE.CREATED", "CUSTOMER.DISPUTE.UPDATED", "CUSTOMER.DISPUTE.RESOLVED"];

    /// <summary>Notices of changes still inside an open transaction, and of those already committed (sent at the end of the call).</summary>
    private readonly List<PendingNotice> _staged = [];
    private readonly List<PendingNotice> _ready = [];

    private sealed record PendingNotice(string EventType, IReadOnlyList<Guid> OrderIds);

    public async Task<string> CreateAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        var payable = await orders.GetPayableAsync(reservationId, orderIds, ct);

        var mine = await db.Payments.AsNoTracking().Where(p => orderIds.Contains(p.OrderId)).ToListAsync(ct);
        if (mine.Any(p => p.Status is PaymentStatus.Approved or PaymentStatus.Failed))
        {
            // The money may have moved: never start a second payment while the first one is unresolved.
            throw new AppError(ErrorCode.Conflict, "Estamos verificando tu pago anterior. Vuelve a revisar en unos minutos.");
        }

        if (await ReusableAsync(mine, payable, ct) is { } live)
        {
            return live;
        }

        PayPalOrder created;
        try
        {
            created = await paypal.CreateOrderAsync(
                Guid.NewGuid().ToString("D"), payable.Select(o => new PayPalUnitRequest(o.Id, o.Total)).ToList(), ct);
        }
        catch (PaymentGatewayException ex)
        {
            // An order PayPal may have created anyway is never approved, so it can never charge.
            logger.LogWarning(ex, "PayPal create order failed for reservation {ReservationId}", reservationId);
            throw new AppError(ErrorCode.BusinessRule, "No pudimos conectar con PayPal. Inténtalo de nuevo en unos minutos.");
        }

        var now = clock.GetUtcNow();
        foreach (var order in payable)
        {
            var payment = new Payment
            {
                OrderId = order.Id,
                Provider = PaymentProvider.Paypal,
                ProviderOrderId = created.Id,
                Status = PaymentStatus.Created,
                Amount = order.Total,
                Currency = order.Currency,
                IdempotencyKey = Guid.NewGuid().ToString("D"),
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Payments.Add(payment);
            audit.Add(new AuditEntry(
                ActorType.Guest, reservationId.ToString(), "payment.created", "Payment", payment.Id.ToString(),
                new { orderId = order.Id, providerOrderId = created.Id }));
        }

        await db.SaveChangesAsync(ct);
        return created.Id;
    }

    public async Task<PaymentOutcome> CaptureAsync(Guid reservationId, string paypalOrderId, CancellationToken ct)
    {
        try
        {
            return await CaptureCoreAsync(reservationId, paypalOrderId, ct);
        }
        finally
        {
            await SendNoticesAsync();
        }
    }

    private async Task<PaymentOutcome> CaptureCoreAsync(Guid reservationId, string paypalOrderId, CancellationToken ct)
    {
        var payments = await db.Payments.AsNoTracking().Where(p => p.ProviderOrderId == paypalOrderId).ToListAsync(ct);
        foreach (var payment in payments)
        {
            if (await orders.GetAsync(reservationId, payment.OrderId, ct) is null)
            {
                payments.Clear(); // a foreign PayPal order looks exactly like an unknown one
                break;
            }
        }

        if (payments.Count == 0)
        {
            throw new AppError(ErrorCode.NotFound, "No encontramos el pago.");
        }

        if (payments.All(p => p.Status == PaymentStatus.Captured))
        {
            return new PaymentOutcome.Paid();
        }

        if (payments.Any(p => p.Status == PaymentStatus.Failed))
        {
            return new PaymentOutcome.Verifying(); // under review: never capture it again
        }

        try
        {
            await orders.GetPayableAsync(reservationId, payments.Select(p => p.OrderId).ToList(), ct);
        }
        catch (AppError ex) when (ex.Code is ErrorCode.Conflict or ErrorCode.BusinessRule)
        {
            // Too late to charge now, but the money may already have moved (another tab, a lost response).
            var current = await TryGetAsync(paypalOrderId, ct);
            if (current is { Status: "COMPLETED" } && current.Id == paypalOrderId)
            {
                return await ApplyVerifiedCaptureAsync(current, ct);
            }

            return payments.Any(p => p.Status == PaymentStatus.Approved)
                ? new PaymentOutcome.Verifying() // an earlier attempt is still unresolved
                : new PaymentOutcome.Rejected(ex.Message);
        }

        // Durable "capture in flight" marker, committed before PayPal is called: if the outcome is ever lost (crash,
        // deadlock, cancellation), the payments stay Approved, Create refuses a second payment and Reconcile settles it.
        var moved = false;
        var requestId = "";
        var refused = await InLockedPaymentsAsync(
            paypalOrderId,
            async locked =>
            {
                // Read under the lock: the same request id for every attempt of one unresolved capture, so a repeated
                // capture is idempotent at PayPal; a definite refusal rotates the keys (see RevertToCreated).
                requestId = locked.Select(p => p.IdempotencyKey).Min(StringComparer.Ordinal)!;
                (var refusal, moved) = await BeginCaptureAsync(paypalOrderId, locked, ct);
                return refusal;
            },
            ct);
        if (refused is not null)
        {
            return refused;
        }

        // From here the capture may have been sent: finish recording it even if the caller gives up.
        var settle = CancellationToken.None;
        PayPalOrder? result;
        try
        {
            result = await paypal.CaptureOrderAsync(paypalOrderId, requestId, ct);
        }
        catch (PaymentGatewayException ex) when (!ex.OutcomeUnknown)
        {
            logger.LogWarning(ex, "PayPal refused capture of {PaypalOrderId}", paypalOrderId);
            if (!moved)
            {
                return new PaymentOutcome.Verifying(); // another attempt marked these rows; only it may undo them
            }

            return await InLockedPaymentsAsync(paypalOrderId, RevertToCreated, settle) ?? new PaymentOutcome.Verifying();
        }
        catch (PaymentGatewayException ex)
        {
            logger.LogWarning(ex, "PayPal capture of {PaypalOrderId} has an unknown outcome", paypalOrderId);
            result = null;
        }

        if (result is null || result.Id != paypalOrderId)
        {
            await InLockedPaymentsAsync(paypalOrderId, ps => MarkUncertain(ps, announce: false), settle);
            result = await TryGetAsync(paypalOrderId, settle);
        }

        var outcome = result is not null && result.Id == paypalOrderId
            ? await ApplyVerifiedCaptureAsync(result, settle)
            : new PaymentOutcome.Verifying();

        // The host hears about an unresolved capture once, and only if this call is the one that sent it and it is still
        // unresolved: a timeout that the read-back settles ends as a plain "payment received".
        if (moved && outcome is PaymentOutcome.Verifying && !_ready.Any(n => n.EventType == NotificationEvents.PaymentUncertain))
        {
            _ready.Add(new PendingNotice(NotificationEvents.PaymentUncertain, payments.Select(p => p.OrderId).ToList()));
        }

        return outcome;
    }

    /// <summary>
    /// Under the payment lock, also locks the orders: refuses (Verifying) when another PayPal order of the same orders is
    /// in flight, captured or failed verification, so one order is never charged twice; otherwise marks the payments Approved (null: go on).
    /// Moved is true only when this call turned Created rows into Approved.
    /// </summary>
    private async Task<(PaymentOutcome? Refusal, bool Moved)> BeginCaptureAsync(string paypalOrderId, List<Payment> payments, CancellationToken ct)
    {
        var orderIds = payments.Select(p => p.OrderId).ToList();
        await orders.LockForPaymentAsync(orderIds, ct);
        if (await db.Payments.AsNoTracking().AnyAsync(
            p => orderIds.Contains(p.OrderId)
                && p.ProviderOrderId != paypalOrderId
                && (p.Status == PaymentStatus.Approved || p.Status == PaymentStatus.Captured || p.Status == PaymentStatus.Failed),
            ct))
        {
            logger.LogWarning("PayPal order {PaypalOrderId} not captured: another payment of its orders is in flight or captured", paypalOrderId);
            return (new PaymentOutcome.Verifying(), false);
        }

        var now = clock.GetUtcNow();
        var created = payments.Where(p => p.Status == PaymentStatus.Created).ToList();
        foreach (var payment in created)
        {
            (payment.Status, payment.UpdatedAt) = (PaymentStatus.Approved, now);
        }

        return (null, created.Count > 0);
    }

    /// <summary>
    /// PayPal definitely refused the capture: nothing was charged, so the payment can be retried. New idempotency keys,
    /// so the retry is not answered with PayPal's stored replay of this refusal.
    /// </summary>
    private PaymentOutcome RevertToCreated(List<Payment> payments)
    {
        foreach (var payment in payments.Where(p => p.Status == PaymentStatus.Approved))
        {
            (payment.Status, payment.UpdatedAt, payment.IdempotencyKey) =
                (PaymentStatus.Created, clock.GetUtcNow(), Guid.NewGuid().ToString("D"));
        }

        return new PaymentOutcome.Rejected("PayPal no completó el pago. No se hizo ningún cargo; puedes intentarlo de nuevo.");
    }

    public async Task ReconcileAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        try
        {
            await ReconcileCoreAsync(reservationId, orderIds, ct);
        }
        finally
        {
            await SendNoticesAsync();
        }
    }

    private async Task ReconcileCoreAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        var owned = (await orders.ListByReservationAsync(reservationId, ct)).Select(o => o.Id).Intersect(orderIds).ToList();
        if (owned.Count == 0)
        {
            return;
        }

        var cutoff = clock.GetUtcNow() - ReconcileAfter;
        var paypalOrderIds = await db.Payments.AsNoTracking()
            .Where(p => owned.Contains(p.OrderId)
                && (p.Status == PaymentStatus.Created || p.Status == PaymentStatus.Approved)
                && p.UpdatedAt < cutoff
                && p.ProviderOrderId != null)
            .Select(p => p.ProviderOrderId!)
            .Distinct()
            .ToListAsync(ct);

        foreach (var paypalOrderId in paypalOrderIds)
        {
            if (await TryGetAsync(paypalOrderId, ct) is { } current && current.Id == paypalOrderId)
            {
                await ApplyVerifiedCaptureAsync(current, ct);
            }
        }
    }

    public async Task<WebhookResult> HandleWebhookAsync(IReadOnlyDictionary<string, string> headers, string rawBody, CancellationToken ct)
    {
        try
        {
            return await HandleWebhookCoreAsync(headers, rawBody, ct);
        }
        finally
        {
            await SendNoticesAsync();
        }
    }

    private async Task<WebhookResult> HandleWebhookCoreAsync(IReadOnlyDictionary<string, string> headers, string rawBody, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paypalOptions.Value.WebhookId))
        {
            return WebhookResult.NotConfigured;
        }

        if (!await paypal.VerifyWebhookAsync(headers, rawBody, ct))
        {
            logger.LogWarning("PayPal webhook rejected: signature not confirmed");
            return WebhookResult.InvalidSignature;
        }

        if (WebhookEvent.TryParse(rawBody) is not { } received)
        {
            // Signed by PayPal but without a usable id: nothing to key it by, and nothing we act on.
            logger.LogWarning("Signed PayPal webhook without a usable event id or type ignored");
            return WebhookResult.Ignored;
        }

        if (await RecordAsync(received, ct) is not { } eventRowId)
        {
            logger.LogInformation("PayPal webhook {EventId} ({EventType}) is a duplicate", received.Id, received.Type);
            return WebhookResult.Duplicate;
        }

        try
        {
            var status = await ProcessAsync(received, ct);
            var now = clock.GetUtcNow();
            await db.PaymentWebhookEvents.Where(e => e.Id == eventRowId).ExecuteUpdateAsync(
                s => s.SetProperty(e => e.ProcessingStatus, status).SetProperty(e => e.ProcessedAt, now), ct);
            logger.LogInformation("PayPal webhook {EventId} ({EventType}) {Status}", received.Id, received.Type, status);
            if (status == WebhookProcessingStatus.Ignored && DisputeEvents.Contains(received.Type))
            {
                await StageDisputeAsync(received, ct);
            }

            return status == WebhookProcessingStatus.Processed ? WebhookResult.Processed : WebhookResult.Ignored;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "PayPal webhook {EventId} ({EventType}) failed; PayPal will retry it", received.Id, received.Type);
            try
            {
                await db.PaymentWebhookEvents.Where(e => e.Id == eventRowId).ExecuteUpdateAsync(
                    s => s.SetProperty(e => e.ProcessingStatus, WebhookProcessingStatus.Failed), CancellationToken.None);
            }
            catch (Exception markEx)
            {
                // Left Received, which is retried just the same.
                logger.LogError(markEx, "Could not mark PayPal webhook {EventId} as failed", received.Id);
            }

            throw;
        }
    }

    /// <summary>
    /// Stores the event as Received and returns its row id; an event that failed or never finished is retried on its
    /// existing row. Null when it was already processed or ignored, or another delivery of it is storing it right now.
    /// </summary>
    private async Task<Guid?> RecordAsync(WebhookEvent received, CancellationToken ct)
    {
        var stored = await db.PaymentWebhookEvents.AsNoTracking().SingleOrDefaultAsync(e => e.ProviderEventId == received.Id, ct);
        if (stored is not null)
        {
            return stored.ProcessingStatus is WebhookProcessingStatus.Processed or WebhookProcessingStatus.Ignored ? null : stored.Id;
        }

        var row = new PaymentWebhookEvent
        {
            ProviderEventId = received.Id,
            EventType = received.Type,
            ReceivedAt = clock.GetUtcNow(),
            ProcessingStatus = WebhookProcessingStatus.Received,
        };
        db.PaymentWebhookEvents.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
            return row.Id;
        }
        catch (DbUpdateException)
        {
            if (!await db.PaymentWebhookEvents.AsNoTracking().AnyAsync(e => e.ProviderEventId == received.Id, ct))
            {
                throw;
            }

            return null; // unique index: a parallel delivery of the same event stored it first and is handling it
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached; // later saves in this request must not touch it
        }
    }

    private async Task<WebhookProcessingStatus> ProcessAsync(WebhookEvent received, CancellationToken ct)
    {
        if (received.Type != "PAYMENT.CAPTURE.COMPLETED"
            || received.PaypalOrderId is not { } paypalOrderId
            || !await db.Payments.AsNoTracking().AnyAsync(p => p.ProviderOrderId == paypalOrderId, ct))
        {
            return WebhookProcessingStatus.Ignored;
        }

        // The payload is only a hint: what counts is the order as PayPal reports it now, checked against our payments.
        var current = await paypal.GetOrderAsync(paypalOrderId, ct);
        if (current.Id != paypalOrderId)
        {
            throw new PaymentGatewayException("PayPal returned a different order than the one requested.", outcomeUnknown: false);
        }

        await ApplyVerifiedCaptureAsync(current, ct);

        // Neither settled nor failed: PayPal's read lags behind its own event (Incomplete). Fail so PayPal redelivers;
        // a Mismatch is final (payments Failed) and is not retried.
        var statuses = await db.Payments.AsNoTracking().Where(p => p.ProviderOrderId == paypalOrderId).Select(p => p.Status).ToListAsync(ct);
        if (!statuses.All(s => s == PaymentStatus.Captured) && !statuses.Contains(PaymentStatus.Failed))
        {
            throw new PaymentGatewayException("PayPal order not captured yet; waiting for the webhook to be redelivered.", outcomeUnknown: false);
        }

        return WebhookProcessingStatus.Processed;
    }

    /// <summary>
    /// Applies what PayPal reports for one of our orders (capture response, a read after a timeout, reconciliation and
    /// the webhook): verified Ok marks payments captured and orders paid; Mismatch fails the payments; Incomplete
    /// leaves them waiting. Never calls PayPal.
    /// </summary>
    private async Task<PaymentOutcome> ApplyVerifiedCaptureAsync(PayPalOrder state, CancellationToken ct) =>
        await InLockedPaymentsAsync(state.Id, async Task<PaymentOutcome?> (payments) =>
        {
            var now = clock.GetUtcNow();
            switch (CaptureVerifier.Verify(state, payments.ToDictionary(p => p.OrderId, p => p.Amount)))
            {
                case CaptureVerdict.Ok:
                    foreach (var payment in payments)
                    {
                        var unit = state.Units.Single(u => Guid.Parse(u.ReferenceId) == payment.OrderId);
                        (payment.Status, payment.ProviderCaptureId, payment.CapturedAt, payment.UpdatedAt) =
                            (PaymentStatus.Captured, unit.CaptureId, now, now);
                        Audit("payment.captured", payment, new { payment.OrderId, providerOrderId = state.Id, providerCaptureId = unit.CaptureId });
                    }

                    await db.SaveChangesAsync(ct);

                    // Orders locked in id order, as LockForPaymentAsync does: two PayPal orders of the same orders
                    // (capture, webhook, reconcile) never wait on each other in a cycle.
                    var newlyPaid = new List<Guid>();
                    var charged = new List<Guid>();
                    foreach (var payment in payments.OrderBy(p => p.OrderId))
                    {
                        // Even if it expired or was cancelled: the money is in.
                        if (await orders.MarkPaidAsync(payment.OrderId, ct))
                        {
                            newlyPaid.Add(payment.OrderId);
                        }
                        else
                        {
                            charged.Add(payment.OrderId);
                            // Already paid through another PayPal order: charged twice, the host refunds by hand.
                            Audit("payment.duplicate", payment, new { payment.OrderId, providerOrderId = state.Id, providerCaptureId = payment.ProviderCaptureId });
                            logger.LogWarning(
                                "Order {OrderId} was already paid; PayPal order {PaypalOrderId} charged it again", payment.OrderId, state.Id);
                        }
                    }

                    Stage(NotificationEvents.PaymentCaptured, newlyPaid);
                    Stage(NotificationEvents.PaymentDuplicate, charged);

                    return new PaymentOutcome.Paid();

                case CaptureVerdict.Mismatch mismatch:
                    foreach (var payment in payments)
                    {
                        (payment.Status, payment.UpdatedAt) = (PaymentStatus.Failed, now);
                        Audit("payment.failed", payment, new { payment.OrderId, providerOrderId = state.Id, reason = mismatch.Reason });
                    }

                    logger.LogWarning("PayPal order {PaypalOrderId} failed verification: {Reason}", state.Id, mismatch.Reason);
                    return new PaymentOutcome.Verifying();

                default:
                    // Only an order the payer approved can still be charged; a merely created one stays reusable.
                    return state.Status is "APPROVED" or "COMPLETED"
                        ? MarkUncertain(payments.Where(p => p.Status == PaymentStatus.Created).ToList())
                        : new PaymentOutcome.Verifying();
            }
        }, ct) ?? new PaymentOutcome.Verifying();

    /// <param name="announce">
    /// Tell the host: the first time a payment becomes uncertain only. A capture attempt that found the rows already Approved
    /// is a retry of an unresolved one; reconciliation and the webhook announce the rows they move out of Created.
    /// </param>
    private PaymentOutcome MarkUncertain(List<Payment> payments, bool? announce = null)
    {
        var news = announce is true ? payments : announce is null ? payments.Where(p => p.Status == PaymentStatus.Created).ToList() : [];
        Stage(NotificationEvents.PaymentUncertain, news.Select(p => p.OrderId).ToList());
        foreach (var payment in payments)
        {
            (payment.Status, payment.UpdatedAt) = (PaymentStatus.Approved, clock.GetUtcNow());
            Audit("payment.uncertain", payment, new { payment.OrderId, providerOrderId = payment.ProviderOrderId });
        }

        return new PaymentOutcome.Verifying();
    }

    private Task<PaymentOutcome?> InLockedPaymentsAsync(string paypalOrderId, Func<List<Payment>, PaymentOutcome> change, CancellationToken ct) =>
        InLockedPaymentsAsync(paypalOrderId, payments => Task.FromResult<PaymentOutcome?>(change(payments)), ct);

    /// <summary>
    /// Runs <paramref name="change"/> on the payments of a PayPal order locked with UPDLOCK, ROWLOCK, and commits it
    /// together with whatever the Orders module saved on the same DbContext. Payments are always locked before orders.
    /// Callers must not already track these payments (the locked read would return the stale tracked copies); they are
    /// detached afterwards, so several calls in one request always read fresh rows. Null from <paramref name="change"/>
    /// still commits.
    /// </summary>
    private async Task<PaymentOutcome?> InLockedPaymentsAsync(
        string paypalOrderId, Func<List<Payment>, Task<PaymentOutcome?>> change, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var payments = await db.Payments
            .FromSql($"SELECT * FROM [Payment] WITH (UPDLOCK, ROWLOCK) WHERE [ProviderOrderId] = {paypalOrderId}")
            .ToListAsync(ct);
        try
        {
            return await ChangeLockedAsync(payments, change, transaction, ct);
        }
        finally
        {
            _staged.Clear(); // anything not committed is not news
            payments.ForEach(p => db.Entry(p).State = EntityState.Detached);
        }
    }

    private async Task<PaymentOutcome?> ChangeLockedAsync(
        List<Payment> payments, Func<List<Payment>, Task<PaymentOutcome?>> change, IDbContextTransaction transaction, CancellationToken ct)
    {
        if (payments.Count == 0)
        {
            throw new AppError(ErrorCode.NotFound, "No encontramos el pago.");
        }

        // Re-checked under the lock: a parallel capture or webhook may have settled it already.
        if (payments.All(p => p.Status == PaymentStatus.Captured))
        {
            return new PaymentOutcome.Paid();
        }

        if (payments.Any(p => p.Status is PaymentStatus.Failed or PaymentStatus.Captured))
        {
            return new PaymentOutcome.Verifying();
        }

        var outcome = await change(payments);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        _ready.AddRange(_staged);
        return outcome;
    }

    private async Task<string?> ReusableAsync(List<Payment> mine, IReadOnlyList<OrderDto> payable, CancellationToken ct)
    {
        var candidates = mine.Where(p => p.Status == PaymentStatus.Created).Select(p => p.ProviderOrderId).Distinct().ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        // Every payment of the PayPal order, not only of the requested orders: it must cover exactly these orders.
        var siblings = await db.Payments.AsNoTracking().Where(p => candidates.Contains(p.ProviderOrderId)).ToListAsync(ct);
        return siblings
            .GroupBy(p => p.ProviderOrderId!)
            .Where(g => g.All(p => p.Status == PaymentStatus.Created)
                && g.Count() == payable.Count
                && payable.All(o => g.Any(p => p.OrderId == o.Id && p.Amount == o.Total)))
            .OrderByDescending(g => g.Max(p => p.CreatedAt))
            .Select(g => g.Key)
            .FirstOrDefault();
    }

    private async Task<PayPalOrder?> TryGetAsync(string paypalOrderId, CancellationToken ct)
    {
        try
        {
            return await paypal.GetOrderAsync(paypalOrderId, ct);
        }
        catch (PaymentGatewayException ex)
        {
            logger.LogWarning(ex, "PayPal read of {PaypalOrderId} failed", paypalOrderId);
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<Guid, PaymentState>> GetStatesAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        var owned = (await orders.ListByReservationAsync(reservationId, ct)).Select(o => o.Id).Intersect(orderIds).ToList();
        var statuses = await db.Payments.AsNoTracking()
            .Where(p => owned.Contains(p.OrderId))
            .Select(p => new { p.OrderId, p.Status })
            .ToListAsync(ct);
        return owned.ToDictionary(
            id => id,
            id =>
            {
                var mine = statuses.Where(p => p.OrderId == id).Select(p => p.Status).ToList();
                return mine.Contains(PaymentStatus.Failed) ? PaymentState.Declined
                    : mine.Contains(PaymentStatus.Approved) ? PaymentState.Verifying
                    : PaymentState.None;
            });
    }

    private void Stage(string eventType, IReadOnlyList<Guid> orderIds)
    {
        if (orderIds.Count > 0)
        {
            _staged.Add(new PendingNotice(eventType, orderIds));
        }
    }

    private async Task StageDisputeAsync(WebhookEvent received, CancellationToken ct)
    {
        var orderIds = received.PaypalOrderId is { } paypalOrderId
            ? await db.Payments.AsNoTracking().Where(p => p.ProviderOrderId == paypalOrderId).Select(p => p.OrderId).ToListAsync(ct)
            : [];
        _ready.Add(new PendingNotice(NotificationEvents.WebhookDispute, orderIds));
    }

    /// <summary>
    /// Tells the host about what was just committed. Runs at the end of every public call, never inside a transaction,
    /// and never throws: an email must not cost a payment (the notification service already swallows delivery failures;
    /// this guards the lookups).
    /// </summary>
    private async Task SendNoticesAsync()
    {
        if (_ready.Count == 0)
        {
            return;
        }

        var batch = _ready.ToList();
        _ready.Clear();
        foreach (var notice in batch)
        {
            try
            {
                var found = new List<OrderDto>();
                foreach (var id in notice.OrderIds)
                {
                    if (await orders.GetByIdAsync(id, CancellationToken.None) is { } order)
                    {
                        found.Add(order);
                    }
                }

                var reservation = found.Count > 0 ? await reservations.GetAsync(found[0].ReservationId, CancellationToken.None) : null;
                var property = await properties.GetAsync(CancellationToken.None);
                await notifications.NotifyAsync(
                    new NotificationContent(
                        notice.EventType,
                        property?.Name ?? "",
                        reservation?.ConfirmationCode ?? "-",
                        reservation?.GuestFirstName,
                        found.Count > 0 ? string.Join(" + ", found.Select(o => o.ServiceName)) : null,
                        found.Count > 0 ? found.Sum(o => o.Total) : null),
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Notice {EventType} could not be sent", notice.EventType);
            }
        }
    }

    private void Audit(string action, Payment payment, object metadata) =>
        audit.Add(new AuditEntry(ActorType.System, null, action, "Payment", payment.Id.ToString(), metadata));
}
