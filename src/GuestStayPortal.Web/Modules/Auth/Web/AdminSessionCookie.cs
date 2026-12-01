using System.Security.Claims;

namespace GuestStayPortal.Web.Modules.Auth.Web;

/// <summary>The admin session cookie: HttpOnly, SameSite=Lax, limited to the panel.</summary>
public static class AdminSessionCookie
{
    public static void Append(HttpContext context, LoginResult login) =>
        context.Response.Cookies.Append(
            AdminAuthDefaults.CookieName, login.Token, Options(context, login.Persistent ? login.ExpiresAt : null));

    public static string? Read(HttpContext context) =>
        context.Request.Cookies.TryGetValue(AdminAuthDefaults.CookieName, out var token) ? token : null;

    public static void Delete(HttpContext context) =>
        context.Response.Cookies.Delete(AdminAuthDefaults.CookieName, Options(context));

    public static Guid GetAdminUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The request has no authenticated administrator."));

    /// <summary>The path is used only if it stays inside the panel; anything else goes to the dashboard.</summary>
    public static string SafeReturnPath(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Contains('\\') || returnUrl.StartsWith("//", StringComparison.Ordinal))
        {
            return AdminAuthDefaults.HomePath;
        }

        var insidePanel = returnUrl == AdminAuthDefaults.HomePath
            || returnUrl.StartsWith(AdminAuthDefaults.HomePath + "/", StringComparison.Ordinal)
            || returnUrl.StartsWith(AdminAuthDefaults.HomePath + "?", StringComparison.Ordinal);
        return insidePanel ? returnUrl : AdminAuthDefaults.HomePath;
    }

    private static CookieOptions Options(HttpContext context, DateTimeOffset? expires = null)
    {
        // A session cookie, with no Expires, unless the administrator asked to stay signed in: the authority on
        // session lifetime is the server (AdminSession.ExpiresAt plus the idle check), not the cookie. A persistent
        // cookie is only needed so the browser keeps it after closing; the server still ends the session.
        var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
        return new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment() || context.Request.IsHttps,
            Path = AdminAuthDefaults.CookiePath,
            IsEssential = true,
            Expires = expires,
        };
    }
}
