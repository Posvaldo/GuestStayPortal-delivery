using System.ComponentModel.DataAnnotations;

using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Shared.Config;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Pages.Admin;

public class ForgotModel(IAdminAuth auth, IAccountMailer mailer, IOptions<AppOptions> app) : PageModel
{
    [BindProperty]
    public ForgotInput Input { get; set; } = new();

    /// <summary>True after any valid submit: the answer never says whether the email is registered.</summary>
    public bool Sent { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var ticket = await auth.CreatePasswordResetAsync(Input.Email, ct);
        if (ticket is not null)
        {
            var link = $"{app.Value.BaseUrl.TrimEnd('/')}/admin/reset?token={Uri.EscapeDataString(ticket.Token)}";
            await mailer.SendPasswordResetLinkAsync(ticket.Email, link, ticket.ValidFor, ct);
        }

        Sent = true;
        return Page();
    }

    public sealed class ForgotInput
    {
        [Required(ErrorMessage = "Escribe tu correo.")]
        public string Email { get; set; } = "";
    }
}
