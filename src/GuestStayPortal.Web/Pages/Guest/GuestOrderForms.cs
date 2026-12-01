using System.Globalization;

using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.I18n;
using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Pages.Guest;

/// <summary>Raw form values of the services screen; the rules live in the orders module.</summary>
public sealed class OrderSelection
{
    /// <summary>A suggested amount ("5", "10.5"), "custom" or empty when electricity was not chosen.</summary>
    public string? ElectricityAmount { get; set; }

    public string? ElectricityCustom { get; set; }

    public string? ElectricityTermsVersion { get; set; }

    public bool AddLateCheckout { get; set; }

    public string? LateTermsVersion { get; set; }

    public bool AcceptTerms { get; set; }
}

/// <summary>Labels for what the guest sees about the stay and its orders, in the guest's language.</summary>
public static class OrderLabels
{
    /// <summary>"US$10" or "US$37.50".</summary>
    public static string Money(decimal value) =>
        "US$" + (value % 1 == 0 ? value.ToString("0", CultureInfo.InvariantCulture) : value.ToString("0.00", CultureInfo.InvariantCulture));

    public static string Status(OrderDto order, IText t) => order.Status switch
    {
        OrderStatus.Paid => t["status.paid"],
        OrderStatus.Cancelled => t["status.cancelled"],
        _ => order.IsExpired ? t["status.expired"] : t["status.pending"],
    };

    public static string Expiry(OrderDto order, string timezone) =>
        PropertyTime.ToLocal(order.ExpiresAt, timezone).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string Clock(DateTimeOffset instant, string timezone) =>
        PropertyTime.ToLocal(instant, timezone).ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"12 – 15 nov", or "28 oct – 2 nov" when the stay crosses a month.</summary>
    public static string StayRange(DateTime checkIn, DateTime checkOut, IText t) =>
        checkIn.Month == checkOut.Month && checkIn.Year == checkOut.Year
            ? t.Format("range.sameMonth", checkIn.Day, checkOut.Day, t[$"month.{checkOut.Month}"])
            : t.Format("range.crossMonth", checkIn.Day, t[$"month.{checkIn.Month}"], checkOut.Day, t[$"month.{checkOut.Month}"]);

    public static string Nights(DateTime checkIn, DateTime checkOut, IText t)
    {
        var nights = Math.Max(1, (checkOut.Date - checkIn.Date).Days);
        return nights == 1 ? t["nights.one"] : t.Format("nights.many", nights);
    }
}
