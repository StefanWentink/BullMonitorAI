using Microsoft.ML.Data;

namespace BullMonitor.ML.Data;

/// <summary>
/// One training / inference row per stock per date.
/// All features are <c>float</c>; missing values use <see cref="MlMissing.Value"/> (-1f)
/// so that FastTree's built-in split-on-missing handles them correctly.
///
/// Scope: TipRanksAnalystRatings, TipRanksConsensusSnapshots, TipRanksDividends,
///        TipRanksEarningsRecords, TipRanksHedgeFundActivity, TipRanksInsiderTransactions,
///        TipRanksOptionsActivity, StockPrices.
///
/// Out of scope (insufficient history or separate model):
///   • TipRanksRating        — only ~3 weeks of data; re-add when ≥6 months accumulated
///   • ZacksRating           — same constraint
///   • TipRanksDrugPipeline  — applies to pharma subset only; dedicated biotech model
///
/// Feature groups:
///   B  — TipRanksAnalystRating events (rank-weighted, recency-aware, per-action-type)
///   C  — TipRanksConsensusSnapshot weekly deltas
///   D  — TipRanksInsiderTransaction event windows
///   E  — TipRanksOptionsActivity daily flow
///   F  — TipRanksHedgeFundActivity quarterly positioning
///   G  — TipRanksEarningsRecord beat streaks + surprise magnitudes
///   H  — TipRanksDividend yield + days-to-ex-date
///   I  — StockPrice momentum and volume
/// </summary>
public sealed class MlFeatureVector
{
    // ── B: TipRanksAnalystRating events ──────────────────────────────────────
    // Rank-adjusted and recency-weighted so that a rank-1 analyst initiating at buy
    // contributes far more signal than a rank-1000 analyst reiterating a hold.

    /// <summary>Sum of (successRate × recencyWeight) for all buy-direction events in last 7D.</summary>
    [LoadColumn(0)] public float RankWtdBuyScore7D { get; set; }

    /// <summary>Sum of (successRate × recencyWeight) for all sell-direction events in last 7D.</summary>
    [LoadColumn(1)] public float RankWtdSellScore7D { get; set; }

    /// <summary>Sum of (successRate × recencyWeight) for all buy-direction events in last 14D.</summary>
    [LoadColumn(2)] public float RankWtdBuyScore14D { get; set; }

    /// <summary>Sum of (successRate × recencyWeight) for all sell-direction events in last 14D.</summary>
    [LoadColumn(3)] public float RankWtdSellScore14D { get; set; }

    /// <summary>Count of new-coverage initiations in last 14D.</summary>
    [LoadColumn(4)] public float InitiationCount14D { get; set; }

    /// <summary>Count of new-coverage initiations by analysts ranked ≤300 in last 14D.</summary>
    [LoadColumn(5)] public float TopInitiationCount14D { get; set; }

    /// <summary>Count of explicit reiteration-buy actions in last 14D (conviction-hold signal).</summary>
    [LoadColumn(6)] public float ReiterationBuyCount14D { get; set; }

    /// <summary>Count of downgrade actions in last 14D.</summary>
    [LoadColumn(7)] public float DowngradeCount14D { get; set; }

    /// <summary>Success-rate-weighted average PT revision % over last 14D.
    /// Positive = consensus PT moving up.</summary>
    [LoadColumn(8)] public float WtdPtRevisionPct14D { get; set; }

    /// <summary>(upgrades − downgrades) / total analyst events in last 14D.</summary>
    [LoadColumn(9)] public float NetUpgradeSentiment14D { get; set; }

    /// <summary>Sum of successRate for events from analysts ranked ≤200 in last 14D.
    /// High-conviction signal: star analysts moving in the same direction.</summary>
    [LoadColumn(10)] public float HighConvictionScore14D { get; set; }

