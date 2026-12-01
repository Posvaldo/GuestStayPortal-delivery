using GuestStayPortal.Web.Modules.Auth.Web;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Services;
using GuestStayPortal.Web.Modules.Services.Domain;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Admin.Services;

public class IndexModel(IServiceCatalog services, IPropertyService properties) : PageModel
{
    private const string AmountHint = "Usa punto decimal y separa con comas, por ejemplo 5, 10.50, 20.";
    private const string PriceHint = "Usa punto decimal, por ejemplo 12.50.";

    // Each form has its own prefix, so an error in one card never shows in another.
    [BindProperty]
    public ElectricityForm Electricity { get; set; } = new();

    [BindProperty]
    public LateCheckoutForm LateCheckout { get; set; } = new();

    [BindProperty]
    public BlockForm Block { get; set; } = new();

    public bool HasProperty { get; private set; }

    public ServiceDto ElectricityService { get; private set; } = null!;

    public ServiceDto LateCheckoutService { get; private set; } = null!;

    public bool NothingConfigured => ElectricityService.Id is null && LateCheckoutService.Id is null;

    /// <summary>Which service tab the page reopens on, so saving one card never jumps back to the other.</summary>
    public string ActiveTab { get; private set; } = "electricity";

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Request.Query["tab"] == "late-checkout")
        {
            ActiveTab = "late-checkout";
        }

        if (await LoadAsync(ct))
        {
            Electricity = ElectricityForm.From(ElectricityService);
            LateCheckout = LateCheckoutForm.From(LateCheckoutService);
        }
    }

    public Task<IActionResult> OnPostSaveElectricityAsync(CancellationToken ct) =>
        RunAsync("Electricity", keepElectricity: true, keepLateCheckout: false, ct, async () =>
        {
            if (!DecimalText.TryParseAmountList(Electricity.SuggestedAmountsText, out var amounts))
            {
                throw FieldError("SuggestedAmountsText", AmountHint);
            }

            var saved = await services.SaveElectricityAsync(
                new ElectricityInput(Electricity.Description, amounts, Electricity.CustomAmountEnabled, Electricity.TermsText),
                User.GetAdminUserId(),
                ct);
            return "Aporte eléctrico guardado." + PublishedNote(ElectricityService, saved);
        });

    public Task<IActionResult> OnPostSaveLateCheckoutAsync(CancellationToken ct) =>
        RunAsync("LateCheckout", keepElectricity: false, keepLateCheckout: true, ct, async () =>
        {
            decimal? price = null;
            if (!string.IsNullOrWhiteSpace(LateCheckout.PriceText))
            {
                price = DecimalText.TryParseAmount(LateCheckout.PriceText, out var parsed) ? parsed : throw FieldError("PriceText", PriceHint);
            }

            var saved = await services.SaveLateCheckoutAsync(
                new LateCheckoutInput(
                    LateCheckout.Description, price, LateCheckout.ExtendedUntilLocal, LateCheckout.DeadlineHoursBefore, LateCheckout.TermsText),
                User.GetAdminUserId(),
                ct);
            return "Late check-out guardado." + PublishedNote(LateCheckoutService, saved);
        });

    public Task<IActionResult> OnPostSetElectricityActiveAsync(bool activate, CancellationToken ct) =>
        RunAsync("Electricity", keepElectricity: false, keepLateCheckout: false, ct, () => SetActiveAsync(ServiceType.ElectricityContribution, activate, ct));

    public Task<IActionResult> OnPostSetLateCheckoutActiveAsync(bool activate, CancellationToken ct) =>
        RunAsync("LateCheckout", keepElectricity: false, keepLateCheckout: false, ct, () => SetActiveAsync(ServiceType.LateCheckout, activate, ct));

    public Task<IActionResult> OnPostAddBlockedDateAsync(CancellationToken ct) =>
        RunAsync("Block", keepElectricity: false, keepLateCheckout: false, ct, async () =>
        {
            var date = Block.Date ?? throw FieldError("Date", "Elige la fecha que quieres bloquear.");
            await services.AddBlockedDateAsync(ServiceType.LateCheckout, date, Block.Reason, User.GetAdminUserId(), ct);
            return "Fecha bloqueada.";
        });

    public Task<IActionResult> OnPostRemoveBlockedDateAsync(CancellationToken ct) =>
        RunAsync("Block", keepElectricity: false, keepLateCheckout: false, ct, async () =>
        {
            var date = Block.Date ?? throw FieldError("Date", "Elige la fecha que quieres desbloquear.");
            await services.RemoveBlockedDateAsync(ServiceType.LateCheckout, date, User.GetAdminUserId(), ct);
            return "Fecha desbloqueada.";
        });

    /// <summary>True when the terms written in the box have no published version yet.</summary>
    public static bool HasUnpublishedTerms(ServiceDto service) =>
        !string.IsNullOrEmpty(service.TermsText) && service.PublishedTerms?.Text != service.TermsText;

    private async Task<string> SetActiveAsync(ServiceType type, bool activate, CancellationToken ct)
    {
        var saved = await services.SetActiveAsync(type, activate, User.GetAdminUserId(), ct);
        return activate
            ? $"{saved.Name} activado (condiciones {saved.PublishedTerms?.Version})."
            : $"{saved.Name} desactivado.";
    }

    private async Task<IActionResult> RunAsync(string prefix, bool keepElectricity, bool keepLateCheckout, CancellationToken ct, Func<Task<string>> action)
    {
        ActiveTab = prefix == "Electricity" ? "electricity" : "late-checkout";

        // Binding problems (an unreadable time) surface as the module's own messages.
        ModelState.Clear();
        if (!await LoadAsync(ct))
        {
            return Page();
        }

        try
        {
            TempData["Notice"] = await action();
            return RedirectToPage(new { tab = ActiveTab });
        }
        catch (AppError error)
        {
            AddError(error, prefix);
        }

        if (!keepElectricity)
        {
            Electricity = ElectricityForm.From(ElectricityService);
        }

        if (!keepLateCheckout)
        {
            LateCheckout = LateCheckoutForm.From(LateCheckoutService);
        }

        return Page();
    }

    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        HasProperty = await properties.GetAsync(ct) is not null;
        if (HasProperty)
        {
            var all = await services.ListAsync(ct);
            ElectricityService = all.Single(s => s.Type == ServiceType.ElectricityContribution);
            LateCheckoutService = all.Single(s => s.Type == ServiceType.LateCheckout);
        }

        return HasProperty;
    }

    private void AddError(AppError error, string prefix)
    {
        // The summary key is read by the view; field errors go next to their input.
        if (error.Fields is not { Count: > 0 } || error.Code == ErrorCode.BusinessRule)
        {
            ModelState.AddModelError($"{prefix}.Summary", error.Message);
        }

        foreach (var (field, message) in error.Fields ?? new Dictionary<string, string>())
        {
            ModelState.AddModelError($"{prefix}.{FormField(field)}", message);
        }
    }

    /// <summary>The module names the value; the form names the text box it came from.</summary>
    private static string FormField(string field) => field switch
    {
        "SuggestedAmounts" => "SuggestedAmountsText",
        "Price" => "PriceText",
        _ => field,
    };

    private static AppError FieldError(string field, string message) =>
        new(ErrorCode.Validation, "Revisa los datos.", new Dictionary<string, string> { [field] = message });

    private static string PublishedNote(ServiceDto before, ServiceDto after) =>
        after.IsActive && after.PublishedTerms is { } published && published.Version != before.PublishedTerms?.Version
            ? $" Se publicó la versión {published.Version} de las condiciones."
            : "";
}
