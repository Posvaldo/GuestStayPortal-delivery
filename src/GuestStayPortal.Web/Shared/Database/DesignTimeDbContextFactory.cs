using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GuestStayPortal.Web.Shared.Database;

/// <summary>
/// Used only by the <c>dotnet ef</c> tooling (add migration, generate script), so those
/// commands need neither the application configuration nor a reachable database.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PortalDbContext>
{
    public PortalDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Server=design-time-only;Database=GuestStayPortal";
        var options = new DbContextOptionsBuilder<PortalDbContext>().UseSqlServer(connectionString).Options;
        return new PortalDbContext(options);
    }
}
