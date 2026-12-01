using System.ComponentModel.DataAnnotations;

using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.GuestAccess.Web;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Guest;

public class AccessModel(IPropertyService properties, IGuestAccess guestAccess, IText text) : PageModel
{
    [BindProperty]
    public AccessInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(string publicCode, CancellationToken ct)
    {
        var authenticated = await HttpContext.AuthenticateAsync(GuestAuthDefaults.Scheme);
        if (authenticated.Succeeded)
        {
            return LocalRedirect($"/p/{publicCode}/stay");
        }

        return await ResolvePropertyAsync(publicCode, ct) is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAsync(string publicCode, CancellationToken ct)
    {
        var property = await ResolvePropertyAsync(publicCode, ct);
        if (property is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            ModelState.TranslateErrors(text);
            return Page();
        }

        try
        {
            var clientIdentifier = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var login = await guestAccess.AccessAsync(
                property.Id,
                new GuestAccessInput(Input.GuestFirstName, Input.GuestLastName, Input.ConfirmationCode),
                clientIdentifier,
                ct);
            GuestSessionCookie.Append(HttpContext, login);
            return LocalRedirect($"/p/{publicCode}/stay");
        }
        catch (AppError error)
        {
            ModelState.AddAppError(error);
            ModelState.TranslateErrors(text);
            var page = Page();
            page.StatusCode = error.Code == ErrorCode.RateLimited ? error.Status : StatusCodes.Status200OK;
            return page;
        }
    }

    private async Task<PropertyDto?> ResolvePropertyAsync(string publicCode, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        return property is not null && property.PublicCode == publicCode ? property : null;
    }

    public sealed class AccessInput
    {
        [Required(ErrorMessage = "Escribe tu nombre.")]
        public string GuestFirstName { get; set; } = "";

        [Required(ErrorMessage = "Escribe tu apellido.")]
        public string GuestLastName { get; set; } = "";

        [Required(ErrorMessage = "Escribe el código de confirmación.")]
        public string ConfirmationCode { get; set; } = "";
    }
}
