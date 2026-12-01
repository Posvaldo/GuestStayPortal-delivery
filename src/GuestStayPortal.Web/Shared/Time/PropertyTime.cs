using GuestStayPortal.Web.Shared.Errors;

namespace GuestStayPortal.Web.Shared.Time;

/// <summary>Conversions between UTC instants and the local time of the property (IANA zone).</summary>
public static class PropertyTime
{
    public static bool IsValidZone(string? ianaId) =>
        !string.IsNullOrWhiteSpace(ianaId)
        && TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out var zone)
        && zone.HasIanaId;

    /// <summary>
    /// A local time skipped by a clock change is rejected; a repeated one maps to its
    /// earlier instant.
    /// </summary>
    public static DateTimeOffset ToUtc(DateTime local, string ianaId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ianaId);
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            throw new AppError(ErrorCode.Validation, "La hora indicada no existe en la zona horaria de la propiedad.");
        }

        var offset = zone.IsAmbiguousTime(unspecified)
            ? zone.GetAmbiguousTimeOffsets(unspecified).Max()
            : zone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    public static DateTime ToLocal(DateTimeOffset instant, string ianaId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ianaId);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(instant, zone).DateTime, DateTimeKind.Unspecified);
    }

    /// <summary>Midnight can fall in a clock-change gap in some zones; the day then starts an hour later.</summary>
    public static DateTimeOffset StartOfLocalDayUtc(DateOnly date, string ianaId)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        try
        {
            return ToUtc(midnight, ianaId);
        }
        catch (AppError)
        {
            return ToUtc(midnight.AddHours(1), ianaId);
        }
    }
}
