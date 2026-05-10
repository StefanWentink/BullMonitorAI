namespace BullMonitor.Api.Contracts;

/// <param name="Quantity">Shares traded. Positive = buy, negative = sell.</param>
/// <param name="PricePerShare">Price per share in the stock's native currency (typically USD).</param>
/// <param name="TransactionDate">UTC date/time of the transaction. Defaults to now when omitted.</param>
/// <param name="UsdEurRate">USD-to-EUR rate at time of transaction (e.g. 0.93 means $1 = €0.93). Optional.</param>
/// <param name="Note">Optional broker reference or personal note.</param>
internal record RegisterTransactionRequest(
    decimal Quantity,
    decimal PricePerShare,
    DateTime? TransactionDate,
    decimal? UsdEurRate,
    string? Note);

// ── Portfolio response contracts ──────────────────────────────────────────────

/// <summary>Current position P&amp;L for a single stock, including EUR-equivalent values.</summary>
/// <param name="Symbol">Stock ticker symbol.</param>
/// <param name="StockName">Full company name.</param>
/// <param name="StockId">Database stock id.</param>
/// <param name="NetShares">Net shares currently held (buys − sells).</param>
/// <param name="AvgBuyPriceUsd">Weighted-average buy price in USD.</param>
/// <param name="CostUsd">Total purchase cost in USD (buy side only).</param>
/// <param name="CostEur">Total purchase cost converted to EUR at the per-transaction exchange rate. Null when no rates stored.</param>
/// <param name="LatestPriceUsd">Most-recent closing price in USD.</param>
/// <param name="LatestPriceDate">Date of <paramref name="LatestPriceUsd"/>.</param>
/// <param name="CurrentValueUsd">Current market value in USD (NetShares × LatestPriceUsd). Null when no price.</param>
/// <param name="CurrentValueEur">Current market value in EUR (CurrentValueUsd × eurRate). Null when rate unavailable.</param>
/// <param name="GainUsd">Unrealized gain in USD (CurrentValueUsd − cost in USD). Null when no price.</param>
/// <param name="GainUsdPct">Unrealized gain as a percentage of cost in USD.</param>
/// <param name="GainEur">Unrealized gain in EUR (CurrentValueEur − CostEur).</param>
/// <param name="GainEurPct">Unrealized gain as a percentage of CostEur.</param>
/// <param name="FxContributionEur">EUR gain attributed purely to FX movement (GainEur − GainUsd × eurRate).</param>
/// <param name="Trend7dPct">Price change % over the last 7 trading days in USD.</param>
/// <param name="Trend30dPct">Price change % over the last 30 trading days in USD.</param>
/// <param name="TransactionCount">Total number of transactions for this position.</param>
internal record PortfolioPositionResponse(
    string Symbol,
    string StockName,
    int StockId,
    decimal NetShares,
    decimal AvgBuyPriceUsd,
    decimal CostUsd,
    decimal? CostEur,
    decimal? LatestPriceUsd,
    DateOnly? LatestPriceDate,
    decimal? CurrentValueUsd,
    decimal? CurrentValueEur,
    decimal? GainUsd,
    decimal? GainUsdPct,
    decimal? GainEur,
    decimal? GainEurPct,
    decimal? FxContributionEur,
    decimal? Trend7dPct,
    decimal? Trend30dPct,
    int TransactionCount);

/// <summary>Portfolio summary response containing all active positions and totals.</summary>
internal record PortfolioSummaryResponse(
    decimal TotalCostUsd,
    decimal? TotalCostEur,
    decimal? TotalCurrentValueUsd,
    decimal? TotalCurrentValueEur,
    decimal? TotalGainUsd,
    decimal? TotalGainUsdPct,
    decimal? TotalGainEur,
    decimal? TotalGainEurPct,
    IReadOnlyList<PortfolioPositionResponse> Positions);

/// <summary>Projection for GetPortfolioSummaryAsync — replaces anonymous type.</summary>
internal record TransactionSummaryProjection(
    int StockId,
    string Symbol,
    string StockName,
    decimal Quantity,
    decimal PricePerShare,
    DateTime TransactionDate,
    decimal? UsdEurRate);

/// <summary>Projection for GetPortfolioByIdAsync — replaces anonymous type.</summary>
internal record TransactionDetailProjection(
    long Id,
    decimal Quantity,
    decimal PricePerShare,
    DateTime TransactionDate,
    decimal? UsdEurRate,
    string? Note,
    DateTime CreatedAt);
