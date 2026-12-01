using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Notifications.Infrastructure;

internal sealed class NotificationPreferences(PortalDbContext db) : INotificationPreferences
{
    public async Task<IReadOnlyDictionary<string, bool>> GetAsync(Guid adminUserId, CancellationToken ct)
    {
        var stored = await db.NotificationPreferences.AsNoTracking()
            .Where(p => p.AdminUserId == adminUserId)
            .ToDictionaryAsync(p => p.EventType, p => p.Enabled, ct);
        return NotificationEvents.All.ToDictionary(e => e, e => !stored.TryGetValue(e, out var enabled) || enabled);
    }

    public async Task SetAsync(Guid adminUserId, string eventType, bool enabled, CancellationToken ct)
    {
        if (!NotificationEvents.All.Contains(eventType))
        {
            throw new AppError(ErrorCode.Validation, "Tipo de notificación desconocido.");
        }

        var row = await db.NotificationPreferences.SingleOrDefaultAsync(p => p.AdminUserId == adminUserId && p.EventType == eventType, ct);
        if (row is null)
        {
            db.NotificationPreferences.Add(new NotificationPreference { Id = Guid.NewGuid(), AdminUserId = adminUserId, EventType = eventType, Enabled = enabled });
        }
        else
        {
            row.Enabled = enabled;
        }

        await db.SaveChangesAsync(ct);
    }
}
