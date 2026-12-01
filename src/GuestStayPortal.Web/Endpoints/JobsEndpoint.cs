using System.Security.Cryptography;
using System.Text;

using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Shared.Config;

using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Endpoints;

/// <summary>
/// The scheduled work (ADR 0007): an external scheduler POSTs here every few minutes. Anonymous and without
/// antiforgery; the secret in <c>X-Jobs-Secret</c> (compared in constant time) is the only credential. No body in the answer.
/// </summary>
public static class JobsEndpoint
{
    // shortcut: no rate limit on bad secrets (the secret has 32+ characters); add one if the endpoint is ever exposed to the open internet.
    public static void Map(WebApplication app) =>
        app.MapPost("/internal/jobs/run", Run).AllowAnonymous().DisableAntiforgery();

    private static async Task<IResult> Run(HttpRequest request, IOptions<SecurityOptions> security, IOrderService orders, CancellationToken ct)
    {
        var sent = Encoding.UTF8.GetBytes(request.Headers["X-Jobs-Secret"].ToString());
        var expected = Encoding.UTF8.GetBytes(security.Value.JobsSecret);
        if (!CryptographicOperations.FixedTimeEquals(sent, expected))
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        await orders.CancelExpiredAsync(ct); // idempotent: one UPDATE that touches only expired pending orders
        return Results.NoContent();
    }
}
