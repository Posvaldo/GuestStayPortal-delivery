using GuestStayPortal.Web.Modules.Properties.Infrastructure;

namespace GuestStayPortal.Web.Modules.Properties;

public static class PropertiesModule
{
    public static IServiceCollection AddPropertiesModule(this IServiceCollection services) =>
        services.AddScoped<IPropertyService, PropertyService>();
}
