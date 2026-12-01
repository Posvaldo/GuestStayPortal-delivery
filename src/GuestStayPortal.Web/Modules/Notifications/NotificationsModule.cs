using GuestStayPortal.Web.Modules.Notifications.Infrastructure;

namespace GuestStayPortal.Web.Modules.Notifications;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        services.AddResendHttpClient();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationPreferences, NotificationPreferences>();
        services.AddScoped<IAccountMailer, AccountMailer>();
        return services;
    }
}
