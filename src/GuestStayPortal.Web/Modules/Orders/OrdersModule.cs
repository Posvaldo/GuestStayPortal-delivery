using GuestStayPortal.Web.Modules.Orders.Infrastructure;

namespace GuestStayPortal.Web.Modules.Orders;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services) =>
        services.AddScoped<IOrderService, OrderService>();
}
