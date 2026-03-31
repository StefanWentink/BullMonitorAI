namespace BullMonitor.Common.Utilities;

/// <summary>
/// Compares sector and industry names from external data sources against canonical DB names,
/// accounting for common variations in punctuation, abbreviations, and noise suffixes.
/// </summary>
public static class SectorIndustryMatcher
{
    // Noise words stripped during normalization to absorb common suffix variations.
    private static readonly string[] NoiseSuffixes =
    [
        "SERVICES", "PRODUCTS", "EQUIPMENT", "SUPPLIES", "MANAGEMENT", "DEVELOPMENT",
    ];

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="value"/> and <paramref name="other"/>
    /// are considered the same sector or industry name.
    ///
    /// Comparison order:
    ///   1. Case-insensitive exact match (fastest path).
    ///   2. Normalized token match: upper-case, expand "&amp;" → "AND", collapse "-" / "," → space,
    ///      strip common noise suffixes, then compare concatenated tokens.
    ///   3. Word-overlap match: any token longer than 3 characters shared by both sides.
    /// </summary>
    public static bool IsMatch(string? value, string? other)
    {
        if (value is null || other is null)
            return false;

        if (string.Equals(value, other, StringComparison.OrdinalIgnoreCase))
            return true;

        var valueTokens = Tokenize(value);
        var otherTokens = Tokenize(other);

        if (string.Concat(valueTokens) == string.Concat(otherTokens))
            return true;

        var otherSet = new HashSet<string>(otherTokens, StringComparer.Ordinal);

        return valueTokens.Any(t => t.Length > 3 && otherSet.Contains(t));
    }

    private static string[] Tokenize(string value)
    {
        var upper = value
            .ToUpperInvariant()
            .Replace("&", "AND")
            .Replace("-", " ")
            .Replace(",", " ");

        foreach (var noise in NoiseSuffixes)
            upper = upper.Replace(noise, string.Empty);

        return upper.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
