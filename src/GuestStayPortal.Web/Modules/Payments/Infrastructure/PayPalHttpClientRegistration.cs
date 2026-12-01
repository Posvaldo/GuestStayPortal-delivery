using GuestStayPortal.Web.Shared.Config;

using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Modules.Payments.Infrastructure;

internal static class PayPalHttpClientRegistration
{
    // Lives in Infrastructure so no type outside it touches HttpClient (architecture rule 4).
    public static IServiceCollection AddPayPalHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient<IPaymentGateway, PayPalClient>((sp, http) =>
        {
            http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<PayPalOptions>>().Value.ApiBaseUrl);
            http.Timeout = TimeSpan.FromSeconds(15); // short on purpose; no retry handler, so writes are never repeated
        });
        return services;
    }
}
