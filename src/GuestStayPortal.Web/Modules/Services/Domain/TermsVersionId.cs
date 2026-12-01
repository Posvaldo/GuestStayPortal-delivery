using System.Globalization;

namespace GuestStayPortal.Web.Modules.Services.Domain;

/// <summary>The visible identifier of a published terms version: "v1", "v2", ...</summary>
public static class TermsVersionId
{
    public static string Format(int number) =>
        number >= 1 ? $"v{number}" : throw new ArgumentOutOfRangeException(nameof(number));

    public static bool TryParse(string? text, out int number)
    {
        number = 0;
        return text is { Length: > 1 } && text[0] == 'v' && text[1] != '0'
            && text.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0
            && int.TryParse(text.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
}
