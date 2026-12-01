namespace GuestStayPortal.Web.Modules.Notifications.Infrastructure;

internal static class ResendHttpClientRegistration
{
    // Lives in Infrastructure so no type outside it touches HttpClient (architecture rule).
    public static IServiceCollection AddResendHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient<IEmailSender, ResendClient>(http =>
        {
            http.BaseAddress = new Uri("https://api.resend.com");
            http.Timeout = TimeSpan.FromSeconds(5);
        });
        return services;
    }
}
