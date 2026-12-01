using System.Security.Cryptography;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Properties.Domain;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Properties.Infrastructure;

internal sealed class PropertyService(
    PortalDbContext db,
    IAuditLog audit,
    TimeProvider clock,
    IEnumerable<IPropertyUsage> usages) : IPropertyService
{
    public async Task<PropertyDto?> GetAsync(CancellationToken ct)
    {
        var property = await db.Properties.AsNoTracking().OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(ct);
        return property is null ? null : ToDto(property);
    }

    public async Task<PropertyDto> SaveAsync(PropertyInput input, Guid adminUserId, CancellationToken ct)
    {
        var errors = PropertyRules.Validate(input);
        if (errors.Count > 0)
        {
            throw new AppError(ErrorCode.Validation, "Revisa los datos.", errors);
        }

        var name = input.Name.Trim();
        var address = input.Address.Trim();
        var timezone = input.Timezone.Trim();
        var phone = string.IsNullOrWhiteSpace(input.WhatsappPhone) ? null : input.WhatsappPhone.Trim();
        var now = clock.GetUtcNow();
        var actor = adminUserId.ToString();

        var property = await db.Properties.OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(ct);
        if (property is null)
        {
            property = new Property
            {
                PublicCode = NewPublicCode(),
                Name = name,
                Address = address,
                Timezone = timezone,
                WhatsappPhone = phone,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Properties.Add(property);
            audit.Add(new AuditEntry(ActorType.Admin, actor, "property.created", "Property", property.Id.ToString()));
        }
        else
        {
            // Stored instants are UTC: moving the zone would silently shift every local arrival and departure.
            if (property.Timezone != timezone && await IsInUseAsync(property.Id, ct))
            {
                throw new AppError(
                    ErrorCode.BusinessRule,
                    "No se puede cambiar la zona horaria cuando ya hay reservas registradas.",
                    new Dictionary<string, string>
                    {
                        [nameof(PropertyInput.Timezone)] = "No se puede cambiar la zona horaria cuando ya hay reservas registradas.",
                    });
            }

            property.Name = name;
            property.Address = address;
            property.Timezone = timezone;
            property.WhatsappPhone = phone;
            property.UpdatedAt = now;
            audit.Add(new AuditEntry(ActorType.Admin, actor, "property.updated", "Property", property.Id.ToString()));
        }

        await db.SaveChangesAsync(ct);
        return ToDto(property);
    }

    private static PropertyDto ToDto(Property p) => new(p.Id, p.PublicCode, p.Name, p.Address, p.Timezone, p.WhatsappPhone);

    /// <summary>Random, not sequential, so the public URL of the property cannot be guessed.</summary>
    private static string NewPublicCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task<bool> IsInUseAsync(Guid propertyId, CancellationToken ct)
    {
        foreach (var usage in usages)
        {
            if (await usage.HasReservationsAsync(propertyId, ct))
            {
                return true;
            }
        }

        return false;
    }
}
