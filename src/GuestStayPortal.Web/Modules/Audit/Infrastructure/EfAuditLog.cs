using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Logging;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Audit.Infrastructure;

internal sealed class EfAuditLog(PortalDbContext db, TimeProvider clock) : IAuditLog
{
    public void Add(AuditEntry entry)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorType = entry.ActorType,
            ActorId = entry.ActorId,
            Action = entry.Action,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            Metadata = entry.Metadata is null ? null : Redactor.Redact(entry.Metadata)?.ToJsonString(),
            CreatedAt = clock.GetUtcNow(),
        });
    }

    public async Task<IReadOnlyDictionary<string, AuditSummary>> SummarizeAsync(
        ActorType actorType, string action, IReadOnlyCollection<string> actorIds, CancellationToken ct)
    {
        if (actorIds.Count == 0)
        {
            return new Dictionary<string, AuditSummary>();
        }

        var rows = await db.AuditLogs
            .Where(a => a.ActorType == actorType && a.Action == action && a.ActorId != null && actorIds.Contains(a.ActorId))
            .GroupBy(a => a.ActorId!)
            .Select(g => new { ActorId = g.Key, First = g.Min(a => a.CreatedAt), Last = g.Max(a => a.CreatedAt), Count = g.Count() })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.ActorId, r => new AuditSummary(r.First, r.Last, r.Count));
    }
}
