namespace GuestStayPortal.Web.Shared.Database.Entities;

/// <summary>
/// One published version of a service's terms. Rows are append-only: a trigger rejects UPDATE and
/// DELETE, so what a guest accepted can always be recovered exactly.
/// </summary>
public class ServiceTermsVersion
{
    public Guid Id { get; set; }

    public Guid ServiceId { get; set; }

    /// <summary>1, 2, 3... per service; shown as "v1", "v2"...</summary>
    public int VersionNumber { get; set; }

    /// <summary>The exact (normalized) text that was hashed.</summary>
    public required string Text { get; set; }

    /// <summary>Lowercase hex SHA-256 of the UTF-8 bytes of <see cref="Text"/>.</summary>
    public required string Sha256 { get; set; }

    public DateTimeOffset PublishedAt { get; set; }

    /// <summary>Id of the administrator who published it.</summary>
    public required string PublishedBy { get; set; }
}
