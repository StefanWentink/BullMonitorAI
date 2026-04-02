using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.Zacks;

/// <summary>
/// A single time-point EPS consensus estimate.
/// </summary>
public class EarningsEstimatePoint
{
    public DateTime Date { get; init; }
    public decimal? Estimate { get; init; }
}

/// <summary>
/// Forward EPS consensus estimate history for a single fiscal year.
/// </summary>
public class EarningsConsensusYear
{
    public int Year { get; init; }
    /// <summary>Most recent consensus EPS estimate for this year.</summary>
    public decimal? LatestEstimate { get; init; }
    /// <summary>Monthly estimate revision history, newest first.</summary>
    public List<EarningsEstimatePoint> History { get; init; } = [];
}

/// <summary>
/// A single quarterly EPS surprise data point (actual minus estimate).
/// </summary>
public class EarningsSurprisePoint
{
    /// <summary>Earnings reporting date.</summary>
    public DateTime Date { get; init; }
    /// <summary>EPS surprise value as reported by the data source.</summary>
    public decimal? SurpriseValue { get; init; }
}

/// <summary>
/// Result wrapper for earnings estimate queries. Includes forward EPS estimates per fiscal year,
/// EPS surprise history, and a fundamental snapshot (PE, dividends, 52-week range, next earnings).
/// </summary>
public class EarningsEstimateResult : ProviderJsonResult, IProviderResultFactory<EarningsEstimateResult>
{
    /// <summary>Forward EPS consensus estimates grouped by fiscal year, oldest year first.</summary>
    public List<EarningsConsensusYear> ForwardEstimates { get; init; } = [];

    /// <summary>Quarterly EPS surprise history, newest first.</summary>
    public List<EarningsSurprisePoint> SurpriseHistory { get; init; } = [];

    // ── Fundamental snapshot ─────────────────────────────────────────────────

    /// <summary>Forward (next-twelve-months) P/E ratio.</summary>
    public decimal? ForwardPeRatio { get; init; }

    /// <summary>Trailing twelve-month EPS.</summary>
    public decimal? TrailingEps { get; init; }

    /// <summary>Annual dividend yield as a percentage (4.24 = 4.24%).</summary>
    public decimal? DividendYield { get; init; }

    public decimal? FiftyTwoWeekHigh { get; init; }
    public decimal? FiftyTwoWeekLow { get; init; }

    /// <summary>Volatility as reported by the data source (e.g. 0.26 = 26%).</summary>
    public decimal? Volatility { get; init; }

    public long? MarketCap { get; init; }

    /// <summary>Confirmed next earnings reporting date.</summary>
    public DateTime? NextEarningsDate { get; init; }

    /// <summary>After-hours / pre-market price.</summary>
    public decimal? AfterHoursPrice { get; init; }

    public static EarningsEstimateResult CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}
