using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Pages.Admin;

public class PropertyModel(IPropertyService properties, IOptions<AppOptions> appOptions) : PageModel
{
    [BindProperty]
    public PropertyForm Input { get; set; } = new();

    public string? PublicCode { get; private set; }

    public string BaseUrl => appOptions.Value.BaseUrl;

    public async Task OnGetAsync(CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        PublicCode = property?.PublicCode;
        if (property is not null)
        {
            Input = new PropertyForm
            {
                Name = property.Name,
                Address = property.Address,
                Timezone = property.Timezone,
                WhatsappPhone = property.WhatsappPhone,
            };
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        try
        {
            await properties.SaveAsync(
                new PropertyInput(Input.Name ?? "", Input.Address ?? "", Input.Timezone ?? "", Input.WhatsappPhone),
                User.GetAdminUserId(),
                ct);
        }
        catch (AppError error)
        {
            ModelState.AddAppError(error);
            PublicCode = (await properties.GetAsync(ct))?.PublicCode;
            return Page();
        }

        TempData["Notice"] = "Datos de la propiedad guardados.";
        return RedirectToPage();
    }

    /// <summary>Raw form values; the rules live in the property module.</summary>
    public sealed class PropertyForm
    {
        public string? Name { get; set; }

        public string? Address { get; set; }

        public string? Timezone { get; set; }

        public string? WhatsappPhone { get; set; }
    }
}
