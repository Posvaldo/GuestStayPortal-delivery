using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Time;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Payments.Infrastructure;

internal sealed class RevenueService(PortalDbContext db, IPropertyService properties, TimeProvider clock) : IRevenueService
{
    public async Task<MonthlyRevenue?> GetMonthAsync(DateOnly? month, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return null;
        }

        var current = FirstOfMonth(DateOnly.FromDateTime(PropertyTime.ToLocal(clock.GetUtcNow(), property.Timezone)));

        // Captured payments of the reservations of this property.
        var captured = db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Captured && p.CapturedAt != null)
            .Join(db.ServiceOrders, p => p.OrderId, o => o.Id, (p, o) => new { Payment = p, Order = o })
            .Join(
                db.Reservations.Where(r => r.PropertyId == property.Id),
                x => x.Order.ReservationId,
                r => r.Id,
                (x, r) => new { x.Payment, x.Order, Reservation = r });

        var firstCapture = await captured
            .OrderBy(x => x.Payment.CapturedAt)
            .Select(x => x.Payment.CapturedAt)
            .FirstOrDefaultAsync(ct);
        var earliest = firstCapture is null
            ? current
            : FirstOfMonth(DateOnly.FromDateTime(PropertyTime.ToLocal(firstCapture.Value, property.Timezone)));

        var selected = month is null ? current : FirstOfMonth(month.Value);
        if (selected > current)
        {
            selected = current;
        }

        if (selected < earliest)
        {
            selected = earliest;
        }

        var from = PropertyTime.StartOfLocalDayUtc(selected, property.Timezone);
        var to = PropertyTime.StartOfLocalDayUtc(selected.AddMonths(1), property.Timezone);
        var rows = await captured
            .Where(x => x.Payment.CapturedAt >= from && x.Payment.CapturedAt < to)
            .OrderByDescending(x => x.Payment.CapturedAt)
            .ThenBy(x => x.Payment.Id)
            .Select(x => new
            {
                ReservationId = x.Reservation.Id,
                x.Reservation.ConfirmationCode,
                x.Order.ServiceType,
                x.Payment.Amount,
                x.Payment.CapturedAt,
            })
            .ToListAsync(ct);

        var payments = rows
            .Select(r => new RevenuePayment(
                r.ReservationId, r.ConfirmationCode, r.ServiceType, r.Amount, PropertyTime.ToLocal(r.CapturedAt!.Value, property.Timezone)))
            .ToList();

        return new MonthlyRevenue(
            selected,
            property.Timezone,
            payments.Sum(p => p.Amount),
            payments.Count,
            Of(payments, ServiceType.ElectricityContribution),
            Of(payments, ServiceType.LateCheckout),
            payments,
            selected == current,
            selected > earliest ? selected.AddMonths(-1) : null,
            selected < current ? selected.AddMonths(1) : null);
    }

    private static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private static ServiceRevenue Of(List<RevenuePayment> payments, ServiceType type)
    {
        var of = payments.Where(p => p.ServiceType == type).ToList();
        return new ServiceRevenue(of.Count, of.Sum(p => p.Amount));
    }
}
