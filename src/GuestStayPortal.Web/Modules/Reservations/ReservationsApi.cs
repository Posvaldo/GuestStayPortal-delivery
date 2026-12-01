using GuestStayPortal.Web.Shared.Database.Entities;

namespace GuestStayPortal.Web.Modules.Reservations;

/// <summary>Arrival and departure are local times of the property.</summary>
public sealed record ReservationInput(
    string GuestFirstName,
    string GuestLastName,
    string ConfirmationCode,
    DateTime CheckInLocal,
    DateTime CheckOutLocal,
    string? Notes);

/// <summary>What the host sees: derived from the stored status and the dates (v1.4 §9.2).</summary>
public enum ReservationPhase
{
    Upcoming,
    Active,
    Expired,
    Cancelled,
    Completed,
}

public sealed record ReservationDto(
    Guid Id,
    string GuestFirstName,
    string GuestLastName,
    string ConfirmationCode,
    DateTime CheckInLocal,
    DateTime CheckOutLocal,
    ReservationStatus Status,
    ReservationPhase Phase,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary><paramref name="CheckInFrom"/> and <paramref name="CheckInTo"/> are local dates of the property, both inclusive.</summary>
public sealed record ReservationFilter(
    ReservationStatus? Status = null,
    DateOnly? CheckInFrom = null,
    DateOnly? CheckInTo = null,
    string? Search = null,
    int Page = 1);

public sealed record ReservationPage(IReadOnlyList<ReservationDto> Items, int Total, int Page, int PageSize)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

/// <summary><paramref name="ChangedAtLocal"/> is in the time zone of the property.</summary>
public sealed record ReservationChangeDto(
    DateTimeOffset ChangedAt,
    DateTime ChangedAtLocal,
    string ChangedBy,
    string Field,
    string? OldValue,
    string? NewValue);

public sealed record DashboardSummary(
    int ActiveNow,
    IReadOnlyList<ReservationDto> Arrivals,
    IReadOnlyList<ReservationDto> Departures);

public interface IReservationService
{
    Task<ReservationDto> CreateAsync(ReservationInput input, Guid adminUserId, CancellationToken ct);

    Task<ReservationDto> UpdateAsync(Guid id, ReservationInput input, Guid adminUserId, CancellationToken ct);

    Task<ReservationDto> CancelAsync(Guid id, Guid adminUserId, CancellationToken ct);

    Task<ReservationDto?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Null when no reservation of that property has that normalized code.</summary>
    Task<ReservationDto?> FindByConfirmationCodeAsync(Guid propertyId, string confirmationCodeNormalized, CancellationToken ct);

    Task<ReservationPage> ListAsync(ReservationFilter filter, CancellationToken ct);

    /// <summary>Newest change first.</summary>
    Task<IReadOnlyList<ReservationChangeDto>> HistoryAsync(Guid id, CancellationToken ct);

    Task<DashboardSummary> DashboardAsync(CancellationToken ct);
}
