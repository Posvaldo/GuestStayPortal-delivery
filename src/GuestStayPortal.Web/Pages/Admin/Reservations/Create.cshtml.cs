using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin.Reservations;

public class CreateModel(IReservationService reservations, IPropertyService properties) : PageModel
{
    [BindProperty]
    public ReservationForm Input { get; set; } = new();

    public bool HasProperty { get; private set; }

    public async Task OnGetAsync(CancellationToken ct) => await LoadPropertyAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        // Binding problems (an unreadable date) surface as the module's own messages.
        ModelState.Clear();
        try
        {
            await reservations.CreateAsync(Input.ToInput(), User.GetAdminUserId(), ct);
        }
        catch (AppError error)
        {
            ModelState.AddAppError(error);
            await LoadPropertyAsync(ct);
            return Page();
        }

        TempData["Notice"] = "Reserva registrada.";
        return RedirectToPage("Index");
    }

    private async Task LoadPropertyAsync(CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        HasProperty = property is not null;
        Input.Timezone = property?.Timezone;
    }
}
