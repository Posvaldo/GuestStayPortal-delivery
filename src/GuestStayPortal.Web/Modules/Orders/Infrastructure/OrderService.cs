using System.Globalization;
using System.Text.Json;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Orders.Domain;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Modules.Services;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Time;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Orders.Infrastructure;

internal sealed class OrderService(
    PortalDbContext db,
    IReservationService reservations,
    IPropertyService properties,
    IServiceCatalog catalog,
    IAuditLog audit,
    TimeProvider clock,
    IOptions<OrdersOptions> options) : IOrderService
{
    private const int MaxPayable = 10;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AvailableServiceDto>> ListAvailableAsync(Guid reservationId, CancellationToken ct)
    {
        var context = await LoadContextAsync(reservationId, ct);
        if (context is null)
        {
            return [];
        }

        var available = new List<AvailableServiceDto>();
        foreach (var service in await catalog.ListAsync(ct))
        {
            if (!service.IsActive || service.PublishedTerms is not { } terms)
            {
                continue;
            }

            if (service.Type == ServiceType.LateCheckout
                && (OrderRules.LateCheckoutUnavailableReason(service.LateCheckout!, service.BlockedDates, context.CheckOutUtc, context.Timezone, clock.GetUtcNow()) is not null
                    || await HasLateCheckoutOrderAsync(reservationId, ct)))
            {
                continue;
            }

            available.Add(new AvailableServiceDto(
                service.Type,
                service.Name,
                service.Description,
                terms.Text,
                terms.Version,
                service.Electricity?.SuggestedAmounts ?? [],
                service.Electricity?.CustomAmountEnabled ?? false,
                service.LateCheckout?.Price,
                service.LateCheckout?.ExtendedUntilLocal));
        }

        return available;
    }

    public async Task<OrderDto> CreateAsync(Guid reservationId, CreateOrderInput input, CancellationToken ct) =>
        (await CreateBatchAsync(reservationId, [input], ct))[0];

    public async Task<IReadOnlyList<OrderDto>> CreateBatchAsync(Guid reservationId, IReadOnlyList<CreateOrderInput> inputs, CancellationToken ct)
    {
        if (inputs.Count == 0 || inputs.Select(i => i.Type).Distinct().Count() != inputs.Count)
        {
            throw new AppError(ErrorCode.Validation, "Elige al menos un servicio, sin repetirlo.");
        }

        var context = await LoadContextAsync(reservationId, ct)
            ?? throw new AppError(ErrorCode.BusinessRule, "Tu reserva no permite contratar servicios.");
        var now = clock.GetUtcNow();

        // Everything is checked before anything is stored: one invalid service leaves no order behind.
        var built = new List<(ServiceOrder Order, OrderItem Item)>();
        foreach (var input in inputs)
        {
            built.Add(await BuildAsync(reservationId, context, input, now, ct));
        }

        foreach (var (order, item) in built)
        {
            db.ServiceOrders.Add(order);
            item.OrderId = order.Id;
            db.OrderItems.Add(item);
            audit.Add(new AuditEntry(
                ActorType.Guest,
                reservationId.ToString(),
                "order.created",
                "ServiceOrder",
                order.Id.ToString(),
                new { type = EnumText.ToText(order.ServiceType), total = order.Total, termsVersion = item.TermsVersionSnapshot }));
        }

        await db.SaveChangesAsync(ct);
        return built.Select(b => ToDto(b.Order, b.Item, now)).ToList();
    }

    private async Task<(ServiceOrder Order, OrderItem Item)> BuildAsync(
        Guid reservationId, OrderContext context, CreateOrderInput input, DateTimeOffset now, CancellationToken ct)
    {
        var service = await catalog.GetAsync(input.Type, ct);
        if (!service.IsActive || service.Id is not { } serviceId || service.PublishedTerms is not { } terms)
        {
            throw new AppError(ErrorCode.BusinessRule, "Este servicio no está disponible.");
        }

        if (!input.AcceptTerms)
        {
            throw new AppError(
                ErrorCode.BusinessRule,
                "Debes aceptar las condiciones para continuar.",
                new Dictionary<string, string> { ["AcceptTerms"] = "Acepta las condiciones para continuar." });
        }

        if (input.TermsVersion != terms.Version)
        {
            throw new AppError(ErrorCode.Conflict, "Las condiciones del servicio cambiaron. Revísalas y vuelve a intentarlo.");
        }

        decimal total;
        string metadata;
        TimeOnly? extendedUntil = null;
        if (input.Type == ServiceType.ElectricityContribution)
        {
            total = ValidatedAmount(input.Amount, service.Electricity!);
            metadata = JsonSerializer.Serialize(new { amount = total }, Json);
        }
        else
        {
            var late = service.LateCheckout!;
            if (OrderRules.LateCheckoutUnavailableReason(late, service.BlockedDates, context.CheckOutUtc, context.Timezone, now) is { } reason)
            {
                throw new AppError(ErrorCode.BusinessRule, reason);
            }

            if (await HasLateCheckoutOrderAsync(reservationId, ct))
            {
                throw new AppError(ErrorCode.Conflict, "Ya tienes un pedido de late check-out.");
            }

            total = late.Price!.Value;
            extendedUntil = late.ExtendedUntilLocal;
            metadata = JsonSerializer.Serialize(
                new
                {
                    price = total,
                    extendedUntilLocal = extendedUntil!.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
                    deadlineHoursBefore = late.DeadlineHoursBefore,
                    checkOutLocal = context.CheckOutLocal.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
                },
                Json);
        }

        var order = new ServiceOrder
        {
            ReservationId = reservationId,
            ServiceType = input.Type,
            Status = OrderStatus.PendingPayment,
            Currency = "USD",
            Subtotal = total,
            Total = total,
            ExpiresAt = now.AddMinutes(options.Value.PendingMinutes),
            CreatedAt = now,
            UpdatedAt = now,
        };
        var item = new OrderItem
        {
            ServiceId = serviceId,
            ServiceNameSnapshot = service.Name,
            DescriptionSnapshot = service.Description,
            UnitPrice = total,
            Quantity = 1,
            Total = total,
            TermsTextSnapshot = terms.Text,
            TermsVersionSnapshot = terms.Version,
            TermsAcceptedAt = now,
            MetadataSnapshot = metadata,
        };
        return (order, item);
    }

    public async Task<OrderDto?> GetAsync(Guid reservationId, Guid orderId, CancellationToken ct)
    {
        var row = await Query(reservationId).Where(x => x.Order.Id == orderId).SingleOrDefaultAsync(ct);
        return row is null ? null : ToDto(row.Order, row.Item, clock.GetUtcNow());
    }

    public async Task<IReadOnlyList<OrderDto>> ListByReservationAsync(Guid reservationId, CancellationToken ct)
    {
        var rows = await Query(reservationId).OrderByDescending(x => x.Order.CreatedAt).ThenByDescending(x => x.Order.Id).ToListAsync(ct);
        var now = clock.GetUtcNow();
        return rows.Select(x => ToDto(x.Order, x.Item, now)).ToList();
    }

    public async Task<IReadOnlyList<OrderDto>> GetPayableAsync(Guid reservationId, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        if (orderIds.Count is 0 or > MaxPayable || orderIds.Distinct().Count() != orderIds.Count)
        {
            throw new AppError(ErrorCode.Validation, $"Elige entre 1 y {MaxPayable} pedidos, sin repetirlos.");
        }

        var rows = await Query(reservationId).Where(x => orderIds.Contains(x.Order.Id)).ToListAsync(ct);
        if (rows.Count != orderIds.Count)
        {
            throw new AppError(ErrorCode.NotFound, "No encontramos el pedido.");
        }

        var now = clock.GetUtcNow();
        if (rows.Any(x => x.Order.Status != OrderStatus.PendingPayment))
        {
            throw new AppError(ErrorCode.Conflict, "Este pedido ya no está pendiente de pago.");
        }

        if (rows.Any(x => OrderRules.IsExpired(x.Order.ExpiresAt, now)))
        {
            throw new AppError(ErrorCode.BusinessRule, "Tu pedido venció. Vuelve a pedirlo.");
        }

        var context = await LoadContextAsync(reservationId, ct)
            ?? throw new AppError(ErrorCode.BusinessRule, "Tu reserva no permite pagar servicios.");
        foreach (var type in rows.Select(x => x.Order.ServiceType).Distinct())
        {
            var service = await catalog.GetAsync(type, ct);
            if (!service.IsActive)
            {
                throw new AppError(ErrorCode.BusinessRule, "Este servicio ya no está disponible.");
            }

            var reason = type != ServiceType.LateCheckout ? null
                : service.LateCheckout is { } config
                    ? OrderRules.LateCheckoutUnavailableReason(config, service.BlockedDates, context.CheckOutUtc, context.Timezone, now)
                    : "El late check-out no está disponible.";
            if (reason is not null)
            {
                throw new AppError(ErrorCode.BusinessRule, reason);
            }
        }

        return orderIds.Select(id => rows.Single(x => x.Order.Id == id)).Select(x => ToDto(x.Order, x.Item, now)).ToList();
    }

    public async Task<OrderDto?> GetByIdAsync(Guid orderId, CancellationToken ct)
    {
        var row = await Query(null).Where(x => x.Order.Id == orderId).SingleOrDefaultAsync(ct);
        return row is null ? null : ToDto(row.Order, row.Item, clock.GetUtcNow());
    }

    public async Task LockForPaymentAsync(IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        foreach (var id in orderIds.Order()) // always the same order, so two lockers never deadlock
        {
            await db.ServiceOrders
                .FromSql($"SELECT * FROM [ServiceOrder] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}")
                .AsNoTracking()
                .ToListAsync(ct);
        }
    }

    public async Task<bool> MarkPaidAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.ServiceOrders
            .FromSql($"SELECT * FROM [ServiceOrder] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {orderId}")
            .SingleOrDefaultAsync(ct)
            ?? throw new AppError(ErrorCode.NotFound, "No encontramos el pedido.");
        try
        {
            if (order.Status == OrderStatus.Paid)
            {
                return false;
            }

            var from = order.Status;
            order.Status = OrderStatus.Paid;
            order.UpdatedAt = clock.GetUtcNow();
            audit.Add(new AuditEntry(
                ActorType.System, null, "order.paid", "ServiceOrder", order.Id.ToString(), new { from = EnumText.ToText(from) }));
            await db.SaveChangesAsync(ct);
            return true;
        }
        finally
        {
            db.Entry(order).State = EntityState.Detached; // a later locked read in this request must see the row, not this copy
        }
    }

    public async Task<int> CancelExpiredAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.ServiceOrders
            .Where(o => o.Status == OrderStatus.PendingPayment && o.ExpiresAt < now)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled).SetProperty(o => o.UpdatedAt, now), ct);
    }

    private sealed class Row
    {
        public required ServiceOrder Order { get; init; }

        public required OrderItem Item { get; init; }
    }

    private sealed record OrderContext(DateTimeOffset CheckOutUtc, DateTime CheckOutLocal, string Timezone);

    /// <summary>A null reservation reads any reservation's orders (trusted callers only).</summary>
    private IQueryable<Row> Query(Guid? reservationId) =>
        from order in db.ServiceOrders.AsNoTracking()
        join item in db.OrderItems.AsNoTracking() on order.Id equals item.OrderId
        where reservationId == null || order.ReservationId == reservationId
        select new Row { Order = order, Item = item };

    /// <summary>Null unless the reservation exists and is confirmed and the property is configured.</summary>
    private async Task<OrderContext?> LoadContextAsync(Guid reservationId, CancellationToken ct)
    {
        var reservation = await reservations.GetAsync(reservationId, ct);
        var property = await properties.GetAsync(ct);
        if (reservation is not { Status: ReservationStatus.Confirmed } || property is null)
        {
            return null;
        }

        return new OrderContext(PropertyTime.ToUtc(reservation.CheckOutLocal, property.Timezone), reservation.CheckOutLocal, property.Timezone);
    }

    /// <summary>A paid late check-out, or one still pending and not expired, blocks another one for the same reservation.</summary>
    private Task<bool> HasLateCheckoutOrderAsync(Guid reservationId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.ServiceOrders.AnyAsync(
            o => o.ReservationId == reservationId
                && o.ServiceType == ServiceType.LateCheckout
                && (o.Status == OrderStatus.Paid || (o.Status == OrderStatus.PendingPayment && o.ExpiresAt >= now)),
            ct);
    }

    private static decimal ValidatedAmount(decimal? amount, ElectricityConfig config)
    {
        if (amount is not { } value)
        {
            throw AmountError("Elige un importe.");
        }

        if (config.SuggestedAmounts.Contains(value))
        {
            return value;
        }

        if (!config.CustomAmountEnabled)
        {
            throw AmountError("Elige uno de los importes sugeridos.");
        }

        return ElectricityAmount.Validate(value) is { } message ? throw AmountError(message) : value;
    }

    private static AppError AmountError(string message) =>
        new(ErrorCode.Validation, "Revisa los datos.", new Dictionary<string, string> { ["Amount"] = message });

    private static OrderDto ToDto(ServiceOrder order, OrderItem item, DateTimeOffset now) => new(
        order.Id,
        order.ReservationId,
        order.ServiceType,
        item.ServiceNameSnapshot,
        order.Status,
        order.Status == OrderStatus.PendingPayment && OrderRules.IsExpired(order.ExpiresAt, now),
        order.Total,
        order.Currency,
        order.ExpiresAt,
        order.CreatedAt,
        item.TermsVersionSnapshot,
        item.TermsTextSnapshot,
        item.TermsAcceptedAt,
        ExtendedUntil(item.MetadataSnapshot));

    private static TimeOnly? ExtendedUntil(string? metadata)
    {
        if (metadata is null)
        {
            return null;
        }

        using var json = JsonDocument.Parse(metadata);
        return json.RootElement.TryGetProperty("extendedUntilLocal", out var text)
            && TimeOnly.TryParseExact(text.GetString(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                ? time
                : null;
    }
}
