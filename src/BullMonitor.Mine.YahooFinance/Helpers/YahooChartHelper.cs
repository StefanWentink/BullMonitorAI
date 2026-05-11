using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.YahooFinance.Extensions;

namespace BullMonitor.Mine.YahooFinance.Helpers;

/// <summary>
/// Shared helpers for Yahoo Finance chart data extraction,
/// used by both <see cref="Providers.YahooFinanceProvider"/> and
/// <see cref="Providers.YahooFinanceBenchmarkProvider"/>.
/// </summary>
internal static class YahooChartHelper
{
    internal static StockPriceData? ExtractLatestPrice(YahooChartResult? chartResult, string symbol)
    {
        if (chartResult?.Meta?.RegularMarketPrice is null)
            return null;

        return new StockPriceData
        {
            Symbol = symbol,
            Date = DateOnly.FromDateTime(DateTime.Today),
            Open = chartResult.Meta.RegularMarketPrice ?? 0,
            High = chartResult.Meta.RegularMarketPrice ?? 0,
            Low = chartResult.Meta.RegularMarketPrice ?? 0,
            Close = chartResult.Meta.RegularMarketPrice ?? 0,
            AdjustedClose = chartResult.Meta.RegularMarketPrice ?? 0,
            Volume = chartResult.Meta.RegularMarketVolume ?? 0
        };
    }

    internal static bool IsUnauthorized(ProviderResult result) =>
        !result.IsSuccess && result.ErrorMessage?.StartsWith("HTTP 401", StringComparison.Ordinal) == true;
}
