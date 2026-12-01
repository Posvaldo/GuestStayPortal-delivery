using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin;

/// <summary>Which payment events email the signed-in administrator, and where those emails go.</summary>
public class NotificationsModel(INotificationPreferences preferences, IAdminDirectory admins) : PageModel
{
    public const string FieldPrefix = "ev:";

    public IReadOnlyList<(string Type, string Title, string Help, bool Enabled)> Events { get; private set; } = [];

    /// <summary>Shown as the placeholder when <see cref="ContactInput.NotificationEmail"/> is empty.</summary>
    public string LoginEmail { get; private set; } = "";

    [BindProperty]
    public ContactInput Contact { get; set; } = new();

    public async Task OnGetAsync(CancellationToken ct) => await LoadAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var adminId = User.GetAdminUserId();

        // Validate and save the contact first: if it fails, the switches below must stay untouched too.
        try
        {
            await admins.SetNotificationContactAsync(adminId, Contact.NotificationEmail, Contact.NotificationCc, ct);
        }
        catch (AppError error) when (error.Code == ErrorCode.Validation)
        {
            ModelState.AddAppError(error, nameof(Contact));
            await LoadAsync(ct, keepContact: true);
            return Page();
        }

        foreach (var type in NotificationEvents.All)
        {
            await preferences.SetAsync(adminId, type, Request.Form.ContainsKey(FieldPrefix + type), ct);
        }

        TempData["Notice"] = "Notificaciones guardadas.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken ct, bool keepContact = false)
    {
        var current = await preferences.GetAsync(User.GetAdminUserId(), ct);
        Events = NotificationEvents.All.Select(type =>
        {
            var (title, help) = Describe(type);
            return (type, title, help, current[type]);
        }).ToList();

        var admin = await admins.GetAsync(User.GetAdminUserId(), ct);
        LoginEmail = admin?.Email ?? "";
        if (!keepContact)
        {
            Contact = new ContactInput { NotificationEmail = admin?.NotificationEmail, NotificationCc = admin?.NotificationCc };
        }
    }

    public sealed class ContactInput
    {
        public string? NotificationEmail { get; set; }

        public string? NotificationCc { get; set; }
    }

    private static (string Title, string Help) Describe(string type) => type switch
    {
        NotificationEvents.PaymentCaptured => ("Pago recibido", "Un huésped pagó y PayPal confirmó el cobro."),
        NotificationEvents.PaymentDuplicate => ("Cobro duplicado", "Se cobró dos veces el mismo servicio: hay que reembolsar uno en PayPal."),
        NotificationEvents.PaymentUncertain => ("Pago en verificación", "Un pago quedó sin confirmar; normalmente se resuelve solo."),
        NotificationEvents.WebhookDispute => ("Disputa o reversión", "PayPal avisó de una disputa o una reversión."),
        _ => (type, ""),
    };
}
