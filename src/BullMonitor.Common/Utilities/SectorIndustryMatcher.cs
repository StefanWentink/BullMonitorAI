using System.Collections.Frozen;

namespace BullMonitor.Common.Utilities;

/// <summary>
/// Compares sector and industry names from external data sources against canonical DB names,
/// accounting for common variations in punctuation, abbreviations, noise suffixes,
/// plural forms, and domain-specific synonyms.
/// </summary>
public static class SectorIndustryMatcher
{
    // ── Noise suffixes ────────────────────────────────────────────────────────
    // Stripped during tokenization to absorb common suffix variations.

    private static readonly string[] NoiseSuffixes =
    [
        "SERVICES", "PRODUCTS", "EQUIPMENT", "SUPPLIES", "MANAGEMENT", "DEVELOPMENT",
    ];

    // ── Synonym groups ────────────────────────────────────────────────────────
    // Each row is a synonym cluster: any two tokens drawn from the same row are
    // considered semantically equivalent.  Keep entries in upper-case and as
    // single tokens (no spaces) to match the output of Tokenize().
    //
    // Deliberately narrow per cluster to avoid cross-sector false positives;
    // e.g., OIL/PETROLEUM and METAL/GOLD are separate clusters so that
    // "Oil & Gas" never accidentally matches "Metals & Mining".

    internal static readonly string[][] SynonymGroups =
    [
        // Precious and base metals
        ["GOLD", "SILVER", "COPPER", "STEEL", "IRON", "ALUMINUM", "ALUMINIUM",
         "METAL", "METALS", "METALLIC", "PRECIOUS"],

        // Mining and extraction activity (separate from metals to scope matches)
        ["MINING", "MINER", "MINERS", "QUARRYING", "EXTRACTION"],

        // Banking, lending and credit
        ["BANK", "BANKS", "BANKING", "LENDER", "LENDING", "CREDIT", "DEPOSITORY"],

        // Real estate and property
        ["ESTATE", "REALTY", "PROPERTY", "PROPERTIES", "REIT", "APARTMENT", "RESIDENTIAL"],

        // Pharmaceuticals and drugs
        ["PHARMA", "PHARMACEUTICAL", "PHARMACEUTICALS", "DRUG", "DRUGS", "PRESCRIPTION"],

        // Biotechnology
        ["BIOTECH", "BIOTECHNOLOGY", "BIOPHARMACEUTICAL", "BIOSCIENCE", "BIOSCIENCES"],

        // Automobiles and vehicles
        ["AUTO", "AUTOMOBILE", "AUTOMOBILES", "AUTOMOTIVE", "VEHICLE", "VEHICLES", "MOTOR", "CAR", "CARS"],

        // Insurance and underwriting
        ["INSURER", "INSURERS", "INSURANCE", "UNDERWRITING", "REINSURANCE"],

        // Semiconductors and chips
        ["SEMICONDUCTOR", "SEMICONDUCTORS", "CHIP", "CHIPS", "MICROCHIP", "MICROCHIPS", "INTEGRATED"],

        // Healthcare providers, equipment and diagnostics
        ["MEDICAL", "MEDICINE", "HEALTHCARE", "HOSPITAL", "HOSPITALS", "CLINIC", "CLINICS",
         "DIAGNOSTIC", "DIAGNOSTICS"],

        // Aerospace and defense
        ["AEROSPACE", "DEFENSE", "DEFENCE", "MILITARY"],

        // Telecommunications
        ["TELECOM", "TELECOMMUNICATION", "TELECOMMUNICATIONS", "WIRELESS", "CELLULAR", "CARRIER", "CARRIERS"],

        // Oil and petroleum (intentionally separate from mining)
        ["OIL", "PETROLEUM", "CRUDE"],

        // Capital markets, brokerage and investment
        ["CAPITAL", "BROKER", "BROKERS", "BROKERAGE", "INVESTMENT", "WEALTH"],

        // Construction and infrastructure
        ["CONSTRUCTION", "BUILDER", "BUILDERS", "BUILDING", "INFRASTRUCTURE", "CONTRACTOR", "CONTRACTORS"],

        // Food, beverage and restaurants
        ["FOOD", "BEVERAGE", "BEVERAGES", "NUTRITION", "RESTAURANT", "RESTAURANTS", "DINING"],

        // Electric utilities
        ["UTILITY", "UTILITIES", "ELECTRIC", "ELECTRICAL"],
    ];

