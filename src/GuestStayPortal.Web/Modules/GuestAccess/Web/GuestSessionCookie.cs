using System.Security.Claims;

namespace GuestStayPortal.Web.Modules.GuestAccess.Web;

/// <summary>The guest session cookie: HttpOnly, SameSite=Lax, limited to the public guest pages.</summary>
public static class GuestSessionCookie
{
    public static void Append(HttpContext context, GuestLoginResult login) =>
        context.Response.Cookies.Append(GuestAuthDefaults.CookieName, login.Token, Options(context));

    public static string? Read(HttpContext context) =>
        context.Request.Cookies.TryGetValue(GuestAuthDefaults.CookieName, out var token) ? token : null;

    public static void Delete(HttpContext context) =>
        context.Response.Cookies.Delete(GuestAuthDefaults.CookieName, Options(context));

    public static Guid GetReservationId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The request has no authenticated guest."));

    private static CookieOptions Options(HttpContext context)
    {
        // A session cookie, with no Expires: the authority on session lifetime is the server
        // (GuestSession.ExpiresAt), not the cookie (see AdminSessionCookie for the incident this
        // avoids: a server-clock-derived Expires was judged against the real wall clock by the
        // HttpClient cookie jar and dropped).
        var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
        return new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment() || context.Request.IsHttps,
            Path = GuestAuthDefaults.CookiePath,
            IsEssential = true,
        };
    }
}
