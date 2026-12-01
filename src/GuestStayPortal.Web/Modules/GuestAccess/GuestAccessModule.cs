using GuestStayPortal.Web.Modules.GuestAccess.Infrastructure;
using GuestStayPortal.Web.Modules.GuestAccess.Web;

using Microsoft.AspNetCore.Authentication;

namespace GuestStayPortal.Web.Modules.GuestAccess;

public static class GuestAccessModule
{
    public static IServiceCollection AddGuestAccessModule(this IServiceCollection services)
    {
        services.AddScoped<IGuestAccess, GuestAccessService>();
        // No default scheme here: AdminSession stays the default (set by AddAuthModule), so no
        // admin page changes behavior. This scheme only runs where a policy names it explicitly.
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, GuestSessionHandler>(GuestAuthDefaults.Scheme, null);
        return services;
    }
}
