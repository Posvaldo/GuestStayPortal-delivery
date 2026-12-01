using System.Text.Json;

namespace GuestStayPortal.Web.Modules.Payments.Domain;

/// <summary>The only fields of a PayPal webhook the portal reads; amounts in it are never used.</summary>
internal sealed record WebhookEvent(string Id, string Type, string? PaypalOrderId)
{
    private const int MaxLength = 200; // PaymentWebhookEvent.ProviderEventId and EventType columns

    /// <summary>Null when the body is not a JSON object with a usable <c>id</c> and <c>event_type</c>.</summary>
    public static WebhookEvent? TryParse(string rawBody)
    {
        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;
            var id = Text(root, "id");
            var type = Text(root, "event_type");
            if (string.IsNullOrWhiteSpace(id) || id.Length > MaxLength || string.IsNullOrWhiteSpace(type) || type.Length > MaxLength)
            {
                return null;
            }

            var related = Child(Child(Child(root, "resource"), "supplementary_data"), "related_ids");
            return new WebhookEvent(id, type, Text(related, "order_id") is { Length: > 0 } orderId ? orderId : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonElement? Child(JsonElement? parent, string name) =>
        parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var value) ? value : null;

    private static string? Text(JsonElement? parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
}
