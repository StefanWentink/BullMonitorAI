namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Fundamental financial metrics for a single stock from TipRanks.
/// </summary>
public sealed class FundamentalsData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }

    // ── Valuation ratios ──────────────────────────────────────────────────────

    public double? Pe { get; init; }
    public double? PegRatio { get; init; }
    public double? PriceToBook { get; init; }
    public double? PriceToSales { get; init; }
    public double? PriceFreeCashFlowRatio { get; init; }

    // ── Risk ──────────────────────────────────────────────────────────────────

    public double? Beta { get; init; }
    public double? Alpha { get; init; }

    // ── Profitability / growth ────────────────────────────────────────────────

    public double? ReturnOnEquity { get; init; }
    public double? RevenueGrowth { get; init; }
    public double? EpsGrowth { get; init; }
    public double? EpsTtm { get; init; }

    // ── Income ────────────────────────────────────────────────────────────────

    /// <summary>Trailing dividend yield as a fraction (0.041 = 4.1%).</summary>
    public double? Yield { get; init; }
    /// <summary>Forward dividend yield as a fraction.</summary>
    public double? YieldForward { get; init; }
    public double? PayoutRatio { get; init; }

    // ── Size ──────────────────────────────────────────────────────────────────

    public long? MarketCap { get; init; }
    public long? EnterpriseValue { get; init; }

    // ── TipRanks composite ────────────────────────────────────────────────────

    /// <summary>TipRanks fundamental score 0–100.</summary>
    public int? Score { get; init; }
}
