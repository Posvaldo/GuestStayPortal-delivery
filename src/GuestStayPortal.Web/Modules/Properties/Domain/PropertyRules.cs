using System.Text.RegularExpressions;

using GuestStayPortal.Web.Shared.Time;

namespace GuestStayPortal.Web.Modules.Properties.Domain;

public static partial class PropertyRules
{
    public const int MaxName = 200;
    public const int MaxAddress = 500;

    /// <summary>Field name → message. Empty when the input is valid.</summary>
    public static IReadOnlyDictionary<string, string> Validate(PropertyInput input)
    {
        var errors = new Dictionary<string, string>();

        var name = input.Name?.Trim() ?? "";
        if (name.Length is 0 or > MaxName)
        {
            errors[nameof(PropertyInput.Name)] = $"Escribe el nombre de la propiedad (máximo {MaxName} caracteres).";
        }

        var address = input.Address?.Trim() ?? "";
        if (address.Length is 0 or > MaxAddress)
        {
            errors[nameof(PropertyInput.Address)] = $"Escribe la dirección (máximo {MaxAddress} caracteres).";
        }

        if (!PropertyTime.IsValidZone(input.Timezone?.Trim()))
        {
            errors[nameof(PropertyInput.Timezone)] =
                "Escribe una zona horaria IANA válida, por ejemplo America/Santo_Domingo.";
        }

        var phone = input.WhatsappPhone?.Trim();
        if (string.IsNullOrEmpty(phone))
        {
            errors[nameof(PropertyInput.WhatsappPhone)] =
                "Escribe el número de WhatsApp: el huésped lo usa para contactarte.";
        }
        else if (!InternationalPhone().IsMatch(phone))
        {
            errors[nameof(PropertyInput.WhatsappPhone)] =
                "Escribe el número en formato internacional, sin espacios: + y de 8 a 15 dígitos.";
        }

        return errors;
    }

    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$")]
    private static partial Regex InternationalPhone();
}
