namespace GuestStayPortal.Web.Shared.Config;

public static class ConfigurationExtensions
{
    /// <summary>
    /// Registers the typed options and validates them when the host starts:
    /// with a missing or invalid key the application does not start.
    /// </summary>
    public static IServiceCollection AddPortalOptions(this IServiceCollection services, IConfiguration configuration)
    {
        Add<ConnectionStringsOptions>(services, configuration, ConnectionStringsOptions.Section);
        Add<AppOptions>(services, configuration, AppOptions.Section);
        Add<SecurityOptions>(services, configuration, SecurityOptions.Section);
        Add<AdminBootstrapOptions>(services, configuration, AdminBootstrapOptions.Section);
        Add<AdminSessionOptions>(services, configuration, AdminSessionOptions.Section);
        Add<GuestAccessOptions>(services, configuration, GuestAccessOptions.Section);
        Add<OrdersOptions>(services, configuration, OrdersOptions.Section);
        Add<PayPalOptions>(services, configuration, PayPalOptions.Section);
        Add<ResendOptions>(services, configuration, ResendOptions.Section);
        return services;
    }

    private static void Add<TOptions>(IServiceCollection services, IConfiguration configuration, string section)
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }
}
