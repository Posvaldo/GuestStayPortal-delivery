namespace GuestStayPortal.Web.Shared.Database.Entities;

public class Service
{
    public Guid Id { get; set; }

    public Guid PropertyId { get; set; }

    public ServiceType Type { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    /// <summary>JSON document whose shape depends on <see cref="Type"/>.</summary>
    public string Config { get; set; } = "{}";

    public string? TermsText { get; set; }

    public string? TermsVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
