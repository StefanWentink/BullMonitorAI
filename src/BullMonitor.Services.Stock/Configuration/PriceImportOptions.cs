namespace BullMonitor.Services.Stock.Configuration;

public sealed class PriceImportOptions
{
    public const string SectionName = "PriceImport";

    /// <summary>
    /// When <c>true</c>, stocks whose TipRanks price history endpoint returns no bars
    /// (or marks the symbol as not-found) will be retried against Yahoo Finance.
    /// Default: <c>true</c> — the TipRanks stock-historical-prices endpoint is unreliable
    /// and frequently returns empty results, so Yahoo Finance provides OHLCV continuity.
    /// </summary>
    public bool EnableYahooFallback { get; set; } = true;
}
