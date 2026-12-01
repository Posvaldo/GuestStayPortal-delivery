using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Auth.Web;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

public class LogoutModel(IAdminAuth auth) : PageModel
{
    /// <summary>Closing the session is only ever a POST, so a link or an image cannot trigger it.</summary>
    public IActionResult OnGet() => StatusCode(StatusCodes.Status405MethodNotAllowed);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var token = AdminSessionCookie.Read(HttpContext);
        if (token is not null)
        {
            await auth.LogoutAsync(token, ct);
        }

        AdminSessionCookie.Delete(HttpContext);
        return LocalRedirect(AdminAuthDefaults.LoginPath);
    }
}
