using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GuestStayPortal.Web.Shared.Database;

/// <summary>Enums are stored as the UPPER_SNAKE_CASE text of the spec (<c>PendingPayment</c> is <c>PENDING_PAYMENT</c>).</summary>
public static partial class EnumText
{
    public static string ToText<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        WordStart().Replace(value.ToString(), "_").ToUpperInvariant();

    public static TEnum FromText<TEnum>(string text)
        where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().First(value => ToText(value) == text);

    /// <summary>SQL list for a CHECK constraint: <c>N'A', N'B'</c>.</summary>
    public static string SqlList<TEnum>()
        where TEnum : struct, Enum =>
        string.Join(", ", Enum.GetValues<TEnum>().Select(value => $"N'{ToText(value)}'"));

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordStart();
}

public sealed class EnumTextConverter<TEnum>()
    : ValueConverter<TEnum, string>(value => EnumText.ToText(value), text => EnumText.FromText<TEnum>(text))
    where TEnum : struct, Enum;
