using System.Globalization;

using GuestStayPortal.Web.Modules.Audit;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Reservations.Domain;
using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Database.Entities;
using GuestStayPortal.Web.Shared.Errors;
using GuestStayPortal.Web.Shared.Text;
using GuestStayPortal.Web.Shared.Time;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Reservations.Infrastructure;

internal sealed class ReservationService(
    PortalDbContext db,
    IPropertyService properties,
    IAuditLog audit,
    TimeProvider clock) : IReservationService
{
    public const int PageSize = 25;

    private const string CheckData = "Revisa los datos.";
    private const string DuplicateCode = "Ya existe una reserva con ese código.";
    private const string InstantFormat = "yyyy-MM-ddTHH:mm:ssZ";

    private static readonly TimeSpan DashboardWindow = TimeSpan.FromDays(7);

    public async Task<ReservationDto> CreateAsync(ReservationInput input, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var values = Prepare(input, property.Timezone);
        await EnsureCodeIsFreeAsync(property.Id, values.CodeNormalized, exceptId: null, ct);

        var now = clock.GetUtcNow();
        var reservation = new Reservation
        {
            PropertyId = property.Id,
            GuestFirstName = values.FirstName,
            GuestLastName = values.LastName,
            ConfirmationCode = values.Code,
            ConfirmationCodeNormalized = values.CodeNormalized,
            FirstNameNormalized = values.FirstNameNormalized,
            LastNameNormalized = values.LastNameNormalized,
            CheckIn = values.CheckIn,
            CheckOut = values.CheckOut,
            Status = ReservationStatus.Confirmed,
            Source = ReservationSource.ManualExternal,
            Notes = values.Notes,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Reservations.Add(reservation);
        audit.Add(new AuditEntry(
            ActorType.Admin, adminUserId.ToString(), "reservation.created", "Reservation", reservation.Id.ToString()));
        await SaveAsync(ct);

        return ToDto(reservation, property.Timezone, now);
    }

    public async Task<ReservationDto> UpdateAsync(Guid id, ReservationInput input, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var reservation = await RequireReservationAsync(id, property.Id, ct);
        if (reservation.Status != ReservationStatus.Confirmed)
        {
            throw new AppError(ErrorCode.BusinessRule, "Solo se puede editar una reserva confirmada.");
        }

        var values = Prepare(input, property.Timezone);
        await EnsureCodeIsFreeAsync(property.Id, values.CodeNormalized, exceptId: id, ct);

        var now = clock.GetUtcNow();
        var changes = new List<ReservationChange>();
        void Track(string field, string? oldValue, string? newValue)
        {
            if (oldValue != newValue)
            {
                changes.Add(new ReservationChange
                {
                    ReservationId = id,
                    ChangedBy = adminUserId.ToString(),
                    ChangedAt = now,
                    Field = field,
                    OldValue = oldValue,
                    NewValue = newValue,
                });
            }
        }

        Track(nameof(Reservation.GuestFirstName), reservation.GuestFirstName, values.FirstName);
        Track(nameof(Reservation.GuestLastName), reservation.GuestLastName, values.LastName);
        Track(nameof(Reservation.ConfirmationCode), reservation.ConfirmationCode, values.Code);
        Track(nameof(Reservation.CheckIn), Format(reservation.CheckIn), Format(values.CheckIn));
        Track(nameof(Reservation.CheckOut), Format(reservation.CheckOut), Format(values.CheckOut));
        Track(nameof(Reservation.Notes), reservation.Notes, values.Notes);

        if (changes.Count == 0)
        {
            return ToDto(reservation, property.Timezone, now);
        }

        reservation.GuestFirstName = values.FirstName;
        reservation.GuestLastName = values.LastName;
        reservation.ConfirmationCode = values.Code;
        reservation.ConfirmationCodeNormalized = values.CodeNormalized;
        reservation.FirstNameNormalized = values.FirstNameNormalized;
        reservation.LastNameNormalized = values.LastNameNormalized;
        reservation.CheckIn = values.CheckIn;
        reservation.CheckOut = values.CheckOut;
        reservation.Notes = values.Notes;
        reservation.UpdatedAt = now;

        db.ReservationChanges.AddRange(changes);
        audit.Add(new AuditEntry(
            ActorType.Admin,
            adminUserId.ToString(),
            "reservation.updated",
            "Reservation",
            id.ToString(),
            new { fields = changes.Select(c => c.Field).ToArray() }));
        await SaveAsync(ct);

        return ToDto(reservation, property.Timezone, now);
    }

    public async Task<ReservationDto> CancelAsync(Guid id, Guid adminUserId, CancellationToken ct)
    {
        var property = await RequirePropertyAsync(ct);
        var reservation = await RequireReservationAsync(id, property.Id, ct);
        var now = clock.GetUtcNow();
        var previous = reservation.Status;

        ReservationTransitions.Cancel(reservation, now);

        db.ReservationChanges.Add(new ReservationChange
        {
            ReservationId = id,
            ChangedBy = adminUserId.ToString(),
            ChangedAt = now,
            Field = nameof(Reservation.Status),
            OldValue = EnumText.ToText(previous),
            NewValue = EnumText.ToText(reservation.Status),
        });
        audit.Add(new AuditEntry(ActorType.Admin, adminUserId.ToString(), "reservation.cancelled", "Reservation", id.ToString()));
        await db.SaveChangesAsync(ct);

        return ToDto(reservation, property.Timezone, now);
    }

    public async Task<ReservationDto?> GetAsync(Guid id, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return null;
        }

        var reservation = await db.Reservations.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id && r.PropertyId == property.Id, ct);
        return reservation is null ? null : ToDto(reservation, property.Timezone, clock.GetUtcNow());
    }

    public async Task<ReservationDto?> FindByConfirmationCodeAsync(Guid propertyId, string confirmationCodeNormalized, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return null;
        }

        var reservation = await db.Reservations.AsNoTracking()
            .SingleOrDefaultAsync(r => r.PropertyId == propertyId && r.ConfirmationCodeNormalized == confirmationCodeNormalized, ct);
        return reservation is null ? null : ToDto(reservation, property.Timezone, clock.GetUtcNow());
    }

    public async Task<ReservationPage> ListAsync(ReservationFilter filter, CancellationToken ct)
    {
        var page = Math.Max(1, filter.Page);
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return new ReservationPage([], 0, page, PageSize);
        }

        var query = db.Reservations.AsNoTracking().Where(r => r.PropertyId == property.Id);
        if (filter.Status is { } status)
        {
            query = query.Where(r => r.Status == status);
        }

        if (filter.CheckInFrom is { } from)
        {
            var fromUtc = PropertyTime.StartOfLocalDayUtc(from, property.Timezone);
            query = query.Where(r => r.CheckIn >= fromUtc);
        }

        if (filter.CheckInTo is { } to)
        {
            var untilUtc = PropertyTime.StartOfLocalDayUtc(to.AddDays(1), property.Timezone);
            query = query.Where(r => r.CheckIn < untilUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Same normalization as the stored columns, which compare exactly (binary collation).
            var code = Normalizer.Code(filter.Search);
            var name = Normalizer.Name(filter.Search);
            if (code.Length > 0 || name.Length > 0)
            {
                query = query.Where(r =>
                    (code != "" && r.ConfirmationCodeNormalized.Contains(code))
                    || (name != "" && (r.FirstNameNormalized + " " + r.LastNameNormalized).Contains(name)));
            }
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(r => r.CheckIn)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync(ct);

        var now = clock.GetUtcNow();
        return new ReservationPage([.. rows.Select(r => ToDto(r, property.Timezone, now))], total, page, PageSize);
    }

    public async Task<IReadOnlyList<ReservationChangeDto>> HistoryAsync(Guid id, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return [];
        }

        var changes = await db.ReservationChanges.AsNoTracking()
            .Where(c => c.ReservationId == id)
            .OrderByDescending(c => c.ChangedAt)
            .ThenBy(c => c.Field)
            .ToListAsync(ct);
        return [.. changes.Select(c => new ReservationChangeDto(
            c.ChangedAt, PropertyTime.ToLocal(c.ChangedAt, property.Timezone), c.ChangedBy, c.Field, c.OldValue, c.NewValue))];
    }

    public async Task<DashboardSummary> DashboardAsync(CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null)
        {
            return new DashboardSummary(0, [], []);
        }

        var now = clock.GetUtcNow();
        var until = now.Add(DashboardWindow);
        var confirmed = db.Reservations.AsNoTracking()
            .Where(r => r.PropertyId == property.Id && r.Status == ReservationStatus.Confirmed);

        var activeNow = await confirmed.CountAsync(r => r.CheckIn <= now && r.CheckOut > now, ct);
        var arrivals = await confirmed.Where(r => r.CheckIn >= now && r.CheckIn < until).OrderBy(r => r.CheckIn).ToListAsync(ct);
        var departures = await confirmed.Where(r => r.CheckOut >= now && r.CheckOut < until).OrderBy(r => r.CheckOut).ToListAsync(ct);

        return new DashboardSummary(
            activeNow,
            [.. arrivals.Select(r => ToDto(r, property.Timezone, now))],
            [.. departures.Select(r => ToDto(r, property.Timezone, now))]);
    }

    private static ReservationDto ToDto(Reservation r, string timezone, DateTimeOffset now) => new(
        r.Id,
        r.GuestFirstName,
        r.GuestLastName,
        r.ConfirmationCode,
        PropertyTime.ToLocal(r.CheckIn, timezone),
        PropertyTime.ToLocal(r.CheckOut, timezone),
        r.Status,
        ReservationPhases.Of(r.Status, r.CheckIn, r.CheckOut, now),
        r.Notes,
        r.CreatedAt,
        r.UpdatedAt);

    private static string Format(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString(InstantFormat, CultureInfo.InvariantCulture);

    /// <summary>Validates the input and computes everything that is stored.</summary>
    private static Prepared Prepare(ReservationInput input, string timezone)
    {
        var errors = new Dictionary<string, string>(ReservationRules.Validate(input));
        var checkIn = ToUtc(input.CheckInLocal, nameof(ReservationInput.CheckInLocal));
        var checkOut = ToUtc(input.CheckOutLocal, nameof(ReservationInput.CheckOutLocal));
        if (errors.Count > 0)
        {
            throw new AppError(ErrorCode.Validation, CheckData, errors);
        }

        var firstName = input.GuestFirstName.Trim();
        var lastName = input.GuestLastName.Trim();
        var code = input.ConfirmationCode.Trim();
        return new Prepared(
            firstName,
            lastName,
            code,
            Normalizer.Name(firstName),
            Normalizer.Name(lastName),
            Normalizer.Code(code),
            checkIn,
            checkOut,
            string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim());

        DateTimeOffset ToUtc(DateTime local, string field)
        {
            if (errors.ContainsKey(field))
            {
                return default;
            }

            try
            {
                return PropertyTime.ToUtc(local, timezone);
            }
            catch (AppError error)
            {
                errors[field] = error.Message;
                return default;
            }
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private static AppError DuplicateCodeError() => new(
        ErrorCode.Conflict,
        CheckData,
        new Dictionary<string, string> { [nameof(ReservationInput.ConfirmationCode)] = DuplicateCode });

    private async Task<PropertyDto> RequirePropertyAsync(CancellationToken ct) =>
        await properties.GetAsync(ct)
        ?? throw new AppError(ErrorCode.BusinessRule, "Configura la propiedad antes de registrar reservas.");

    private async Task<Reservation> RequireReservationAsync(Guid id, Guid propertyId, CancellationToken ct) =>
        await db.Reservations.SingleOrDefaultAsync(r => r.Id == id && r.PropertyId == propertyId, ct)
        ?? throw new AppError(ErrorCode.NotFound, "La reserva no existe.");

    private async Task EnsureCodeIsFreeAsync(Guid propertyId, string codeNormalized, Guid? exceptId, CancellationToken ct)
    {
        var taken = await db.Reservations.AnyAsync(
            r => r.PropertyId == propertyId && r.ConfirmationCodeNormalized == codeNormalized && r.Id != exceptId,
            ct);
        if (taken)
        {
            throw DuplicateCodeError();
        }
    }

    /// <summary>
    /// The check above can lose a race with another request; the unique index is the real guard,
    /// and its violation is reported exactly like the check.
    /// </summary>
    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw DuplicateCodeError();
        }
    }

    private sealed record Prepared(
        string FirstName,
        string LastName,
        string Code,
        string FirstNameNormalized,
        string LastNameNormalized,
        string CodeNormalized,
        DateTimeOffset CheckIn,
        DateTimeOffset CheckOut,
        string? Notes);
}
