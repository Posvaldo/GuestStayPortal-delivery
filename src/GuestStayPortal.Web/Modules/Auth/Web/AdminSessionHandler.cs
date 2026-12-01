using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Auth.Web;

public static class AdminAuthDefaults
{
    public const string Scheme = "AdminSession";
    public const string CookieName = "gsp_admin";
    public const string SessionIdClaim = "sid";
    public const string CookiePath = "/admin";
    public const string LoginPath = "/admin/login";
    public const string HomePath = "/admin";
}

/// <summary>
/// Authenticates the administrator from the opaque session cookie. Every request is checked
/// against the stored session, so revoking it takes effect at once.
/// </summary>
internal sealed class AdminSessionHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAdminAuth auth) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(AdminAuthDefaults.CookieName, out var token) || string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        var identity = await auth.ValidateAsync(token, Context.RequestAborted);
        if (identity is null)
        {
            return AuthenticateResult.NoResult();
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, identity.AdminUserId.ToString()),
            new Claim(ClaimTypes.Email, identity.Email),
            new Claim(AdminAuthDefaults.SessionIdClaim, identity.SessionId.ToString()),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var returnUrl = Request.PathBase + Request.Path + Request.QueryString;
        Response.Redirect($"{AdminAuthDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}");
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
