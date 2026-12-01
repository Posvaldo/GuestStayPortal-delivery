namespace GuestStayPortal.Web.Modules.Services.Domain;

public static class ServiceRules
{
    public const int MinTermsLength = 20;
    public const int MaxTermsLength = 5000;
    public const decimal MaxElectricityAmount = 500m;
    public const decimal MaxLateCheckoutPrice = 10000m;
    public const int MinDeadlineHours = 1;
    public const int MaxDeadlineHours = 72;
    public const int DefaultDeadlineHours = 12;
    public const int MaxSuggestedAmounts = 10;
    public const int MaxDescriptionLength = 500;
    public const int MaxBlockReasonLength = 200;

    /// <summary>Null when valid. Callers pass the text already normalized (<see cref="TermsDigest.Normalize"/>).</summary>
    public static string? ValidateTerms(string? termsText) =>
        termsText is { Length: >= MinTermsLength and <= MaxTermsLength }
            ? null
            : $"Escribe las condiciones ({MinTermsLength} a {MaxTermsLength} caracteres).";

    public static string? ValidateElectricityAmount(decimal amount) =>
        amount > 0 && amount <= MaxElectricityAmount && HasAtMostTwoDecimals(amount)
            ? null
            : $"El importe debe ser mayor que 0, tener como máximo 2 decimales y no superar USD {MaxElectricityAmount:0}.";

    public static string? ValidateAmountList(IReadOnlyList<decimal> amounts)
    {
        if (amounts.Count > MaxSuggestedAmounts)
        {
            return $"Indica como máximo {MaxSuggestedAmounts} importes sugeridos.";
        }

        foreach (var amount in amounts)
        {
            if (ValidateElectricityAmount(amount) is { } error)
            {
                return error;
            }
        }

        return amounts.Distinct().Count() == amounts.Count ? null : "No repitas importes sugeridos.";
    }

    public static string? ValidatePrice(decimal price) =>
        price > 0 && price <= MaxLateCheckoutPrice && HasAtMostTwoDecimals(price)
            ? null
            : $"El precio debe ser mayor que 0, tener como máximo 2 decimales y no superar USD {MaxLateCheckoutPrice:0}.";

    public static string? ValidateDeadlineHours(int hours) =>
        hours is >= MinDeadlineHours and <= MaxDeadlineHours
            ? null
            : $"El plazo debe estar entre {MinDeadlineHours} y {MaxDeadlineHours} horas.";

    public static string? ValidateDescription(string? description) =>
        description is null || description.Length <= MaxDescriptionLength
            ? null
            : $"La descripción admite como máximo {MaxDescriptionLength} caracteres.";

    public static string? ValidateBlockReason(string? reason) =>
        reason is null || reason.Length <= MaxBlockReasonLength
            ? null
            : $"El motivo admite como máximo {MaxBlockReasonLength} caracteres.";

    public static string? ValidateBlockedDate(DateOnly date, DateOnly today) =>
        date >= today ? null : "No se pueden bloquear fechas pasadas.";

    /// <summary>Field → message for what is missing to activate. Empty when complete.</summary>
    public static IReadOnlyDictionary<string, string> ElectricityGaps(
        string? normalizedTerms, IReadOnlyList<decimal> amounts, bool customAmountEnabled)
    {
        var gaps = new Dictionary<string, string>();
        AddTermsGap(gaps, normalizedTerms);
        if (amounts.Count == 0 && !customAmountEnabled)
        {
            gaps["SuggestedAmounts"] = "Indica al menos un importe sugerido o permite un importe personalizado.";
        }

        return gaps;
    }

    public static IReadOnlyDictionary<string, string> LateCheckoutGaps(
        string? normalizedTerms, decimal? price, TimeOnly? extendedUntilLocal, int deadlineHours)
    {
        var gaps = new Dictionary<string, string>();
        AddTermsGap(gaps, normalizedTerms);
        if (price is null || ValidatePrice(price.Value) is not null)
        {
            gaps["Price"] = "Indica el precio del late check-out.";
        }

        if (extendedUntilLocal is null)
        {
            gaps["ExtendedUntilLocal"] = "Indica la hora máxima de salida.";
        }

        if (ValidateDeadlineHours(deadlineHours) is { } deadlineError)
        {
            gaps["DeadlineHoursBefore"] = deadlineError;
        }

        return gaps;
    }

    private static void AddTermsGap(Dictionary<string, string> gaps, string? normalizedTerms)
    {
        if (ValidateTerms(normalizedTerms) is { } error)
        {
            gaps["TermsText"] = error;
        }
    }

    private static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;
}
