using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin.Reservations;

public class IndexModel(IReservationService reservations, IPropertyService properties, IGuestAccess guestAccess) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true, Name = "status")]
    public ReservationStatus? Status { get; set; }

    [BindProperty(SupportsGet = true, Name = "from")]
    public DateOnly? From { get; set; }

    [BindProperty(SupportsGet = true, Name = "to")]
    public DateOnly? To { get; set; }

    // "page" is taken by Razor Pages routing, hence "p".
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public bool HasProperty { get; private set; }

    public bool HasFilters => !string.IsNullOrWhiteSpace(Q) || Status is not null || From is not null || To is not null;

    public ReservationPage Result { get; private set; } = new([], 0, 1, 1);

    public string Timezone { get; private set; } = "";

    public IReadOnlyDictionary<Guid, GuestAccessSummary> Access { get; private set; } = new Dictionary<Guid, GuestAccessSummary>();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        HasProperty = property is not null;
        if (HasProperty)
        {
            Timezone = property!.Timezone;
            Result = await reservations.ListAsync(new ReservationFilter(Status, From, To, Q, PageNumber), ct);
            Access = await guestAccess.AccessSummaryAsync(Result.Items.Select(r => r.Id).ToArray(), ct);
        }
    }
}
