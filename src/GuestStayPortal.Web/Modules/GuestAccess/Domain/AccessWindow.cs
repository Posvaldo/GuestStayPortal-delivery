using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Modules.GuestAccess.Domain;

/// <summary>
/// The guest can enter from the start of the local day of arrival until the start of the local
/// day after departure (Diseño v1 §7, resolving RF-07's ambiguity between the date and the time
/// of arrival in favor of the start of that day).
/// </summary>
public static class AccessWindow
{
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtcExclusive) Of(
        DateTime checkInLocal, DateTime checkOutLocal, string timezone)
    {
        var start = PropertyTime.StartOfLocalDayUtc(DateOnly.FromDateTime(checkInLocal), timezone);
        var end = PropertyTime.StartOfLocalDayUtc(DateOnly.FromDateTime(checkOutLocal).AddDays(1), timezone);
        return (start, end);
    }

    public static bool IsOpen(DateTimeOffset startUtc, DateTimeOffset endUtcExclusive, DateTimeOffset now) =>
        now >= startUtc && now < endUtcExclusive;
}
