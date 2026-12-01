using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GuestStayPortal.Web.Shared.Database;

/// <summary>Every instant is stored in UTC, whatever offset the application passes in.</summary>
public sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(value => value.ToUniversalTime(), value => value);
