using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations.Infrastructure;

namespace GuestStayPortal.Web.Modules.Reservations;

public static class ReservationsModule
{
    public static IServiceCollection AddReservationsModule(this IServiceCollection services)
    {
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IPropertyUsage, ReservationPropertyUsage>();
        return services;
    }
}
