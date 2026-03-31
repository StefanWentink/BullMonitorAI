using System.Text.RegularExpressions;
using BullMonitor.Common.Enums;

namespace BullMonitor.Mine.Abstractions;

public static class ProviderExtensions
{
    private static readonly Regex _wordPattern = new(@"[A-Z][a-z]*", RegexOptions.Compiled);

    // Generic domain words that are never part of a vendor name — strip from the end.
    private static readonly HashSet<string> _trailingWordsToRemove = new(StringComparer.Ordinal)
    {
        "Provider", "Rating", "Stock", "Price", "List", "Data", "History"
    };

    /// <summary>
    /// Returns the vendor prefix derived from the concrete type name.
    /// Splits on PascalCase word boundaries and removes trailing generic domain words.
    /// Examples: FmpRatingProvider → "Fmp", YahooFinanceStockPriceProvider → "YahooFinance"
    /// </summary>
    public static string GetProviderName(this IExternalDataProvider provider)
    {
        var words = _wordPattern.Matches(provider.GetType().Name)
            .Select(m => m.Value)
            .ToList();

        while (words.Count > 1 && _trailingWordsToRemove.Contains(words[^1]))
            words.RemoveAt(words.Count - 1);

        return string.Concat(words);
    }

    /// <summary>
    /// Returns the typed <see cref="ProviderName"/> enum value for this provider.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the derived provider name does not match any <see cref="ProviderName"/> member.
    /// Add a matching member to the enum or adjust the provider class name.
    /// </exception>
    public static ProviderName GetProvider(this IExternalDataProvider provider)
    {
        var name = provider.GetProviderName();
        if (!Enum.TryParse<ProviderName>(name, out var result))
            throw new InvalidOperationException(
                $"Provider name '{name}' (derived from '{provider.GetType().Name}') does not match any {nameof(ProviderName)} enum value.");
        return result;
    }
}
