using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.GuestAccess.Web;

public static class GuestAuthDefaults
{
    public const string Scheme = "GuestSession";
    public const string CookieName = "gsp_guest";
    public const string Policy = "GuestOnly";
    public const string CookiePath = "/p";
    public const string PublicCodeRouteValue = "publicCode";
}

/// <summary>
/// Authenticates the guest from the opaque session cookie. Every request is checked against the
/// stored session, so revoking it (on logout, or when the admin edits or cancels the reservation)
/// takes effect at once.
/// </summary>
internal sealed class GuestSessionHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IGuestAccess guestAccess) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(GuestAuthDefaults.CookieName, out var token) || string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        var identity = await guestAccess.ValidateAsync(token, Context.RequestAborted);
        if (identity is null)
        {
            return AuthenticateResult.NoResult();
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, identity.ReservationId.ToString()),
            new Claim(ClaimTypes.GivenName, identity.GuestFirstName),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var publicCode = Context.GetRouteValue(GuestAuthDefaults.PublicCodeRouteValue)?.ToString();
        Response.Redirect(publicCode is null ? "/" : $"/p/{publicCode}");
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