    // Token → group index lookup built once at startup.
    private static readonly FrozenDictionary<string, int> SynonymLookup = BuildSynonymLookup();

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="value"/> and <paramref name="other"/>
    /// are considered the same sector or industry name.
    ///
    /// Comparison order (fast → slow, specific → semantic):
    ///   1. Case-insensitive exact match.
    ///   2. Normalized token concatenation (expand &amp;, split on _/-/,, strip noise suffixes).
    ///   3. Plural/singular normalization — strip one trailing 'S' from each joined string.
    ///   4. Prefix containment — one normalized form is a prefix of the other (≥5 chars).
    ///   5. Word-overlap — any token &gt;3 chars shared by both sides.
    ///   6. Token prefix — one token starts with the other (both ≥5 chars).
    ///   7. Synonym expansion — any token pair maps to the same domain synonym cluster
    ///      (e.g. "Gold" ↔ "Metals", "Banking" ↔ "Banks", "Property" ↔ "Real Estate").
    /// </summary>
    public static bool IsMatch(string? value, string? other)
    {
        if (value is null || other is null)
            return false;

        // Step 1 — exact
        if (string.Equals(value, other, StringComparison.OrdinalIgnoreCase))
            return true;

        var valueTokens = Tokenize(value);
        var otherTokens = Tokenize(other);

        var valueConcat = string.Concat(valueTokens);
        var otherConcat = string.Concat(otherTokens);

        // Step 2 — normalized concat
        if (valueConcat == otherConcat)
            return true;

        // Step 3 — plural normalization ("FINANCIALS" → "FINANCIAL" == "FINANCIAL")
        if (StripPlural(valueConcat) == StripPlural(otherConcat))
            return true;

        // Step 4 — prefix containment ("PHARMA" is a prefix of "PHARMACEUTICALS"; min 5 chars)
        // StartsWith only — Contains would allow suffix matches (e.g. "TECHNOLOGY" inside "BIOTECHNOLOGY").
        if (valueConcat.Length >= 5 && otherConcat.Length >= 5 &&
            (valueConcat.StartsWith(otherConcat) || otherConcat.StartsWith(valueConcat)))
        {
            return true;
        }

        // Step 5 — word-overlap (any shared token > 3 chars)
        var otherSet = new HashSet<string>(otherTokens, StringComparer.Ordinal);
        if (valueTokens.Any(t => t.Length > 3 && otherSet.Contains(t)))
            return true;

        // Step 6 — token prefix ("FINANCIAL" is prefix of "FINANCIALS"; both ≥5 chars)
        foreach (var vt in valueTokens)
        {
            if (vt.Length < 5) continue;
            foreach (var ot in otherTokens)
            {
                if (ot.Length < 5) continue;
                var (shorter, longer) = vt.Length <= ot.Length ? (vt, ot) : (ot, vt);
                if (longer.StartsWith(shorter))
                    return true;
            }
        }

        // Step 7 — synonym cluster expansion
        var valueGroups = BuildGroupSet(valueTokens);
        if (valueGroups is not null)
        {
            var otherGroups = BuildGroupSet(otherTokens);
            if (otherGroups is not null && valueGroups.Overlaps(otherGroups))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Extended match for description fields. Splits the description on commas and
    /// tests each phrase individually with <see cref="IsMatch"/>, so a description like
    /// "Medical devices, equipment" matches the raw value "Medical - devices".
    /// Phrase-by-phrase matching avoids false positives that arise from running
    /// <see cref="IsMatch"/> against the full concatenated description string
    /// (e.g. a description containing "biotechnology" would otherwise incorrectly
    /// match a raw value of "technology" via the prefix/substring steps).
    /// Null-safe — returns <see langword="false"/> when either argument is null.
    /// </summary>
    public static bool IsMatchInDescription(string? description, string? raw)
    {
        if (description is null || raw is null) return false;

        // Phrase-by-phrase: split description on commas and check each phrase.
        foreach (var phrase in description.Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (phrase.Length >= 4 && IsMatch(phrase, raw))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> when the two strings share at least one token longer
    /// than 3 characters (after noise-suffix stripping).
    /// Uses pure token identity — <strong>no synonym expansion</strong> — so it provides a
    /// higher-confidence signal than <see cref="IsMatch"/> for ranking purposes.
    /// Null-safe: returns <see langword="false"/> when either argument is null.
    /// </summary>
    public static bool HasTokenOverlap(string? a, string? b)
    {
        if (a is null || b is null) return false;

        var aTokens = Tokenize(a);
        var bSet = new HashSet<string>(Tokenize(b), StringComparer.Ordinal);
        return aTokens.Any(t => t.Length > 3 && bSet.Contains(t));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static FrozenDictionary<string, int> BuildSynonymLookup()
    {
        var dict = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < SynonymGroups.Length; i++)
            foreach (var word in SynonymGroups[i])
                dict.TryAdd(word, i);   // first declaration wins on collision
        return dict.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Returns the set of synonym-group indices represented by <paramref name="tokens"/>,
    /// or <see langword="null"/> when no token belongs to any group.</summary>
    private static HashSet<int>? BuildGroupSet(string[] tokens)
    {
        HashSet<int>? groups = null;
        foreach (var t in tokens)
        {
            if (SynonymLookup.TryGetValue(t, out var g))
                (groups ??= []).Add(g);
        }
        return groups;
    }

    private static string StripPlural(string value) =>
        value.EndsWith('S') ? value[..^1] : value;

    private static string[] Tokenize(string value)
    {
        var upper = value
            .ToUpperInvariant()
            .Replace("BASIC", "")
            .Replace("&", "AND")
            .Replace("_", " ")
            .Replace("-", " ")
            .Replace(",", " ")
            .Replace("  ", " ")
            .Replace("  ", " ")
            .Replace("  ", " ");

        foreach (var noise in NoiseSuffixes)
            upper = upper.Replace(noise, string.Empty);

        return upper.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}


