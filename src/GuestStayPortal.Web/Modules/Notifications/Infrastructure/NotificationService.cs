using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Auth;
using GuestStayPortal.Web.Modules.Notifications.Domain;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Notifications.Infrastructure;

internal sealed class NotificationService(
    PortalDbContext db,
    IAdminDirectory admins,
    IEmailSender sender,
    IAuditLog audit,
    ILogger<NotificationService> logger) : INotificationService
{
    public async Task NotifyAsync(NotificationContent content, CancellationToken ct)
    {
        // Callers notify after their own commit. Whatever is still tracked on the shared context then belongs to a flow
        // that failed and rolled back; it must not be saved together with this service's audit entries.
        db.ChangeTracker.Clear();
        try
        {
            var (subject, body) = EmailComposer.Compose(content);
            var disabled = await db.NotificationPreferences.AsNoTracking()
                .Where(p => p.EventType == content.EventType && !p.Enabled)
                .Select(p => p.AdminUserId)
                .ToListAsync(ct);

            foreach (var admin in await admins.ListAsync(ct))
            {
                if (disabled.Contains(admin.Id))
                {
                    continue;
                }

                await SendOneAsync(admin, content.EventType, subject, body, ct);
            }

            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Never break a payment or a page because of an email.
            logger.LogWarning(ex, "Notification {EventType} could not be handled", content.EventType);
        }
    }

    private async Task SendOneAsync(AdminContact admin, string eventType, string subject, string body, CancellationToken ct)
    {
        var to = string.IsNullOrWhiteSpace(admin.NotificationEmail) ? admin.Email : admin.NotificationEmail;
        var cc = admin.NotificationCc?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            await sender.SendAsync(to, subject, body, ct, cc);
            Record("notification.sent", eventType, admin.Id);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The error type is enough to diagnose; its text may carry provider detail, so it is not stored.
            logger.LogWarning("Notification {EventType} to administrator {AdminUserId} failed: {Error}", eventType, admin.Id, ex.GetType().Name);
            Record("notification.failed", eventType, admin.Id);
        }
    }

    private void Record(string action, string eventType, Guid adminUserId) =>
        audit.Add(new AuditEntry(ActorType.System, null, action, nameof(NotificationPreference), adminUserId.ToString(), new { eventType, adminUserId }));
}
