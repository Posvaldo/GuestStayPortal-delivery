using GuestStayPortal.Web.Modules.Auth.Infrastructure;
using GuestStayPortal.Web.Modules.Auth.Web;

using Microsoft.AspNetCore.Authentication;

namespace GuestStayPortal.Web.Modules.Auth;

public static class AuthModule
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services)
    {
        services.AddScoped<IAdminAuth, AdminAuthService>();
        services.AddScoped<IAdminBootstrap, AdminBootstrap>();
        services.AddScoped<IAdminDirectory, AdminDirectory>();
        services.AddHostedService<AdminBootstrapHostedService>();
        services.AddAuthentication(AdminAuthDefaults.Scheme)
            .AddScheme<AuthenticationSchemeOptions, AdminSessionHandler>(AdminAuthDefaults.Scheme, null);
        return services;
    }
}
