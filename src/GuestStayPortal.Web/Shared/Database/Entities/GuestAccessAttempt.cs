namespace GuestStayPortal.Web.Shared.Database.Entities;

public class GuestAccessAttempt
{
    public Guid Id { get; set; }

    public Guid PropertyId { get; set; }

    /// <summary>HMAC of the identifier; never the identifier itself.</summary>
    public required string IdentifierHash { get; set; }

    public DateTimeOffset AttemptedAt { get; set; }

    public bool Succeeded { get; set; }
}
