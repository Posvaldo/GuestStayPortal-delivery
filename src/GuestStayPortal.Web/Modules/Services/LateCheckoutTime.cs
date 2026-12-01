using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Modules.Services;

public static class LateCheckoutTime
{
    /// <summary>
    /// True when the extended time is strictly later than the local time of the reservation's checkout,
    /// on the same local day (spec v1 RN-07/08). Applied reservation by reservation; there is no fixed cap.
    /// </summary>
    public static bool IsAfterCheckout(TimeOnly extendedUntilLocal, DateTimeOffset checkOutUtc, string propertyTimezone) =>
        TimeOnly.FromDateTime(PropertyTime.ToLocal(checkOutUtc, propertyTimezone)) < extendedUntilLocal;
}
