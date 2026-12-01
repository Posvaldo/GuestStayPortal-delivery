using System.Globalization;
using System.Text.RegularExpressions;

namespace GuestStayPortal.Web.Modules.Services.Domain;

/// <summary>
/// Amounts travel as text with a dot decimal and nothing else, so the result never depends on the
/// culture of the server. The comma is the list separator.
/// </summary>
public static partial class DecimalText
{
    public static bool TryParseAmount(string? text, out decimal value)
    {
        value = 0;
        var trimmed = text?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && PlainAmount().IsMatch(trimmed)
            && decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseAmountList(string? text, out IReadOnlyList<decimal> amounts)
    {
        var list = new List<decimal>();
        amounts = list;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        foreach (var part in text.Split(','))
        {
            if (!TryParseAmount(part, out var amount))
            {
                return false;
            }

            list.Add(amount);
        }

        return true;
    }

    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)?$")]
    private static partial Regex PlainAmount();
}
