using GuestStayPortal.Web.Modules.Audit.Infrastructure;

namespace GuestStayPortal.Web.Modules.Audit;

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services) =>
        services.AddScoped<IAuditLog, EfAuditLog>();
}
