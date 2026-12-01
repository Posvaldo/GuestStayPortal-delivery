using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

public class PasswordModel(IAdminAuth auth, IAccountMailer mailer) : PageModel
{
    [BindProperty]
    public PasswordInput Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Input.NewPassword != Input.ConfirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Las contraseñas no coinciden.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var sessionId = Guid.Parse(User.FindFirstValue(AdminAuthDefaults.SessionIdClaim)!);
            await auth.ChangePasswordAsync(User.GetAdminUserId(), sessionId, Input.CurrentPassword, Input.NewPassword, ct);
        }
        catch (AppError error) when (error.Code is ErrorCode.Validation or ErrorCode.Unauthenticated)
        {
            ModelState.AddModelError(string.Empty, error.Message);
            return Page();
        }

        await mailer.SendPasswordChangedAsync(User.FindFirstValue(ClaimTypes.Email)!, ct);
        TempData["Notice"] = "Contraseña actualizada. Se cerraron las demás sesiones.";
        return RedirectToPage("/Admin/Index");
    }

    public sealed class PasswordInput
    {
        [Required(ErrorMessage = "Escribe tu contraseña actual.")]
        public string CurrentPassword { get; set; } = "";

        [Required(ErrorMessage = "Escribe la contraseña nueva.")]
        public string NewPassword { get; set; } = "";

        [Required(ErrorMessage = "Repite la contraseña nueva.")]
        public string ConfirmPassword { get; set; } = "";
    }
}
