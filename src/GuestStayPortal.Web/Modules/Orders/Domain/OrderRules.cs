using GuestStayPortal.Web.Modules.Services;
using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Modules.Orders.Domain;

public static class OrderRules
{
    /// <summary>A pending order is expired by definition once the clock passes its expiry (ADR 0007); no job has to run.</summary>
    public static bool IsExpired(DateTimeOffset expiresAt, DateTimeOffset now) => now > expiresAt;

    /// <summary>Null when late check-out can be ordered for this reservation; otherwise why not (spec v1 RN-07/08).</summary>
    public static string? LateCheckoutUnavailableReason(
        LateCheckoutConfig config,
        IReadOnlyList<DateOnly> blockedDates,
        DateTimeOffset checkOutUtc,
        string propertyTimezone,
        DateTimeOffset now)
    {
        if (config.ExtendedUntilLocal is not { } extendedUntil)
        {
            return "El late check-out no está disponible.";
        }

        if (blockedDates.Contains(DateOnly.FromDateTime(PropertyTime.ToLocal(checkOutUtc, propertyTimezone))))
        {
            return "El late check-out no está disponible el día de tu salida.";
        }

        if (now > checkOutUtc.AddHours(-config.DeadlineHoursBefore))
        {
            return $"El late check-out se puede contratar hasta {config.DeadlineHoursBefore} horas antes de la salida.";
        }

        return LateCheckoutTime.IsAfterCheckout(extendedUntil, checkOutUtc, propertyTimezone)
            ? null
            : "El late check-out no está disponible para tu hora de salida.";
    }
}
