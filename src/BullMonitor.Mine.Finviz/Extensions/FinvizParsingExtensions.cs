using System.Globalization;
using System.Text.RegularExpressions;

namespace BullMonitor.Mine.Finviz.Extensions;

/// <summary>
/// Low-level HTML parsing helpers for the Finviz quote snapshot table.
/// The snapshot table uses <c>class="snapshot-td-label"</c> for labels
/// and <c>class="snapshot-td-content"</c> for values, always in label/value pairs.
/// </summary>
internal static partial class FinvizParsingExtensions
{
    // ── Regex patterns ────────────────────────────────────────────────────────

    [GeneratedRegex(@"<div class=""snapshot-td-label"">([^<]+)</div>", RegexOptions.Compiled)]
    private static partial Regex LabelPattern();

    [GeneratedRegex(@"<div class=""snapshot-td-content""><b>(.*?)</b></div>", RegexOptions.Compiled | RegexOptions.Singleline)]
    private static partial Regex ValuePattern();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex TagStripper();

    // ── Public entry point ────────────────────────────────────────────────────

    /// <summary>
    /// Parses the Finviz HTML page and returns an ordered list of (label, rawValue) pairs.
    /// Finviz repeats the same table structure twice on the page (the second is a search
    /// comparison panel with empty values). Only the first <paramref name="maxFields"/>
    /// pairs are returned to avoid duplicates.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> ParseSnapshotFields(
        string html,
        int maxFields = 84)
    {
        var labelMatches = LabelPattern().Matches(html);
        var valueMatches = ValuePattern().Matches(html);

        var count  = Math.Min(Math.Min(labelMatches.Count, valueMatches.Count), maxFields);
        var result = new List<(string, string)>(count);

        for (var i = 0; i < count; i++)
        {
            var label = labelMatches[i].Groups[1].Value.Trim();
            var rawValue = TagStripper().Replace(valueMatches[i].Groups[1].Value, string.Empty).Trim();
            result.Add((label, rawValue));
        }

        return result;
    }

    // ── Typed parsers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Parses a raw Finviz value string into a nullable decimal.
    /// Handles suffixes B/M/K and returns null for "-" or unparseable strings.
    /// </summary>
    public static decimal? ParseDecimal(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return null;
        // Strip any trailing % sign before attempting numeric parse.
        var s = raw.TrimEnd('%').Trim();
        return TryParseWithSuffix(s, out var v) ? v : null;
    }

    /// <summary>
    /// Parses a raw percentage string (e.g. "4.21%", "-7.80%") into a decimal fraction
    /// (0.0421, -0.0780). Returns null for "-" or unparseable strings.
    /// </summary>
    public static double? ParsePercent(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return null;
        var s = raw.TrimEnd('%').Trim();
        return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)
            ? v / 100.0
            : null;
    }

    /// <summary>
    /// Parses an integer with optional B/M/K suffix.
    /// E.g. "283.34M" → 283_340_000, "4.10B" → 4_100_000_000.
    /// </summary>
    public static long? ParseLong(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return null;
        return TryParseWithSuffix(raw, out var v) ? (long)v : null;
    }

    /// <summary>
    /// Parses a plain decimal, stripping any non-numeric suffix/prefix except '-' and '.'.
    /// </summary>
    public static double? ParseDouble(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return null;
        var s = raw.TrimEnd('%').Trim();
        if (TryParseWithSuffix(s, out var v)) return (double)v;
        return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    /// <summary>
    /// Parses a Finviz date string, e.g. "Mar 11, 2026", into a <see cref="DateOnly"/>.
    /// Returns null for "-" or unparseable strings.
    /// </summary>
    public static DateOnly? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return null;
        return DateOnly.TryParseExact(raw, "MMM dd, yyyy", CultureInfo.InvariantCulture,
                   DateTimeStyles.None, out var d)
               || DateOnly.TryParseExact(raw, "MMM d, yyyy", CultureInfo.InvariantCulture,
                   DateTimeStyles.None, out d)
               || DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
            ? d
            : null;
    }

    /// <summary>
    /// Parses a "1.21%" string as a decimal fraction (0.0121).
    /// The fractional part comes from dividing by 100.
    /// </summary>
    public static double? ParsePercentFraction(string? raw) => ParsePercent(raw);

    /// <summary>
    /// Parses a Finviz earnings date string such as "May 20 AMC" or "Jun 3 BMO" into a
    /// <see cref="DateOnly"/> and an optional timing indicator (AMC / BMO).
    /// The year is inferred from the current UTC date: if the resolved date is more than
    /// 30 days in the past, the next calendar year is assumed.
    /// Returns (null, null) for "-" or unparseable strings.
    /// </summary>
    public static (DateOnly? Date, string? Timing) ParseEarningsDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return (null, null);

        var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return (null, null);

        var timing  = parts.Length >= 3 ? parts[2].ToUpperInvariant() : null;
        var today   = DateOnly.FromDateTime(DateTime.UtcNow);
        var dateStr = $"{parts[0]} {parts[1]} {today.Year}";

        if (!DateOnly.TryParseExact(dateStr, "MMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
         && !DateOnly.TryParseExact(dateStr, "MMM dd yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            return (null, timing);

        // If the date is more than 30 days in the past, it must refer to next year.
        if (d < today.AddDays(-30))
            d = new DateOnly(d.Year + 1, d.Month, d.Day);

        return (d, timing);
    }

    /// <summary>
    /// Parses a "52W High" value like "216.82 -7.80%" into the price and the
    /// distance-from-high fraction as a tuple.
    /// </summary>
    public static (decimal? Price, double? DistanceFraction) ParsePriceWithDistance(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return (null, null);
        var parts = raw.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var price    = parts.Length > 0 ? ParseDecimal(parts[0]) : null;
        var distance = parts.Length > 1 ? ParsePercent(parts[1]) : null;
        return (price, distance);
    }

    /// <summary>
    /// Parses a combined "3Y/5Y" growth field like "25.99% 14.87%"
    /// into two separate fraction values.
    /// </summary>
    public static (double? Three, double? Five) ParseDualPercent(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw == "-") return (null, null);
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (
            parts.Length > 0 ? ParsePercent(parts[0]) : null,
            parts.Length > 1 ? ParsePercent(parts[1]) : null
        );
    }

    /// <summary>
    /// Parses a combined "ATR%Week% ATR%Month%" volatility field like "4.32% 2.77%"
    /// into (week, month) fractions.
    /// </summary>
    public static (double? Week, double? Month) ParseVolatility(string? raw) =>
        ParseDualPercent(raw);

    // ── Private helpers ───────────────────────────────────────────────────────

    private static bool TryParseWithSuffix(string s, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;

        decimal multiplier = 1;
        var last = char.ToUpperInvariant(s[^1]);
        if (last == 'B') { multiplier = 1_000_000_000m; s = s[..^1]; }
        else if (last == 'M') { multiplier = 1_000_000m; s = s[..^1]; }
        else if (last == 'K') { multiplier = 1_000m; s = s[..^1]; }

        if (!decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
            return false;

        value = v * multiplier;
        return true;
    }
}
