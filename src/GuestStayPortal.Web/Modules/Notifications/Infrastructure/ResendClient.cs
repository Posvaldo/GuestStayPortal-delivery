using System.Net.Http.Headers;
using System.Net.Http.Json;

using GuestStayPortal.Web.Shared.Config;

using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Notifications.Infrastructure;

internal interface IEmailSender
{
    /// <summary><paramref name="cc"/> is omitted from the request entirely when null or empty.</summary>
    Task SendAsync(string to, string subject, string textBody, CancellationToken ct, IReadOnlyList<string>? cc = null);
}

/// <summary>Delivery failed. The message never carries the response body, the API key or the recipient.</summary>
internal sealed class NotificationDeliveryException : Exception
{
    public NotificationDeliveryException(string message)
        : base(message)
    {
    }

    public NotificationDeliveryException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>Resend REST client. One attempt, no retries (ADR 0007: nothing depends on a background process).</summary>
internal sealed class ResendClient(HttpClient http, IOptions<ResendOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string textBody, CancellationToken ct, IReadOnlyList<string>? cc = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["from"] = options.Value.From,
            ["to"] = new[] { to },
            ["subject"] = subject,
            ["text"] = textBody,
        };
        if (cc is { Count: > 0 })
        {
            payload["cc"] = cc;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/emails")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new NotificationDeliveryException("Resend could not be reached.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new NotificationDeliveryException($"Resend answered {(int)response.StatusCode}.");
            }
        }
    }
}
