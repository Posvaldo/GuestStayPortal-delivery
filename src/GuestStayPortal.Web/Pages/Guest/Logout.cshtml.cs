using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.GuestAccess.Web;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Guest;

public class LogoutModel(IGuestAccess guestAccess) : PageModel
{
    /// <summary>Closing the session is only ever a POST, so a link or an image cannot trigger it.</summary>
    public IActionResult OnGet() => StatusCode(StatusCodes.Status405MethodNotAllowed);

    public async Task<IActionResult> OnPostAsync(string publicCode, CancellationToken ct)
    {
        var token = GuestSessionCookie.Read(HttpContext);
        if (token is not null)
        {
            await guestAccess.LogoutAsync(token, ct);
        }

        GuestSessionCookie.Delete(HttpContext);
        return LocalRedirect($"/p/{publicCode}");
    }
}
