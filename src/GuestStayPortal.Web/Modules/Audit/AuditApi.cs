using GuestStayPortal.Web.Shared.Database.Entities;

namespace GuestStayPortal.Web.Modules.Audit;

/// <summary>One audited action. <paramref name="Metadata"/> is redacted before it is stored.</summary>
public sealed record AuditEntry(
    ActorType ActorType,
    string? ActorId,
    string Action,
    string EntityType,
    string? EntityId,
    object? Metadata = null);

/// <summary>Aggregated over the matching entries of one actor id.</summary>
public sealed record AuditSummary(DateTimeOffset FirstAt, DateTimeOffset LastAt, int Count);

public interface IAuditLog
{
    /// <summary>
    /// Adds the entry to the unit of work of the current request. It is stored when the caller
    /// saves its own changes, so the action and its audit record are committed together.
    /// </summary>
    void Add(AuditEntry entry);

    /// <summary>
    /// One aggregated row per actor id that has at least one matching entry; ids with no entries
    /// are absent from the result. A single grouped query over all the given ids.
    /// </summary>
    Task<IReadOnlyDictionary<string, AuditSummary>> SummarizeAsync(
        ActorType actorType, string action, IReadOnlyCollection<string> actorIds, CancellationToken ct);
}
