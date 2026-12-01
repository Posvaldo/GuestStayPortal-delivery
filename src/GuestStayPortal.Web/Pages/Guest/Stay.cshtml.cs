using GuestStayPortal.Web.Modules.GuestAccess.Web;
using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Properties.Domain;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Modules.Services.Domain;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Guest;

public class StayModel(IReservationService reservations, IOrderService orders, IPropertyService properties, IText text) : PageModel
{
    [BindProperty]
    public OrderSelection Selection { get; set; } = new();

    public ReservationDto Reservation { get; private set; } = null!;

    public string PublicCode { get; private set; } = "";

    public string Timezone { get; private set; } = "";

    /// <summary>Chat with the host; null when the property has no usable WhatsApp number.</summary>
    public string? WhatsAppUrl { get; private set; }

    public IReadOnlyList<AvailableServiceDto> Services { get; private set; } = [];

    public IReadOnlyList<OrderDto> Orders { get; private set; } = [];

    public string StatusLabel => Reservation.Status switch
    {
        ReservationStatus.Confirmed => "Confirmada",
        ReservationStatus.Cancelled => "Cancelada",
        _ => "Completada",
    };

    public async Task<IActionResult> OnGetAsync(string publicCode, CancellationToken ct)
    {
        PublicCode = publicCode;
        return await LoadAsync(ct) ? Page() : NotFound();
    }

    /// <summary>One form for everything the guest picked: every chosen service becomes an order, or none does.</summary>
    public async Task<IActionResult> OnPostOrderAsync(string publicCode, CancellationToken ct)
    {
        PublicCode = publicCode;
        ModelState.Clear();
        try
        {
            var inputs = new List<CreateOrderInput>();
            if (!string.IsNullOrEmpty(Selection.ElectricityAmount))
            {
                inputs.Add(new CreateOrderInput(
                    ServiceType.ElectricityContribution, ParsedAmount(), Selection.ElectricityTermsVersion, Selection.AcceptTerms));
            }

            if (Selection.AddLateCheckout)
            {
                inputs.Add(new CreateOrderInput(ServiceType.LateCheckout, null, Selection.LateTermsVersion, Selection.AcceptTerms));
            }

            if (inputs.Count == 0)
            {
                throw new AppError(ErrorCode.Validation, "Elige al menos un servicio para continuar.");
            }

            var created = await orders.CreateBatchAsync(User.GetReservationId(), inputs, ct);

            // The public code is case-sensitive and LowercaseUrls would change a generated link: build the path by hand.
            return Redirect($"/p/{publicCode}/orders?" + string.Join('&', created.Select(o => $"o={o.Id}")));
        }
        catch (AppError error)
        {
            AddError(error);
        }

        return await LoadAsync(ct) ? Page() : NotFound();
    }

    private decimal? ParsedAmount()
    {
        var text = Selection.ElectricityAmount == "custom" ? Selection.ElectricityCustom : Selection.ElectricityAmount;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return DecimalText.TryParseAmount(text, out var parsed)
            ? parsed
            : throw new AppError(
                ErrorCode.Validation,
                "Revisa los datos.",
                new Dictionary<string, string> { ["Amount"] = "Usa punto decimal, por ejemplo 12.50." });
    }

    private void AddError(AppError error)
    {
        if (error.Fields is not { Count: > 0 })
        {
            ModelState.AddModelError("Selection.Summary", text.Error(error.Message));
            return;
        }

        foreach (var (field, message) in error.Fields)
        {
            ModelState.AddModelError($"Selection.{(field == "Amount" ? "ElectricityAmount" : field)}", message);
        }

        ModelState.TranslateErrors(text);
    }

    private async Task<bool> LoadAsync(CancellationToken ct)
    {
        var reservationId = User.GetReservationId();
        var reservation = await reservations.GetAsync(reservationId, ct);
        if (reservation is null)
        {
            // Defensive: the session was valid a moment ago (the authentication handler already
            // checked), but the reservation could not be loaded for this request.
            return false;
        }

        Reservation = reservation;
        var property = await properties.GetAsync(ct);
        Timezone = property?.Timezone ?? "";
        WhatsAppUrl = WhatsAppLink.Build(property?.WhatsappPhone, reservation.GuestFirstName, reservation.ConfirmationCode);
        Services = await orders.ListAvailableAsync(reservationId, ct);
        Orders = await orders.ListByReservationAsync(reservationId, ct);
        return true;
    }
}
