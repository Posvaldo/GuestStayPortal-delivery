namespace GuestStayPortal.Web.Shared.Database.Entities;

public class AuditLog
{
    public Guid Id { get; set; }

    public ActorType ActorType { get; set; }

    public string? ActorId { get; set; }

    public required string Action { get; set; }

    public required string EntityType { get; set; }

    public string? EntityId { get; set; }

    /// <summary>JSON; never secrets or card data.</summary>
    public string? Metadata { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
