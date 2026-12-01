namespace GuestStayPortal.Web.Shared.Database.Entities;

public class Property
{
    public Guid Id { get; set; }

    public required string PublicCode { get; set; }

    public required string Name { get; set; }

    public required string Address { get; set; }

    /// <summary>IANA time zone id.</summary>
    public required string Timezone { get; set; }

    public string Currency { get; set; } = "USD";

    public string? WhatsappPhone { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
