using System.Globalization;

using GuestStayPortal.Web.Modules.Payments;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

public class IndexModel(IReservationService reservations, IPropertyService properties, IRevenueService revenue) : PageModel
{
    /// <summary>"yyyy-MM" of the month of the income cards; anything else means the current month.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Month { get; set; }

    public bool HasProperty { get; private set; }

    public DashboardSummary Summary { get; private set; } = new(0, [], []);

    public MonthlyRevenue? Revenue { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        HasProperty = await properties.GetAsync(ct) is not null;
        if (HasProperty)
        {
            Summary = await reservations.DashboardAsync(ct);
            Revenue = await revenue.GetMonthAsync(RevenueLabels.ParseMonth(Month), ct);
        }
    }
}

public static class RevenueLabels
{
    private static readonly string[] Months =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    private static readonly string[] ShortMonths =
        ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    /// <summary>Null when the text is not "yyyy-MM".</summary>
    public static DateOnly? ParseMonth(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? DateOnly.FromDateTime(parsed)
            : null;

    /// <summary>"2026-11", the value of the <c>month</c> query parameter.</summary>
    public static string MonthValue(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>"Noviembre 2026".</summary>
    public static string MonthName(DateOnly month) =>
        char.ToUpperInvariant(Months[month.Month - 1][0]) + Months[month.Month - 1][1..] + " " + month.Year.ToString(CultureInfo.InvariantCulture);

    /// <summary>"USD 185.00".</summary>
    public static string Usd(decimal value) => "USD " + value.ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>"21 nov".</summary>
    public static string Day(DateTime local) =>
        local.Day.ToString(CultureInfo.InvariantCulture) + " " + ShortMonths[local.Month - 1];

    public static string ServiceName(ServiceType type) =>
        type == ServiceType.ElectricityContribution ? "Aporte para la luz" : "Late check-out";

    public static string Count(int count, string one, string many) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
