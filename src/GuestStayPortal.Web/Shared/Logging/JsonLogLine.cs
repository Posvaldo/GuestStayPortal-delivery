using System.Text.Json.Nodes;

namespace GuestStayPortal.Web.Shared.Logging;

public static class JsonLogLine
{
    /// <summary>Formats one JSON log line; the context is redacted before it is written.</summary>
    public static string Format(string level, string message, object? context, DateTimeOffset time)
    {
        var line = new JsonObject
        {
            ["level"] = level,
            ["msg"] = message,
            ["ctx"] = Redactor.Redact(context),
            ["time"] = time.ToUniversalTime().ToString("O"),
        };
        return line.ToJsonString();
    }
}
