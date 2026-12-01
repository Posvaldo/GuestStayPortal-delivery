using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Shared.Database;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Reservations.Infrastructure;

/// <summary>Tells the property module whether reservations already depend on the property.</summary>
internal sealed class ReservationPropertyUsage(PortalDbContext db) : IPropertyUsage
{
    public Task<bool> HasReservationsAsync(Guid propertyId, CancellationToken ct) =>
        db.Reservations.AnyAsync(r => r.PropertyId == propertyId, ct);
}
