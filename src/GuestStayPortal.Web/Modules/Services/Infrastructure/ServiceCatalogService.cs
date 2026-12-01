using System.Globalization;
using System.Text.Json;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Services.Domain;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Time;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Services.Infrastructure;

internal sealed class ServiceCatalogService(
    PortalDbContext db,
    IPropertyService properties,
    IAuditLog audit,
    TimeProvider clock) : IServiceCatalog
{
    private const int SchemaVersion = 1;
    private const string TimeFormat = "HH:mm";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record ElectricityJson(int SchemaVersion, List<decimal>? SuggestedAmounts, bool CustomAmountEnabled);

    private sealed record LateCheckoutJson(int SchemaVersion, decimal? Price, string? ExtendedUntilLocal, int DeadlineHoursBefore = ServiceRules.DefaultDeadlineHours);

    private sealed record FieldChange(string Field, string? From, string? To);

    public async Task<IReadOnlyList<ServiceDto>> ListAsync(CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        return
        [
            await ToDtoAsync(property, ServiceType.ElectricityContribution, ct),
            await ToDtoAsync(property, ServiceType.LateCheckout, ct),
        ];
    }

    public async Task<ServiceDto> GetAsync(ServiceType type, CancellationToken ct) =>
        await ToDtoAsync(await RequirePropertyAsync(ct), type, ct);

    public async Task<ServiceDto> SaveElectricityAsync(ElectricityInput input, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var errors = new Dictionary<string, string>();
        AddError(errors, "Description", ServiceRules.ValidateDescription(input.Description));
        AddError(errors, "SuggestedAmounts", ServiceRules.ValidateAmountList(input.SuggestedAmounts));
        var terms = TermsDigest.Normalize(input.TermsText);
        AddError(errors, "TermsText", TooLongTerms(terms));
        ThrowIfInvalid(errors);

        var amounts = input.SuggestedAmounts.ToList();
        var row = await FindAsync(property.Id, ServiceType.ElectricityContribution, ct);
        var old = ReadElectricity(row);
        var changes = new List<FieldChange>();
        Diff(changes, "SuggestedAmounts", AmountsText(old.SuggestedAmounts), AmountsText(amounts));
        Diff(changes, "CustomAmountEnabled", old.CustomAmountEnabled.ToString(), input.CustomAmountEnabled.ToString());

        var config = JsonSerializer.Serialize(new ElectricityJson(SchemaVersion, amounts, input.CustomAmountEnabled), Json);
        var gaps = ServiceRules.ElectricityGaps(terms, amounts, input.CustomAmountEnabled);
        return await SaveCoreAsync(property, row, ServiceType.ElectricityContribution, input.Description, terms, config, changes, gaps, adminUserId, ct);
    }

    public async Task<ServiceDto> SaveLateCheckoutAsync(LateCheckoutInput input, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var errors = new Dictionary<string, string>();
        AddError(errors, "Description", ServiceRules.ValidateDescription(input.Description));
        if (input.Price is { } price)
        {
            AddError(errors, "Price", ServiceRules.ValidatePrice(price));
        }

        AddError(errors, "DeadlineHoursBefore", ServiceRules.ValidateDeadlineHours(input.DeadlineHoursBefore));
        var terms = TermsDigest.Normalize(input.TermsText);
        AddError(errors, "TermsText", TooLongTerms(terms));
        ThrowIfInvalid(errors);

        var row = await FindAsync(property.Id, ServiceType.LateCheckout, ct);
        var old = ReadLateCheckout(row);
        var changes = new List<FieldChange>();
        Diff(changes, "Price", old.Price is { } p ? DecimalText.Format(p) : null, input.Price is { } n ? DecimalText.Format(n) : null);
        Diff(changes, "ExtendedUntilLocal", TimeText(old.ExtendedUntilLocal), TimeText(input.ExtendedUntilLocal));
        Diff(changes, "DeadlineHoursBefore", old.DeadlineHoursBefore.ToString(CultureInfo.InvariantCulture), input.DeadlineHoursBefore.ToString(CultureInfo.InvariantCulture));

        var config = JsonSerializer.Serialize(
            new LateCheckoutJson(SchemaVersion, input.Price, TimeText(input.ExtendedUntilLocal), input.DeadlineHoursBefore), Json);
        var gaps = ServiceRules.LateCheckoutGaps(terms, input.Price, input.ExtendedUntilLocal, input.DeadlineHoursBefore);
        return await SaveCoreAsync(property, row, ServiceType.LateCheckout, input.Description, terms, config, changes, gaps, adminUserId, ct);
    }

    public async Task<ServiceDto> SetActiveAsync(ServiceType type, bool isActive, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var row = await FindAsync(property.Id, type, ct);
        var now = clock.GetUtcNow();

        if (!isActive)
        {
            if (row is { IsActive: true })
            {
                row.IsActive = false;
                row.UpdatedAt = now;
                audit.Add(Entry(adminUserId, "service.deactivated", row.Id, new { type = EnumText.ToText(type), version = row.TermsVersion }));
                await SaveAsync(ct);
            }

            return await ToDtoAsync(property, type, ct);
        }

        if (row is { IsActive: true })
        {
            return await ToDtoAsync(property, type, ct);
        }

        var gaps = GapsFor(row, type);
        if (row is null || gaps.Count > 0)
        {
            throw new AppError(ErrorCode.BusinessRule, "Completa la configuración antes de activar.", gaps);
        }

        await PublishIfNeededAsync(row, TermsDigest.Normalize(row.TermsText), adminUserId, now, ct);
        row.IsActive = true;
        row.UpdatedAt = now;
        audit.Add(Entry(adminUserId, "service.activated", row.Id, new { type = EnumText.ToText(type), version = row.TermsVersion }));
        await SaveAsync(ct);
        return await ToDtoAsync(property, type, ct);
    }

    public async Task<ServiceDto> AddBlockedDateAsync(ServiceType type, DateOnly date, string? reason, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        if (type != ServiceType.LateCheckout)
        {
            throw new AppError(ErrorCode.BusinessRule, "Solo el late check-out admite bloqueos de fecha.");
        }

        var today = DateOnly.FromDateTime(PropertyTime.ToLocal(clock.GetUtcNow(), property.Timezone));
        var errors = new Dictionary<string, string>();
        AddError(errors, "Date", ServiceRules.ValidateBlockedDate(date, today));
        AddError(errors, "Reason", ServiceRules.ValidateBlockReason(reason));
        ThrowIfInvalid(errors);

        var row = await FindAsync(property.Id, type, ct)
            ?? throw new AppError(ErrorCode.BusinessRule, "Guarda la configuración antes de bloquear fechas.");
        if (await db.ServiceDateBlocks.AnyAsync(b => b.ServiceId == row.Id && b.BlockedDate == date, ct))
        {
            throw DateAlreadyBlocked();
        }

        db.ServiceDateBlocks.Add(new ServiceDateBlock
        {
            ServiceId = row.Id,
            BlockedDate = date,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            CreatedAt = clock.GetUtcNow(),
        });
        audit.Add(Entry(adminUserId, "service.date_blocked", row.Id, new { type = EnumText.ToText(type), date = DateText(date) }));
        await SaveAsync(ct, DateAlreadyBlocked());
        return await ToDtoAsync(property, type, ct);
    }

    public async Task<ServiceDto> RemoveBlockedDateAsync(ServiceType type, DateOnly date, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var row = await FindAsync(property.Id, type, ct);
        var block = row is null ? null : await db.ServiceDateBlocks.SingleOrDefaultAsync(b => b.ServiceId == row.Id && b.BlockedDate == date, ct);
        if (row is not null && block is not null)
        {
            db.ServiceDateBlocks.Remove(block);
            audit.Add(Entry(adminUserId, "service.date_unblocked", row.Id, new { type = EnumText.ToText(type), date = DateText(date) }));
            await SaveAsync(ct);
        }

        return await ToDtoAsync(property, type, ct);
    }

    public async Task<TermsVersionDto> GetTermsVersionAsync(ServiceType type, string version, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var row = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.PropertyId == property.Id && s.Type == type, ct);
        if (row is null || !TermsVersionId.TryParse(version, out var number))
        {
            throw VersionNotFound();
        }

        var stored = await db.ServiceTermsVersions.AsNoTracking()
            .SingleOrDefaultAsync(v => v.ServiceId == row.Id && v.VersionNumber == number, ct);
        return stored is null ? throw VersionNotFound() : ToDto(stored);
    }

    private async Task<ServiceDto> SaveCoreAsync(
        PropertyDto property,
        Service? row,
        ServiceType type,
        string? description,
        string normalizedTerms,
        string config,
        List<FieldChange> changes,
        IReadOnlyDictionary<string, string> gaps,
        Guid adminUserId,
        CancellationToken ct)
    {
        var newDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        var newTerms = normalizedTerms.Length == 0 ? null : normalizedTerms;

        var fields = new List<string>();
        if (newDescription != row?.Description)
        {
            fields.Add("Description");
        }

        if (newTerms != row?.TermsText)
        {
            fields.Add("TermsText");
        }

        fields.AddRange(changes.Select(c => c.Field));
        if (row is not null && fields.Count == 0)
        {
            return await ToDtoAsync(property, type, ct);
        }

        // An active service never ends up incomplete: the save is refused, nothing is touched.
        if (row is { IsActive: true } && gaps.Count > 0)
        {
            throw new AppError(ErrorCode.BusinessRule, "Un servicio activo no puede quedar incompleto. Completa los datos o desactívalo.", gaps);
        }

        var now = clock.GetUtcNow();
        if (row is null)
        {
            row = new Service
            {
                PropertyId = property.Id,
                Type = type,
                Name = NameOf(type),
                CreatedAt = now,
            };
            db.Services.Add(row);
        }

        row.Description = newDescription;
        row.TermsText = newTerms;
        row.Config = config;
        row.UpdatedAt = now;

        if (row.IsActive)
        {
            await PublishIfNeededAsync(row, normalizedTerms, adminUserId, now, ct);
        }

        audit.Add(Entry(
            adminUserId,
            "service.saved",
            row.Id,
            new
            {
                type = EnumText.ToText(type),
                fields,
                changes = changes.Select(c => new { field = c.Field, from = c.From, to = c.To }),
            }));
        await SaveAsync(ct);
        return await ToDtoAsync(property, type, ct);
    }

    /// <summary>
    /// Makes the service point at a version whose text is the given one: the current one when it already
    /// is, an older one with the same hash, or a new one.
    /// </summary>
    private async Task PublishIfNeededAsync(Service row, string normalizedTerms, Guid adminUserId, DateTimeOffset now, CancellationToken ct)
    {
        var sha256 = TermsDigest.Sha256Hex(normalizedTerms);
        if (TermsVersionId.TryParse(row.TermsVersion, out var currentNumber))
        {
            var current = await db.ServiceTermsVersions.AsNoTracking()
                .SingleOrDefaultAsync(v => v.ServiceId == row.Id && v.VersionNumber == currentNumber, ct);
            if (current?.Sha256 == sha256)
            {
                return;
            }
        }

        var existing = await db.ServiceTermsVersions.AsNoTracking()
            .SingleOrDefaultAsync(v => v.ServiceId == row.Id && v.Sha256 == sha256, ct);
        var number = existing?.VersionNumber;
        if (number is null)
        {
            number = (await db.ServiceTermsVersions.Where(v => v.ServiceId == row.Id).MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0) + 1;
            db.ServiceTermsVersions.Add(new ServiceTermsVersion
            {
                ServiceId = row.Id,
                VersionNumber = number.Value,
                Text = normalizedTerms,
                Sha256 = sha256,
                PublishedAt = now,
                PublishedBy = adminUserId.ToString(),
            });
            audit.Add(Entry(
                adminUserId,
                "service.terms_published",
                row.Id,
                new { type = EnumText.ToText(row.Type), version = TermsVersionId.Format(number.Value), sha256 }));
        }

        row.TermsVersion = TermsVersionId.Format(number.Value);
    }

    private IReadOnlyDictionary<string, string> GapsFor(Service? row, ServiceType type)
    {
        var terms = TermsDigest.Normalize(row?.TermsText);
        if (type == ServiceType.ElectricityContribution)
        {
            var config = ReadElectricity(row);
            return ServiceRules.ElectricityGaps(terms, config.SuggestedAmounts, config.CustomAmountEnabled);
        }

        var late = ReadLateCheckout(row);
        return ServiceRules.LateCheckoutGaps(terms, late.Price, late.ExtendedUntilLocal, late.DeadlineHoursBefore);
    }

    private async Task<ServiceDto> ToDtoAsync(PropertyDto property, ServiceType type, CancellationToken ct)
    {
        var row = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.PropertyId == property.Id && s.Type == type, ct);
        TermsVersionDto? published = null;
        IReadOnlyList<DateOnly> blocked = [];
        if (row is not null)
        {
            if (TermsVersionId.TryParse(row.TermsVersion, out var number))
            {
                var stored = await db.ServiceTermsVersions.AsNoTracking()
                    .SingleOrDefaultAsync(v => v.ServiceId == row.Id && v.VersionNumber == number, ct);
                published = stored is null ? null : ToDto(stored);
            }

            blocked = await db.ServiceDateBlocks.AsNoTracking()
                .Where(b => b.ServiceId == row.Id)
                .OrderBy(b => b.BlockedDate)
                .Select(b => b.BlockedDate)
                .ToListAsync(ct);
        }

        return new ServiceDto(
            row?.Id,
            type,
            NameOf(type),
            row?.Description,
            row?.IsActive ?? false,
            type == ServiceType.ElectricityContribution ? ReadElectricity(row) : null,
            type == ServiceType.LateCheckout ? ReadLateCheckout(row) : null,
            row?.TermsText,
            published,
            blocked);
    }

    private static ElectricityConfig ReadElectricity(Service? row)
    {
        var json = row is null ? null : JsonSerializer.Deserialize<ElectricityJson>(row.Config, Json);
        return new ElectricityConfig(json?.SuggestedAmounts ?? [], json?.CustomAmountEnabled ?? false);
    }

    private static LateCheckoutConfig ReadLateCheckout(Service? row)
    {
        var json = row is null ? null : JsonSerializer.Deserialize<LateCheckoutJson>(row.Config, Json);
        TimeOnly? time = json?.ExtendedUntilLocal is { } text
            && TimeOnly.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : null;
        return new LateCheckoutConfig(json?.Price, time, json?.DeadlineHoursBefore ?? ServiceRules.DefaultDeadlineHours);
    }

    private static TermsVersionDto ToDto(ServiceTermsVersion v) =>
        new(TermsVersionId.Format(v.VersionNumber), v.VersionNumber, v.Text, v.Sha256, v.PublishedAt);

    private static string NameOf(ServiceType type) =>
        type == ServiceType.ElectricityContribution ? "Aporte para la luz" : "Late check-out";

    private static string? TimeText(TimeOnly? time) => time?.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static string AmountsText(IEnumerable<decimal> amounts) => string.Join(",", amounts.Select(DecimalText.Format));

    private static void Diff(List<FieldChange> changes, string field, string? from, string? to)
    {
        if (from != to)
        {
            changes.Add(new FieldChange(field, from, to));
        }
    }

    /// <summary>A draft may be short, but never unbounded: the maximum is enforced on every save.</summary>
    private static string? TooLongTerms(string normalizedTerms) =>
        normalizedTerms.Length > ServiceRules.MaxTermsLength ? ServiceRules.ValidateTerms(normalizedTerms) : null;

    private static void AddError(Dictionary<string, string> errors, string field, string? message)
    {
        if (message is not null)
        {
            errors[field] = message;
        }
    }

    private static void ThrowIfInvalid(Dictionary<string, string> errors)
    {
        if (errors.Count > 0)
        {
            throw new AppError(ErrorCode.Validation, "Revisa los datos.", errors);
        }
    }

    private static AuditEntry Entry(Guid adminUserId, string action, Guid serviceId, object metadata) =>
        new(ActorType.Admin, adminUserId.ToString(), action, "Service", serviceId.ToString(), metadata);

    private static AppError VersionNotFound() => new(ErrorCode.NotFound, "Esa versión de las condiciones no existe.");

    private async Task<PropertyDto> RequirePropertyAsync(CancellationToken ct) =>
        await properties.GetAsync(ct)
        ?? throw new AppError(ErrorCode.BusinessRule, "Configura la propiedad antes de configurar servicios.");

    private Task<Service?> FindAsync(Guid propertyId, ServiceType type, CancellationToken ct) =>
        db.Services.SingleOrDefaultAsync(s => s.PropertyId == propertyId && s.Type == type, ct);

    /// <summary>The unique indexes are the real guard against two requests racing; their violation is a conflict.</summary>
    private async Task SaveAsync(CancellationToken ct, AppError? onConflict = null)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw onConflict
                ?? new AppError(ErrorCode.Conflict, "Otra persona modificó este servicio al mismo tiempo. Recarga la página e inténtalo de nuevo.");
        }
    }

    private static string DateText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AppError DateAlreadyBlocked() => new(
        ErrorCode.Conflict,
        "Esa fecha ya está bloqueada.",
        new Dictionary<string, string> { ["Date"] = "Esa fecha ya está bloqueada." });
}
