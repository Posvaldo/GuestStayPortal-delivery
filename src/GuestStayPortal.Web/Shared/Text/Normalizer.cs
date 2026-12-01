using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GuestStayPortal.Web.Shared.Text;

/// <summary>
/// The single place where the <c>*Normalized</c> values are computed (RF-04). The database
/// compares them exactly (binary collation), so every comparison must go through here.
/// </summary>
public static partial class Normalizer
{
    /// <summary>Names: no diacritics, lower case, trimmed, single spaces.</summary>
    public static string Name(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return CollapseSpaces(builder.ToString()).ToLowerInvariant().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Confirmation codes: composed form, upper case, trimmed, single spaces; diacritics are kept.</summary>
    public static string Code(string value) =>
        CollapseSpaces(value.Normalize(NormalizationForm.FormC)).ToUpperInvariant();

    private static string CollapseSpaces(string value) => Whitespace().Replace(value, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
