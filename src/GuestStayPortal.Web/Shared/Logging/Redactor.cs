using System.Text.Json;
using System.Text.Json.Nodes;

namespace GuestStayPortal.Web.Shared.Logging;

/// <summary>Central redaction of sensitive values before anything is logged.</summary>
public static class Redactor
{
    public const string Placeholder = "[REDACTED]";

    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "token", "secret", "authorization", "cardNumber", "cvv", "apiKey", "clientSecret", "paypalSecret",
    };

    private static readonly string[] SensitiveFragments = ["secret", "token", "password"];

    /// <summary>Returns a redacted JSON copy of <paramref name="value"/>; the input is never mutated.</summary>
    public static JsonNode? Redact(object? value)
    {
        var node = value is JsonNode original
            ? original.DeepClone()
            : JsonSerializer.SerializeToNode(value);
        return RedactNode(node);
    }

    private static JsonNode? RedactNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(property => property.Key).ToList())
                {
                    obj[key] = IsSensitive(key) ? Placeholder : RedactNode(Detach(obj, key));
                }

                return obj;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var item = array[i];
                    if (item is JsonObject or JsonArray)
                    {
                        RedactNode(item);
                    }
                }

                return array;
            default:
                return node;
        }
    }

    private static JsonNode? Detach(JsonObject obj, string key)
    {
        var child = obj[key];
        obj[key] = null;
        return child;
    }

    private static bool IsSensitive(string key) =>
        SensitiveKeys.Contains(key)
        || SensitiveFragments.Any(fragment => key.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
