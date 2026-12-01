using GuestStayPortal.Web.Modules.Services.Infrastructure;

namespace GuestStayPortal.Web.Modules.Services;

public static class ServicesModule
{
    public static IServiceCollection AddServicesModule(this IServiceCollection services) =>
        services.AddScoped<IServiceCatalog, ServiceCatalogService>();
}