    /// <summary>Count of PT revisions upward (regardless of rating action) in last 30D.</summary>
    [LoadColumn(11)] public float PtRevisionUpCount30D { get; set; }

    // ── C: TipRanksConsensusSnapshot deltas ──────────────────────────────────

    /// <summary>All-analyst buy-% change vs 14 days ago.</summary>
    [LoadColumn(12)] public float AllBuyPctDelta14D { get; set; }

    /// <summary>Top-analyst buy-% change vs 14 days ago.</summary>
    [LoadColumn(13)] public float TopBuyPctDelta14D { get; set; }

    /// <summary>Top-analyst buy% minus all-analyst buy% (smart-money divergence).</summary>
    [LoadColumn(14)] public float SmartMoneyDivergence { get; set; }

    // ── D: TipRanksInsiderTransaction windows ────────────────────────────────

    [LoadColumn(15)] public float InformativeBuys30D { get; set; }
    [LoadColumn(16)] public float InformativeSells30D { get; set; }
    [LoadColumn(17)] public float NetInsiderSentiment30D { get; set; } // (buys-sells)/(buys+sells)
    [LoadColumn(18)] public float InsiderClusterBuy14D { get; set; } // 1f if ≥3 distinct insiders bought
    [LoadColumn(19)] public float InformativeBuys90D { get; set; }
    [LoadColumn(20)] public float NetInsiderSentiment90D { get; set; }

    // ── E: TipRanksOptionsActivity ────────────────────────────────────────────

    [LoadColumn(21)] public float PutCallRatio { get; set; }
    [LoadColumn(22)] public float PutCallRatioDelta5D { get; set; } // negative = bullish shift
    [LoadColumn(23)] public float ImpliedVolatility { get; set; }
    [LoadColumn(24)] public float IvDelta5D { get; set; } // IV expansion
    [LoadColumn(25)] public float CallVolumeSpike { get; set; } // today / 20D avg

    // ── F: TipRanksHedgeFundActivity ─────────────────────────────────────────

    [LoadColumn(26)] public float HedgeFundHolderChangePct { get; set; }
    [LoadColumn(27)] public float HedgeFundSharesChangePct { get; set; }
    [LoadColumn(28)] public float IsHedgeFundAccumulating { get; set; } // 1f if both positive

    // ── G: TipRanksEarningsRecord ─────────────────────────────────────────────

    [LoadColumn(29)] public float LastEpsSurprisePct { get; set; }
    [LoadColumn(30)] public float LastRevSurprisePct { get; set; }
    [LoadColumn(31)] public float EpsBeatStreak { get; set; }
    [LoadColumn(32)] public float RevBeatStreak { get; set; }
    [LoadColumn(33)] public float DaysUntilEarnings { get; set; }
    [LoadColumn(34)] public float DaysSinceEarnings { get; set; }

    // ── H: TipRanksDividend ───────────────────────────────────────────────────

    [LoadColumn(35)] public float DividendYield { get; set; }
    [LoadColumn(36)] public float DaysToExDate { get; set; }

    // ── I: StockPrice momentum & volume ──────────────────────────────────────

    [LoadColumn(37)] public float Return5D { get; set; }
    [LoadColumn(38)] public float Return10D { get; set; }
    [LoadColumn(39)] public float Return20D { get; set; }
    [LoadColumn(40)] public float VolumeSpike { get; set; } // today / 20D avg vol
    [LoadColumn(41)] public float PriceVsSma20 { get; set; } // (price − SMA20) / SMA20
    [LoadColumn(42)] public float RsRating { get; set; } // 0-100 universe percentile

    // ── Label ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// True when the stock is in the top 20% of 30-day forward returns across the
    /// universe on this snapshot date (cross-sectional relative return label).
    /// Populated by <see cref="LabelAssigner"/> — never set manually.
    /// </summary>
    [LoadColumn(43), ColumnName("Label")]
    public bool IsTopQuintileRiser28D { get; set; }
}
