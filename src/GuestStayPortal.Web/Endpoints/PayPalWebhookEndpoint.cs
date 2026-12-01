using System.Text;

using GuestStayPortal.Web.Modules.Payments;

namespace GuestStayPortal.Web.Endpoints;

/// <summary>
/// PayPal webhook deliveries (spec stage 6 §4.7). Anonymous and without antiforgery: PayPal's signature, checked
/// against PayPal itself, is the only credential. Responses carry no body; logs carry no body, headers or signatures.
/// </summary>
public static class PayPalWebhookEndpoint
{
    private const int MaxBodyBytes = 256 * 1024;

    public static void Map(WebApplication app) =>
        app.MapPost("/webhooks/paypal", Handle).AllowAnonymous().DisableAntiforgery();

    private static async Task<IResult> Handle(HttpRequest request, IPaymentService payments, ILoggerFactory loggers, CancellationToken ct)
    {
        if (request.ContentLength > MaxBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        // Kept byte for byte: PayPal verifies its signature against exactly what it sent.
        using var body = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct)) > 0)
        {
            body.Write(chunk, 0, read);
            if (body.Length > MaxBodyBytes)
            {
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in request.Headers)
        {
            headers[name] = values.Count > 0 ? values[^1] ?? "" : "";
        }

        try
        {
            return await payments.HandleWebhookAsync(headers, Encoding.UTF8.GetString(body.GetBuffer(), 0, (int)body.Length), ct) switch
            {
                WebhookResult.InvalidSignature => Results.StatusCode(StatusCodes.Status400BadRequest),
                WebhookResult.NotConfigured => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
                _ => Results.StatusCode(StatusCodes.Status200OK), // processed, duplicate or ignored
            };
        }
        catch (Exception ex)
        {
            // Transient (PayPal or database down): the event stays retryable and a 500 makes PayPal send it again.
            loggers.CreateLogger(typeof(PayPalWebhookEndpoint)).LogError(ex, "PayPal webhook could not be handled");
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
