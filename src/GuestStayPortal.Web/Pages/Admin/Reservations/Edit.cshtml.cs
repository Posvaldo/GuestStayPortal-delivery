using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin.Reservations;

public class EditModel(IReservationService reservations, IPropertyService properties, IGuestAccess guestAccess, IOrderService orders) : PageModel
{
    [BindProperty]
    public ReservationForm Input { get; set; } = new();

    public ReservationDto Reservation { get; private set; } = null!;

    public IReadOnlyList<ReservationChangeDto> History { get; private set; } = [];

    public string Timezone { get; private set; } = "";

    public IReadOnlyList<OrderDto> Orders { get; private set; } = [];

    public GuestAccessSummary? Access { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        Input = ReservationForm.From(Reservation, Timezone);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        // Binding problems (an unreadable date) surface as the module's own messages.
        ModelState.Clear();
        try
        {
            await reservations.UpdateAsync(id, Input.ToInput(), User.GetAdminUserId(), ct);
        }
        catch (AppError error)
        {
            return await ShowErrorAsync(id, error, ct);
        }

        // Unconditional: simpler than detecting whether identity fields changed, and a guest
        // session is cheap to re-issue.
        await guestAccess.RevokeSessionsAsync(id, ct);
        TempData["Notice"] = "Cambios guardados.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, CancellationToken ct)
    {
        ModelState.Clear();
        try
        {
            await reservations.CancelAsync(id, User.GetAdminUserId(), ct);
        }
        catch (AppError error)
        {
            return await ShowErrorAsync(id, error, ct);
        }

        await guestAccess.RevokeSessionsAsync(id, ct);
        TempData["Notice"] = "Reserva cancelada.";
        return RedirectToPage(new { id });
    }

    private async Task<IActionResult> ShowErrorAsync(Guid id, AppError error, CancellationToken ct)
    {
        if (error.Code == ErrorCode.NotFound || !await LoadAsync(id, ct))
        {
            return NotFound();
        }

        ModelState.AddAppError(error);
        Input.Timezone = Timezone;
        return Page();
    }

    private async Task<bool> LoadAsync(Guid id, CancellationToken ct)
    {
        var reservation = await reservations.GetAsync(id, ct);
        var property = await properties.GetAsync(ct);
        if (reservation is null || property is null)
        {
            return false;
        }

        Reservation = reservation;
        Timezone = property.Timezone;
        History = await reservations.HistoryAsync(id, ct);
        Orders = await orders.ListByReservationAsync(id, ct);
        Access = (await guestAccess.AccessSummaryAsync([id], ct)).GetValueOrDefault(id);
        return true;
    }
}
