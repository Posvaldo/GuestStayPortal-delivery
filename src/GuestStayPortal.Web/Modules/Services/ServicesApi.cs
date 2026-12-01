using GuestStayPortal.Web.Shared.Database.Entities;

namespace GuestStayPortal.Web.Modules.Services;

public sealed record ElectricityConfig(IReadOnlyList<decimal> SuggestedAmounts, bool CustomAmountEnabled);

public sealed record LateCheckoutConfig(decimal? Price, TimeOnly? ExtendedUntilLocal, int DeadlineHoursBefore);

/// <summary>One published version of a service's terms, exactly as it was published.</summary>
public sealed record TermsVersionDto(string Version, int Number, string Text, string Sha256, DateTimeOffset PublishedAt);

public sealed record ServiceDto(
    Guid? Id,
    ServiceType Type,
    string Name,
    string? Description,
    bool IsActive,
    ElectricityConfig? Electricity,
    LateCheckoutConfig? LateCheckout,
    string? TermsText,
    TermsVersionDto? PublishedTerms,
    IReadOnlyList<DateOnly> BlockedDates);

public sealed record ElectricityInput(string? Description, IReadOnlyList<decimal> SuggestedAmounts, bool CustomAmountEnabled, string? TermsText);

public sealed record LateCheckoutInput(string? Description, decimal? Price, TimeOnly? ExtendedUntilLocal, int DeadlineHoursBefore, string? TermsText);

/// <summary>The two fixed services of the property (electricity contribution and late check-out).</summary>
public interface IServiceCatalog
{
    /// <summary>Always two: <see cref="ServiceType.ElectricityContribution"/> then <see cref="ServiceType.LateCheckout"/>.</summary>
    Task<IReadOnlyList<ServiceDto>> ListAsync(CancellationToken ct);

    Task<ServiceDto> GetAsync(ServiceType type, CancellationToken ct);

    /// <summary>
    /// Saves a draft; never changes <c>IsActive</c>. On an active service the result must stay complete
    /// (<c>AppError(BusinessRule)</c> otherwise) and changed terms are published at once.
    /// </summary>
    Task<ServiceDto> SaveElectricityAsync(ElectricityInput input, Guid adminUserId, CancellationToken ct);

    Task<ServiceDto> SaveLateCheckoutAsync(LateCheckoutInput input, Guid adminUserId, CancellationToken ct);

    /// <summary>
    /// Activating needs a complete configuration (<c>AppError(BusinessRule)</c> names what is missing) and
    /// publishes the terms version. Deactivating never fails. Both are idempotent.
    /// </summary>
    Task<ServiceDto> SetActiveAsync(ServiceType type, bool isActive, Guid adminUserId, CancellationToken ct);

    /// <summary>
    /// Late check-out only, once its configuration has been saved. The date cannot be before today in the
    /// property's time zone; blocking an already blocked date is <c>AppError(Conflict)</c>.
    /// </summary>
    Task<ServiceDto> AddBlockedDateAsync(ServiceType type, DateOnly date, string? reason, Guid adminUserId, CancellationToken ct);

    /// <summary>Idempotent: unblocking a date that is not blocked changes nothing and is not audited.</summary>
    Task<ServiceDto> RemoveBlockedDateAsync(ServiceType type, DateOnly date, Guid adminUserId, CancellationToken ct);

    /// <summary>Any published version, current or not; <c>AppError(NotFound)</c> when it does not exist.</summary>
    Task<TermsVersionDto> GetTermsVersionAsync(ServiceType type, string version, CancellationToken ct);
}
