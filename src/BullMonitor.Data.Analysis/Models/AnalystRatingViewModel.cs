namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Pre-computed analyst rating viewmodel. All domain calculations are resolved
/// server-side so the frontend is responsible only for presentation concerns
/// (colours, SVG coordinates, dot-radius normalisation).
/// </summary>
public sealed record AnalystRatingViewModel
{
    public required DateOnly RatingDate { get; init; }
    public required string NewRating { get; init; }
    public string? Action { get; init; }
    public decimal? PriceTarget { get; init; }
    public decimal? PreviousPriceTarget { get; init; }

    /// <summary>
    /// 0–100 score mapped from <see cref="NewRating"/>:
    /// strong buy → 90, buy/outperform/overweight → 70,
    /// hold/neutral/equal-weight/market perform → 50,
    /// sell/underperform/underweight → 25, strong sell → 10, unknown → null.
    /// </summary>
    public int? RatingScore { get; init; }

    /// <summary>True = PT raised vs previous; false = lowered; null = no prior PT.</summary>
    public bool? IsPtRaise { get; init; }

    public string? AnalystFirm { get; init; }
    public string? AnalystName { get; init; }
    public int? AnalystRank { get; init; }

    /// <summary>Ratio 0–1 of the analyst's historically successful calls.</summary>
    public double? SuccessRate { get; init; }

    /// <summary>Average return across all stocks the analyst has rated.</summary>
    public double? AvgReturn { get; init; }

    /// <summary>0–100 combined analyst quality score (SR × AR formula).</summary>
    public int QualityScore { get; init; }

    /// <summary>
    /// Quality-factor × exponential time-decay weight relative to today (6-month half-life).
    /// Used by the frontend to normalise dot sizes — not normalised itself so the
    /// frontend can pick the dataset max after filtering.
    /// </summary>
    public double QualityWeight { get; init; }
}
