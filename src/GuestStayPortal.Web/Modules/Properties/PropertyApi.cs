namespace GuestStayPortal.Web.Modules.Properties;

public sealed record PropertyDto(Guid Id, string PublicCode, string Name, string Address, string Timezone, string? WhatsappPhone);

public sealed record PropertyInput(string Name, string Address, string Timezone, string? WhatsappPhone);

/// <summary>The single property of the portal (one host, one property).</summary>
public interface IPropertyService
{
    /// <summary>Null until the host fills in the property data for the first time.</summary>
    Task<PropertyDto?> GetAsync(CancellationToken ct);

    /// <summary>
    /// Creates the property or updates it. Throws <c>AppError(Validation)</c> with field errors, or
    /// <c>AppError(BusinessRule)</c> when the time zone would change under existing reservations.
    /// </summary>
    Task<PropertyDto> SaveAsync(PropertyInput input, Guid adminUserId, CancellationToken ct);
}

/// <summary>
/// Implemented by the modules that hang data from the property, so this module can ask whether
/// the property is in use without reading their tables.
/// </summary>
public interface IPropertyUsage
{
    Task<bool> HasReservationsAsync(Guid propertyId, CancellationToken ct);
}
