using System.Globalization;

namespace GuestStayPortal.Web.Shared.I18n;

public enum Language
{
    Es,
    En,
}

public static class LanguageResolver
{
    public const string CookieName = "lang";

    /// <summary>The cookie when it holds a supported language, else the browser's best supported one, else Spanish.</summary>
    public static Language Resolve(string? cookie, string? acceptLanguage)
    {
        if (Parse(cookie) is { } chosen)
        {
            return chosen;
        }

        var best = (Language: (Language?)null, Quality: -1.0);
        foreach (var part in (acceptLanguage ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pieces = part.Split(';', StringSplitOptions.TrimEntries);
            var tag = pieces[0];
            var quality = 1.0;
            foreach (var parameter in pieces.Skip(1))
            {
                if (parameter.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(parameter[2..], NumberStyles.Float, CultureInfo.InvariantCulture, out var q))
                {
                    quality = q;
                }
            }

            if (Parse(tag.Split('-')[0]) is { } language && quality > best.Quality)
            {
                best = (language, quality);
            }
        }

        return best.Language ?? Language.Es;
    }

    public static Language? Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "es" => Language.Es,
        "en" => Language.En,
        _ => null,
    };

    public static string Code(Language language) => language == Language.En ? "en" : "es";
}
