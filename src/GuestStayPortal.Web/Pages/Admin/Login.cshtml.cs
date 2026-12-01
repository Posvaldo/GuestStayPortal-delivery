using System.ComponentModel.DataAnnotations;

using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

public class LoginModel(IAdminAuth auth) : PageModel
{
    [BindProperty]
    public LoginInput Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? LocalRedirect(AdminAuthDefaults.HomePath) : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var clientIdentifier = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var login = await auth.LoginAsync(Input.Email, Input.Password, clientIdentifier, ct, Input.RememberMe);
            AdminSessionCookie.Append(HttpContext, login);
            return LocalRedirect(AdminSessionCookie.SafeReturnPath(ReturnUrl));
        }
        catch (AppError error)
        {
            ModelState.AddModelError(string.Empty, error.Message);
            var page = Page();
            page.StatusCode = error.Code == ErrorCode.RateLimited ? error.Status : StatusCodes.Status200OK;
            return page;
        }
    }

    public sealed class LoginInput
    {
        [Required(ErrorMessage = "Escribe tu correo.")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Escribe tu contraseña.")]
        public string Password { get; set; } = "";

        public bool RememberMe { get; set; }
    }
}
