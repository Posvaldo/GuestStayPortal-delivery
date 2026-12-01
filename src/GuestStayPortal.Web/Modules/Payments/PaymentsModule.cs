using GuestStayPortal.Web.Modules.Payments.Infrastructure;

namespace GuestStayPortal.Web.Modules.Payments;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services)
    {
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IRevenueService, RevenueService>();
        services.AddSingleton<PayPalTokenCache>();
        services.AddPayPalHttpClient();
        return services;
    }
}
