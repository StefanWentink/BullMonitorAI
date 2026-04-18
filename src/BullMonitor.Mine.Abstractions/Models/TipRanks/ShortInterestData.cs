namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Statistics data sourced from the TipRanks <c>stock-statistics/payload.json</c> endpoint.
/// Contains profitability and solvency ratios from <c>models.stocks[n].financial.ttm.ratios</c>.
/// </summary>
public sealed class ShortInterestData
{
    public string Symbol { get; init; } = "";

    // ── Profitability & solvency ratios ───────────────────────────────────────

    /// <summary>Net profit margin (fraction, e.g. 0.15 = 15%).</summary>
    public double? NetMargin { get; init; }

    /// <summary>Gross profit margin (fraction).</summary>
    public double? GrossMargin { get; init; }

    /// <summary>Operating profit margin (fraction).</summary>
    public double? OperatingMargin { get; init; }

    /// <summary>Total debt ÷ total equity.</summary>
    public double? DebtToEquity { get; init; }

    /// <summary>Current assets ÷ current liabilities (liquidity proxy).</summary>
    public double? CurrentRatio { get; init; }

    /// <summary>Net income ÷ total assets (fraction).</summary>
    public double? ReturnOnAssets { get; init; }
}
