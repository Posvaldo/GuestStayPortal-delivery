using System.ComponentModel.DataAnnotations;

using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

public class ResetModel(IAdminAuth auth, IAccountMailer mailer) : PageModel
{
    [BindProperty]
    public ResetInput Input { get; set; } = new();

    public bool Done { get; private set; }

    // shortcut: the link is only checked on submit, so a dead link shows its error after typing the password.
    public void OnGet() => Input.Token = Request.Query["token"].ToString();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Input.Password != Input.ConfirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Las contraseñas no coinciden.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var email = await auth.ResetPasswordAsync(Input.Token, Input.Password, ct);
            await mailer.SendPasswordChangedAsync(email, ct);
            Done = true;
        }
        catch (AppError error) when (error.Code == ErrorCode.Validation)
        {
            ModelState.AddModelError(string.Empty, error.Message);
        }

        return Page();
    }

    public sealed class ResetInput
    {
        public string Token { get; set; } = "";

        [Required(ErrorMessage = "Escribe la contraseña nueva.")]
        public string Password { get; set; } = "";

        [Required(ErrorMessage = "Repite la contraseña nueva.")]
        public string ConfirmPassword { get; set; } = "";
    }
}
