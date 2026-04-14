using System.Globalization;

namespace BullMonitor.Mine.Zacks.Extensions;

/// <summary>
/// Shared parsing helpers for Zacks string-encoded numeric and date values.
/// </summary>
internal static class ZacksParsingHelper
{
    private static readonly string[] DateFormats =
    [
        "MM/dd/yy",
        "MM/dd/yyyy",
        "MM/dd/yyyy HH:mm:ss"
    ];

    /// <summary>
    /// Parses a Zacks string value (e.g. "58.54", "-.89", "N/A") to <see cref="decimal?"/>.
    /// Returns <c>null</c> for null, empty, whitespace, or "N/A" inputs.
    /// </summary>
    internal static decimal? ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return null;

        return decimal.TryParse(value.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    /// <summary>
    /// Parses a Zacks long integer string (e.g. "119523193536").
    /// Returns <c>null</c> for null, empty, or "N/A" inputs.
    /// </summary>
    internal static long? ParseLong(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return null;

        return long.TryParse(value.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    /// <summary>
    /// Parses a Zacks date string (MM/dd/yy, MM/dd/yyyy, or MM/dd/yyyy HH:mm:ss).
    /// Returns <c>null</c> for null, empty, whitespace, or unparseable inputs.
    /// </summary>
    internal static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        return DateTime.TryParseExact(
                value.Trim(), DateFormats,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var result)
            ? DateOnly.FromDateTime(result)
            : null;
    }
}
