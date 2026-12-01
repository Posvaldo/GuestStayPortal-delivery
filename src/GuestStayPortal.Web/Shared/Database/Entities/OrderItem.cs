namespace GuestStayPortal.Web.Shared.Database.Entities;

public class OrderItem
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public Guid ServiceId { get; set; }

    public required string ServiceNameSnapshot { get; set; }

    public string? DescriptionSnapshot { get; set; }

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    public decimal Total { get; set; }

    public required string TermsTextSnapshot { get; set; }

    public required string TermsVersionSnapshot { get; set; }

    public DateTimeOffset TermsAcceptedAt { get; set; }

    public string? MetadataSnapshot { get; set; }
}
