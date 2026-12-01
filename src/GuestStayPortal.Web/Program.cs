using GuestStayPortal.Web.Endpoints;
using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.GuestAccess;
using GuestStayPortal.Web.Modules.GuestAccess.Web;
using GuestStayPortal.Web.Modules.Notifications;
using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Modules.Payments;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Modules.Services;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.I18n;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPortalOptions(builder.Configuration);
builder.Services.AddDbContext<PortalDbContext>((services, options) =>
    options.UseSqlServer(services.GetRequiredService<IOptions<ConnectionStringsOptions>>().Value.Default));

builder.Services.AddSingleton(TimeProvider.System);

// The key ring lives in the database so antiforgery tokens survive restarts and deployments.
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<PortalDbContext>()
    .SetApplicationName("GuestStayPortal");

builder.Services.AddAuditModule();
builder.Services.AddAuthModule();
builder.Services.AddPropertiesModule();
builder.Services.AddReservationsModule();
builder.Services.AddServicesModule();
builder.Services.AddOrdersModule();
builder.Services.AddNotificationsModule();
builder.Services.AddPaymentsModule();
builder.Services.AddGuestAccessModule();

builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IText>(sp =>
{
    var request = sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request;
    return new Texts(LanguageResolver.Resolve(request?.Cookies[LanguageResolver.CookieName], request?.Headers.AcceptLanguage.ToString()));
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(GuestAuthDefaults.Policy, policy =>
        policy.AddAuthenticationSchemes(GuestAuthDefaults.Scheme).RequireAuthenticatedUser());
});
builder.Services.AddRazorPages(options =>
{
    // Everything under /admin needs the administrator, except the login page itself. Unchanged by
    // the guest scheme below: AdminSession stays the default scheme these conventions fall back to.
    options.Conventions.AuthorizeFolder("/Admin");
    options.Conventions.AllowAnonymousToPage("/Admin/Login");
    options.Conventions.AllowAnonymousToPage("/Admin/Forgot");
    options.Conventions.AllowAnonymousToPage("/Admin/Reset");

    // Everything under /Guest needs a guest session (the "GuestOnly" policy names the GuestSession
    // scheme explicitly), except the public entry page.
    options.Conventions.AuthorizeFolder("/Guest", GuestAuthDefaults.Policy);
    options.Conventions.AllowAnonymousToPage("/Guest/Access");
    options.Conventions.AllowAnonymousToPage("/Guest/Logout");
    options.Conventions.AllowAnonymousToPage("/Guest/Language");
});

var app = builder.Build();

// Basic hardening on every response. No Content-Security-Policy on purpose: the PayPal SDK needs wide allowances
// and a loose policy gives false comfort; revisit with PayPal's published CSP list.
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(self)";
    // Private pages (panel, guest portal) never stay in a browser or proxy cache: the back button after logout must not show them.
    if (context.Request.Path.StartsWithSegments("/admin") || context.Request.Path.StartsWithSegments("/p"))
    {
        headers.CacheControl = "no-store";
    }

    return next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// The dashboard lives at /admin (no trailing slash), so the worker's scope is "/admin" and not "/admin/";
// browsers only allow that, one level above the script, when the script says so.
app.Use((context, next) =>
{
    if (context.Request.Path == "/admin/sw.js")
    {
        context.Response.Headers["Service-Worker-Allowed"] = "/admin";
    }
    else if (context.Request.Path == "/guest/sw.js")
    {
        // The guest portal lives under /p/{code}; the worker script sits at /guest, so it must say so.
        context.Response.Headers["Service-Worker-Allowed"] = "/p";
    }

    return next();
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
QrEndpoint.Map(app);
PayPalWebhookEndpoint.Map(app);
GuestPaymentEndpoints.Map(app);
JobsEndpoint.Map(app);

app.Run();
