using GuestStayPortal.Web.Modules.GuestAccess.Web;
using GuestStayPortal.Web.Modules.Payments;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;

namespace GuestStayPortal.Web.Endpoints;

/// <summary>
/// The guest's PayPal calls (spec stage 6 §4): create the PayPal order and capture it. The bodies carry ids only:
/// amounts always come from the stored orders, so any other JSON field is ignored. Plain JSON errors, never redirects.
/// </summary>
public static class GuestPaymentEndpoints
{
    private const int MaxOrders = 10;

    public sealed record CreateRequest(List<Guid>? OrderIds);

    public sealed record CaptureRequest(string? Id);

    public static void Map(WebApplication app)
    {
        // Authorization is checked by hand: the guest challenge redirects, and these callers (fetch) need a 401.
        app.MapPost("/p/{publicCode}/pay/create", (HttpContext http, CreateRequest? body, IPaymentService payments) =>
            Guarded(http, async (reservationId, ct) =>
            {
                var ids = body?.OrderIds;
                if (ids is not { Count: > 0 and <= MaxOrders } || ids.Distinct().Count() != ids.Count)
                {
                    throw new AppError(ErrorCode.Validation, $"Elige entre 1 y {MaxOrders} pedidos distintos.");
                }

                return Results.Ok(new { id = await payments.CreateAsync(reservationId, ids, ct) });
            })).AllowAnonymous().DisableAntiforgery();

        app.MapPost("/p/{publicCode}/pay/capture", (HttpContext http, CaptureRequest? body, IPaymentService payments) =>
            Guarded(http, async (reservationId, ct) =>
            {
                if (string.IsNullOrWhiteSpace(body?.Id) || body.Id.Length > 64)
                {
                    throw new AppError(ErrorCode.Validation, "Falta el identificador del pago.");
                }

                return await payments.CaptureAsync(reservationId, body.Id, ct) switch
                {
                    PaymentOutcome.Paid => Results.Ok(new { status = "paid" }),
                    PaymentOutcome.Verifying => Results.Ok(new { status = "verifying" }),
                    PaymentOutcome.Rejected r => Error(new AppError(ErrorCode.BusinessRule, r.Reason), http.RequestServices.GetRequiredService<IText>()),
                    _ => throw new InvalidOperationException("Unknown payment outcome."),
                };
            })).AllowAnonymous().DisableAntiforgery();
    }

    private static async Task<IResult> Guarded(HttpContext http, Func<Guid, CancellationToken, Task<IResult>> action)
    {
        var text = http.RequestServices.GetRequiredService<IText>();
        var auth = await http.AuthenticateAsync(GuestAuthDefaults.Scheme);
        if (!auth.Succeeded)
        {
            return Error(new AppError(ErrorCode.Unauthenticated, "Tu sesión terminó. Vuelve a entrar."), text);
        }

        http.User = auth.Principal;

        if (http.Request.Headers.Origin is { Count: > 0 } origin
            && !string.Equals(origin[0], $"{http.Request.Scheme}://{http.Request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            return Error(new AppError(ErrorCode.Forbidden, "Origen no permitido."), text);
        }

        try
        {
            await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        }
        catch (AntiforgeryValidationException)
        {
            return Error(new AppError(ErrorCode.Validation, "La página caducó. Recárgala e inténtalo de nuevo."), text);
        }

        try
        {
            return await action(http.User.GetReservationId(), http.RequestAborted);
        }
        catch (AppError error)
        {
            return Error(error, text);
        }
        catch (PaymentGatewayException)
        {
            return Json(StatusCodes.Status502BadGateway,
                new ErrorBody("INTERNAL", text.Error("No pudimos comunicarnos con PayPal. Inténtalo de nuevo en unos minutos."), null));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(GuestPaymentEndpoints))
                .LogError(ex, "Guest payment request failed");
            return Json(StatusCodes.Status500InternalServerError, AppError.ToErrorBody(ex));
        }
    }

    private static IResult Error(AppError error, IText? text = null)
    {
        var body = AppError.ToErrorBody(error);
        return Json(error.Status, text is null ? body : body with { Message = text.Error(body.Message) });
    }

    private static IResult Json(int status, ErrorBody body) => Results.Json(body, statusCode: status);
}
