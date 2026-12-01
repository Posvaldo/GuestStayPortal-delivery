using GuestStayPortal.Web.Modules.Services;
using GuestStayPortal.Web.Modules.Services.Domain;

namespace GuestStayPortal.Web.Pages.Admin.Services;

/// <summary>Raw form values; the rules live in the services module.</summary>
public sealed class ElectricityForm
{
    /// <summary>Starting point for a never-configured service; the host edits or replaces it before activating.</summary>
    public const string DefaultTerms =
        "El aporte para la luz es una contribución opcional del huésped al costo eléctrico durante su estancia. " +
        "El pago se coordina directamente con el anfitrión y no condiciona el uso de la propiedad ni el resto de la reserva.";

    public string? Description { get; set; }

    /// <summary>Comma separated, dot decimal ("5, 10.50, 20").</summary>
    public string? SuggestedAmountsText { get; set; }

    public bool CustomAmountEnabled { get; set; }

    public string? TermsText { get; set; }

    public static ElectricityForm From(ServiceDto service) => new()
    {
        Description = service.Description,
        SuggestedAmountsText = string.Join(", ", service.Electricity!.SuggestedAmounts.Select(DecimalText.Format)),
        CustomAmountEnabled = service.Electricity.CustomAmountEnabled,
        TermsText = string.IsNullOrWhiteSpace(service.TermsText) ? DefaultTerms : service.TermsText,
    };
}

public sealed class LateCheckoutForm
{
    /// <summary>Starting point for a never-configured service; the host edits or replaces it before activating.</summary>
    public const string DefaultTerms =
        "El late check-out extiende la hora de salida sujeto a disponibilidad. El precio y la hora máxima se confirman al contratarlo; " +
        "si no se solicita antes del plazo indicado, la salida será la hora original de la reserva.";

    public string? Description { get; set; }

    public string? PriceText { get; set; }

    public TimeOnly? ExtendedUntilLocal { get; set; }

    public int DeadlineHoursBefore { get; set; } = ServiceRules.DefaultDeadlineHours;

    public string? TermsText { get; set; }

    public static LateCheckoutForm From(ServiceDto service) => new()
    {
        Description = service.Description,
        PriceText = service.LateCheckout!.Price is { } price ? DecimalText.Format(price) : null,
        ExtendedUntilLocal = service.LateCheckout.ExtendedUntilLocal,
        DeadlineHoursBefore = service.LateCheckout.DeadlineHoursBefore,
        TermsText = string.IsNullOrWhiteSpace(service.TermsText) ? DefaultTerms : service.TermsText,
    };
}

public sealed class BlockForm
{
    public DateOnly? Date { get; set; }

    public string? Reason { get; set; }
}

/// <summary>What the status block of a service card shows.</summary>
public sealed record ServiceStatusModel(ServiceDto Service, string Handler, string? Summary, bool HasUnpublishedTerms);
