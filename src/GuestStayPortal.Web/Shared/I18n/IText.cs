using System.Globalization;
using System.Text.RegularExpressions;

namespace GuestStayPortal.Web.Shared.I18n;

public interface IText
{
    Language Language { get; }

    /// <summary>The text for the key in the current language; Spanish when English lacks it; the key itself when neither has it.</summary>
    string this[string key] { get; }

    string Format(string key, params object[] args);

    /// <summary>A service message (written in Spanish by the modules) in the current language; unknown messages come back unchanged.</summary>
    string Error(string message);
}

public sealed class Texts(Language language, IReadOnlyDictionary<string, string>? extraSpanishOnly = null) : IText
{
    public Language Language { get; } = language;

    public string this[string key]
    {
        get
        {
            if (Language == Language.En && TextCatalog.En.TryGetValue(key, out var english))
            {
                return english;
            }

            if (TextCatalog.Es.TryGetValue(key, out var spanish))
            {
                return spanish;
            }

            return extraSpanishOnly is not null && extraSpanishOnly.TryGetValue(key, out var extra) ? extra : key;
        }
    }

    public string Format(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, this[key], args);

    public string Error(string message)
    {
        if (Language != Language.En)
        {
            return message;
        }

        if (TextCatalog.ErrorMessagesEn.TryGetValue(message, out var known))
        {
            return known;
        }

        foreach (var (pattern, replacement) in TextCatalog.ErrorPatternsEn)
        {
            if (pattern.IsMatch(message))
            {
                return pattern.Replace(message, replacement);
            }
        }

        return message;
    }
}
