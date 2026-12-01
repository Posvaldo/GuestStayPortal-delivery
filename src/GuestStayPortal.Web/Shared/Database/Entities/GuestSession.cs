namespace GuestStayPortal.Web.Shared.Database.Entities;

public class GuestSession
{
    public Guid Id { get; set; }

    public Guid ReservationId { get; set; }

    public required string TokenHash { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
