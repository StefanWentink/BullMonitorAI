namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Statistics data sourced from the TipRanks <c>stock-statistics/payload.json</c> endpoint.
/// Combines short-interest metrics with profitability and solvency ratios.
/// </summary>
public sealed class ShortInterestData
{
    public string Symbol { get; init; } = "";

    // ── Short interest ────────────────────────────────────────────────────────

    /// <summary>Short interest as a fraction of the float (e.g. 0.085 = 8.5%).</summary>
    public decimal? ShortInterestPercent { get; init; }

    /// <summary>Days to cover (shares short ÷ average daily volume).</summary>
    public double? ShortRatioDays { get; init; }

    // ── Profitability & solvency ratios — verify field names from probe JSON ──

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
