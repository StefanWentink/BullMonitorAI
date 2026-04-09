namespace BullMonitor.Services.Stock.Configuration;

public sealed class PriceImportOptions
{
    public const string SectionName = "PriceImport";

    /// <summary>
    /// When <c>true</c>, stocks that are not found on the TipRanks price provider
    /// will be retried against Yahoo Finance before being skipped.
    /// Default: <c>false</c> — Yahoo Finance fallback is opt-in to avoid
    /// consuming the Yahoo rate-limit budget for stocks that simply don't exist.
    /// </summary>
    public bool EnableYahooFallback { get; set; } = false;
}
