using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GuestStayPortal.Web.Pages.Guest;

/// <summary>Stores the guest's language in a cookie and goes back to where they were (local pages only).</summary>
public class LanguageModel : PageModel
{
    public IActionResult OnGet() => NotFound();

    public IActionResult OnPost(string publicCode, string? lang, string? returnUrl)
    {
        if (LanguageResolver.Parse(lang) is { } language)
        {
            Response.Cookies.Append(LanguageResolver.CookieName, LanguageResolver.Code(language), new CookieOptions
            {
                Path = "/",
                MaxAge = TimeSpan.FromDays(365),
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                HttpOnly = true,
                IsEssential = true,
            });
        }

        // An absolute or protocol-relative address would turn this into an open redirect.
        var target = !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//", StringComparison.Ordinal)
            && !returnUrl.StartsWith("/\\", StringComparison.Ordinal) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : $"/p/{publicCode}";
        return Redirect(target);
    }
}
