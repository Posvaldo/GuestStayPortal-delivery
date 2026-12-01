using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using GuestStayPortal.Web.Modules.Payments.Domain;
using GuestStayPortal.Web.Shared.Config;

using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Payments.Infrastructure;

/// <summary>
/// PayPal REST client. Never logs or puts in exception messages: bodies, the client secret or the access token.
/// Writes (create, capture, verify) are never retried; GET order is retried once.
/// </summary>
internal sealed class PayPalClient(
    HttpClient http, IOptions<PayPalOptions> options, PayPalTokenCache tokens, TimeProvider clock) : IPaymentGateway
{
    private const string Usd = "USD";

    private const string TransientKey = "transient";

    private readonly PayPalOptions _options = options.Value;

    public Task<PayPalOrder> CreateOrderAsync(string requestId, IReadOnlyList<PayPalUnitRequest> units, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new
        {
            intent = "CAPTURE",
            purchase_units = units.Select(u => new
            {
                reference_id = u.OrderId.ToString("D"),
                custom_id = u.OrderId.ToString("D"),
                amount = new { currency_code = Usd, value = u.Amount.ToString("F2", CultureInfo.InvariantCulture) },
            }),
        });
        return SendAsync(HttpMethod.Post, "/v2/checkout/orders", body, requestId, false, MapOrder, ct);
    }

    public Task<PayPalOrder> GetOrderAsync(string paypalOrderId, CancellationToken ct) =>
        GetWithRetryAsync(paypalOrderId, ct);

    public async Task<PayPalOrder> CaptureOrderAsync(string paypalOrderId, string requestId, CancellationToken ct)
    {
        try
        {
            return await SendAsync(
                HttpMethod.Post, $"/v2/checkout/orders/{Uri.EscapeDataString(paypalOrderId)}/capture", "{}", requestId,
                true, MapOrder, ct, alreadyCaptured: true);
        }
        catch (AlreadyCapturedSignal)
        {
            try
            {
                return await GetWithRetryAsync(paypalOrderId, ct);
            }
            catch (Exception ex) when (ex is PaymentGatewayException or OperationCanceledException)
            {
                // PayPal just said the capture happened; we only failed to read it back.
                throw new PaymentGatewayException("PayPal order was already captured but could not be read back.", true, ex);
            }
        }
    }

    public async Task<bool> VerifyWebhookAsync(IReadOnlyDictionary<string, string> headers, string rawBody, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookId))
            return false;

        var h = new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
        string? Get(string name) => h.TryGetValue(name, out var v) && v.Length > 0 ? v : null;
        var algo = Get("PAYPAL-AUTH-ALGO");
        var cert = Get("PAYPAL-CERT-URL");
        var id = Get("PAYPAL-TRANSMISSION-ID");
        var sig = Get("PAYPAL-TRANSMISSION-SIG");
        var time = Get("PAYPAL-TRANSMISSION-TIME");
        if (algo is null || cert is null || id is null || sig is null || time is null)
            return false;

        string body;
        try
        {
            using var buffer = new MemoryStream();
            using (var w = new Utf8JsonWriter(buffer))
            {
                w.WriteStartObject();
                w.WriteString("auth_algo", algo);
                w.WriteString("cert_url", cert);
                w.WriteString("transmission_id", id);
                w.WriteString("transmission_sig", sig);
                w.WriteString("transmission_time", time);
                w.WriteString("webhook_id", _options.WebhookId);
                w.WritePropertyName("webhook_event");
                w.WriteRawValue(rawBody); // verbatim: PayPal checks the signature against the exact payload
                w.WriteEndObject();
            }

            body = Encoding.UTF8.GetString(buffer.ToArray());
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            return false; // not valid JSON, so it cannot be a genuine event
        }

        return await SendAsync(
            HttpMethod.Post, "/v1/notifications/verify-webhook-signature", body, null, false,
            root => root.GetProperty("verification_status").GetString() == "SUCCESS", ct);
    }

    private async Task<PayPalOrder> GetWithRetryAsync(string paypalOrderId, CancellationToken ct)
    {
        var path = $"/v2/checkout/orders/{Uri.EscapeDataString(paypalOrderId)}";
        try
        {
            return await SendAsync(HttpMethod.Get, path, null, null, false, MapOrder, ct);
        }
        catch (PaymentGatewayException ex) when (!ct.IsCancellationRequested && ex.Data.Contains(TransientKey))
        {
            return await SendAsync(HttpMethod.Get, path, null, null, false, MapOrder, ct);
        }
    }

    private async Task<T> SendAsync<T>(
        HttpMethod method, string path, string? body, string? requestId, bool unknownOnFailure,
        Func<JsonElement, T> map, CancellationToken ct, bool alreadyCaptured = false)
    {
        var token = await GetTokenAsync(ct);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (requestId is not null) // only the order writes (create, capture) carry a request id
        {
            request.Headers.Add("PayPal-Request-Id", requestId);
            request.Headers.Add("Prefer", "return=representation"); // the default (minimal) omits purchase_units
        }
        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        try
        {
            using var response = await http.SendAsync(request, ct);
            var text = await response.Content.ReadAsStringAsync(ct);

            if (alreadyCaptured && response.StatusCode == HttpStatusCode.UnprocessableEntity && HasIssue(text, "ORDER_ALREADY_CAPTURED"))
                throw new AlreadyCapturedSignal();

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    tokens.Invalidate(token);
                var serverSide = (int)response.StatusCode >= 500;
                var failure = new PaymentGatewayException(
                    $"PayPal {method} {path} returned HTTP {(int)response.StatusCode}.", unknownOnFailure && serverSide);
                if (serverSide)
                    failure.Data[TransientKey] = true;
                throw failure;
            }

            using var doc = JsonDocument.Parse(text);
            return map(doc.RootElement);
        }
        catch (OperationCanceledException ex) when (ct.IsCancellationRequested)
        {
            // Request already went out: for capture the money may have moved, so do not lose that signal.
            if (unknownOnFailure)
                throw new PaymentGatewayException($"PayPal {method} {path} was cancelled after being sent.", true, ex);
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            var failure = new PaymentGatewayException($"PayPal {method} {path} failed: {ex.GetType().Name}.", unknownOnFailure, ex);
            failure.Data[TransientKey] = true;
            throw failure;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {
            throw new PaymentGatewayException($"PayPal {method} {path} returned an unreadable response.", unknownOnFailure, ex);
        }
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        try
        {
            return await tokens.GetAsync(FetchTokenAsync, clock, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new PaymentGatewayException("PayPal authentication failed.", false, ex); // nothing was sent yet
        }
    }

    private async Task<(string Token, TimeSpan Lifetime)> FetchTokenAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/oauth2/token");
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        request.Content = new StringContent("grant_type=client_credentials", Encoding.UTF8, "application/x-www-form-urlencoded");

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new PaymentGatewayException($"PayPal token request returned HTTP {(int)response.StatusCode}.", false);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        return (root.GetProperty("access_token").GetString()!, TimeSpan.FromSeconds(root.GetProperty("expires_in").GetInt32()));
    }

    private static bool HasIssue(string json, string issue)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("details", out var details)
                && details.EnumerateArray().Any(d => d.TryGetProperty("issue", out var i) && i.GetString() == issue);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static PayPalOrder MapOrder(JsonElement root)
    {
        var units = new List<PayPalUnit>();
        foreach (var u in root.GetProperty("purchase_units").EnumerateArray())
        {
            var amount = u.GetProperty("amount");
            var value = Text(amount, "value");
            string? captureId = null, captureStatus = null;
            if (u.TryGetProperty("payments", out var payments)
                && payments.TryGetProperty("captures", out var captures)
                && captures.GetArrayLength() > 0)
            {
                captureId = Text(captures[0], "id");
                captureStatus = Text(captures[0], "status");
            }

            units.Add(new PayPalUnit(
                Text(u, "reference_id"),
                u.TryGetProperty("custom_id", out var custom) ? custom.GetString() : null,
                decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : throw new FormatException("Invalid amount."),
                Text(amount, "currency_code"),
                captureId,
                captureStatus));
        }

        return new PayPalOrder(Text(root, "id"), Text(root, "status"), units);
    }

    // Required string field: JSON null or a wrong type is a malformed response, never a silent null.
    private static string Text(JsonElement e, string name) =>
        e.GetProperty(name).GetString() ?? throw new FormatException($"Missing {name}.");

    private sealed class AlreadyCapturedSignal : Exception;
}
