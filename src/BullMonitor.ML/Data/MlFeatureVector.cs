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
    /// True when the stock is in the top 20% of 28-day forward returns across the
    /// universe on this snapshot date (cross-sectional relative return label).
    /// Populated by <see cref="LabelAssigner"/> — never set manually.
    /// Rows where earnings fall within the 28-day forward window are excluded from training entirely.
    /// </summary>
    [LoadColumn(43), ColumnName("Label")]
    public bool IsTopQuintileRiser28D { get; set; }

    // ── D additions: role-weighted insider scoring ────────────────────────────

    /// <summary>Sum of (roleWeight × recencyDecay) for informative buys in last 30D.
    /// CEO/CFO open-market buys carry 3× weight over a Director (1.5×).</summary>
    [LoadColumn(44)] public float RoleWtdInsiderBuyScore30D { get; set; }

    /// <summary>Sum of (roleWeight × recencyDecay) for informative sells in last 30D.</summary>
    [LoadColumn(45)] public float RoleWtdInsiderSellScore30D { get; set; }

    // ── E addition: total options volume spike ────────────────────────────────

    /// <summary>(CallVolume + PutVolume) today vs 20D average — unusually high total activity
    /// signals informed positioning regardless of direction.</summary>
    [LoadColumn(46)] public float TotalOptionsVolumeSpike { get; set; }

    // ── F addition: hedge-fund accumulation streak ────────────────────────────

    /// <summary>Count of consecutive quarters where both TotalHolders and TotalShares increased.
    /// Consecutive accumulation indicates a building institutional thesis.</summary>
    [LoadColumn(47)] public float HfConsecutiveAccumulation { get; set; }

    // ── G additions: earnings quality ─────────────────────────────────────────

    /// <summary>Average EPS surprise % over last 3 quarters. Consistent beater vs lucky one-off.</summary>
    [LoadColumn(48)] public float AvgEpsSurprisePct3Q { get; set; }

    /// <summary>1f when both EPS and revenue beat in the most recent quarter (quality beat signal).</summary>
    [LoadColumn(49)] public float EarningsBothBeat { get; set; }

    // ── H additions: dividend raise history ───────────────────────────────────

    /// <summary>Count of consecutive quarterly dividend raises (dividend-aristocrat signal).</summary>
    [LoadColumn(50)] public float DividendRaiseStreak { get; set; }

    /// <summary>1f when the most recent dividend is a special/one-off payment (cash-flush signal).</summary>
    [LoadColumn(51)] public float IsSpecialDividend { get; set; }

    // ── I additions: intermediate returns + accumulation/distribution ─────────

    /// <summary>7-day price return. Short-term momentum confirmation.</summary>
    [LoadColumn(52)] public float Return7D { get; set; }

    /// <summary>14-day price return. Medium-term momentum (between weekly and monthly).</summary>
    [LoadColumn(53)] public float Return14D { get; set; }

    /// <summary>Volume-weighted accumulation/distribution score over last 20 days.
    /// +1 = every up-day had full volume; -1 = every down-day had full volume.</summary>
    [LoadColumn(54)] public float AccDistScore { get; set; }

    // ── A: FINRA Consolidated Short Interest (bi-weekly, available since 2017) ──

    /// <summary>Most recent days-to-cover (short position ÷ avg daily volume).
    /// High DTC = slow unwind = squeeze risk when combined with a catalyst.</summary>
    [LoadColumn(55)] public float SiDaysToCover { get; set; }

    /// <summary>% change in short position vs prior settlement cycle.
    /// Positive = shorts increasing (bearish pressure); negative = shorts covering.</summary>
    [LoadColumn(56)] public float SiChangePercent { get; set; }

    /// <summary>Sum of sign(ΔSI) over last 3 settlement cycles (range −3 to +3).
    /// Negative = sustained short building; positive = sustained covering trend.</summary>
    [LoadColumn(57)] public float SiMomentum { get; set; }

    /// <summary>Count of consecutive settlement cycles with increasing short interest.
    /// 3+ = strong bearish conviction by short sellers.</summary>
    [LoadColumn(58)] public float SiConsecutiveIncreases { get; set; }

    /// <summary>DTC × direction multiplier: positive when high DTC + shorts covering (squeeze setup);
    /// negative when high DTC + shorts adding (trapped longs).</summary>
    [LoadColumn(59)] public float SiSqueezeScore { get; set; }

    // ── C expansion: full consensus picture ──────────────────────────────────
    // Raw counts and percentages for all-analyst and top-analyst panels.
    // Sell% and Hold% changes are leading indicators — a rising sell% is
    // more predictive than a falling buy% alone.

    [LoadColumn(60)] public float AllBuyCount { get; set; }
    [LoadColumn(61)] public float AllHoldCount { get; set; }
    [LoadColumn(62)] public float AllSellCount { get; set; }
    /// <summary>Hold% of all analysts. Rising hold% can mean analysts shifting from buy → hold.</summary>
    [LoadColumn(63)] public float AllHoldPct { get; set; }
    /// <summary>Sell% of all analysts. Rising sell% is a stronger negative signal than falling buy%.</summary>
    [LoadColumn(64)] public float AllSellPct { get; set; }
    /// <summary>Total analyst count covering the stock. Increased coverage = rising attention.</summary>
    [LoadColumn(65)] public float AllTotalAnalysts { get; set; }
    [LoadColumn(66)] public float TopBuyCount { get; set; }
    [LoadColumn(67)] public float TopHoldCount { get; set; }
    [LoadColumn(68)] public float TopSellCount { get; set; }
    [LoadColumn(69)] public float TopHoldPct { get; set; }
    [LoadColumn(70)] public float TopSellPct { get; set; }
    /// <summary>All-analyst buy-% change vs 7 days ago (short-term consensus shift).</summary>
    [LoadColumn(71)] public float AllBuyPctDelta7D { get; set; }
    /// <summary>All-analyst buy-% change vs 28 days ago (broader trend).</summary>
    [LoadColumn(72)] public float AllBuyPctDelta28D { get; set; }
    /// <summary>All-analyst sell-% change vs 14 days ago. Rising = deteriorating sentiment.</summary>
    [LoadColumn(73)] public float AllSellPctDelta14D { get; set; }
    /// <summary>All-analyst hold-% change vs 14 days ago. Rising hold% often precedes a sell increase.</summary>
    [LoadColumn(74)] public float AllHoldPctDelta14D { get; set; }
    /// <summary>Top-analyst buy-% change vs 28 days ago. Smart-money long-cycle shift.</summary>
    [LoadColumn(75)] public float TopBuyPctDelta28D { get; set; }
    /// <summary>Consensus buy-% momentum: 7D delta minus ¼ of 28D delta.
    /// Positive = buy% is accelerating faster than the prior trend.</summary>
    [LoadColumn(76)] public float ConsensusMomentum { get; set; }

    // ── I expansion: market-relative and sector-relative returns ──────────────
    // These measure alpha vs benchmark, not just raw return.
    // Missing (-1) when SPY or sector ETF price data is absent.

    [LoadColumn(77)] public float ReturnVsMarket7D { get; set; }
    [LoadColumn(78)] public float ReturnVsMarket14D { get; set; }
    [LoadColumn(79)] public float ReturnVsMarket28D { get; set; }
    [LoadColumn(80)] public float ReturnVsSector7D { get; set; }
    [LoadColumn(81)] public float ReturnVsSector14D { get; set; }
    [LoadColumn(82)] public float ReturnVsSector28D { get; set; }

    // ── J: signal momentum (delta-acceleration) ───────────────────────────────
    // These are designed to answer "did something CHANGE this week?".
    // The surge-detector model (SignalMomentumStrategy) uses only this group.

    /// <summary>(score7D / score14D) − 1: positive = analyst buy pressure accelerating this week.</summary>
    [LoadColumn(83)] public float BuyScoreMomentum { get; set; }
    /// <summary>Weighted PT revision 7D minus 14D: positive = PT revisions speeding up this week.</summary>
    [LoadColumn(84)] public float PtRevisionAcceleration { get; set; }
    /// <summary>(avg volume last 5D / avg volume prior 5D) − 1: positive = volume picking up.</summary>
    [LoadColumn(85)] public float VolumeSpikeAcceleration { get; set; }
    /// <summary>Rank-weighted buy score over the last 28 days (long-cycle baseline for momentum comparison).</summary>
    [LoadColumn(86)] public float RankWtdBuyScore28D { get; set; }
    /// <summary>Rank-weighted sell score over the last 28 days.</summary>
    [LoadColumn(87)] public float RankWtdSellScore28D { get; set; }

    // ── E expansion: longer-window options deltas ─────────────────────────────

    /// <summary>Put/call ratio change vs 14 days ago. Sustained PCR decline = growing call bias.</summary>
    [LoadColumn(88)] public float PutCallRatioDelta14D { get; set; }
    /// <summary>Implied volatility change vs 14 days ago. Rising IV = market pricing in movement.</summary>
    [LoadColumn(89)] public float IvDelta14D { get; set; }

    // ── K: Market regime context ───────────────────────────────────────────────
    // The ABSOLUTE return of the benchmark over recent windows, independent of the stock.
    // Gives the model regime context: is this a risk-on rally or a bear-market bounce?
    // Missing when benchmark price history is absent (early training rows before ETF seeding).

    /// <summary>SPY absolute 14-day return. Positive = risk-on; negative = risk-off.</summary>
    [LoadColumn(90)] public float SpyReturn14D { get; set; }

    /// <summary>SPY absolute 28-day return. Positive = bull trend; negative = bear.</summary>
    [LoadColumn(91)] public float SpyReturn28D { get; set; }

    /// <summary>Sector ETF absolute 14-day return. Sector hot/cold context independent of the stock.</summary>
    [LoadColumn(92)] public float SectorReturn14D { get; set; }

    /// <summary>Sector ETF absolute 28-day return.</summary>
    [LoadColumn(93)] public float SectorReturn28D { get; set; }

    // ── G expansion: earnings quality trajectory ───────────────────────────────

    /// <summary>
    /// Linear slope of EPS surprise % over the last 3 quarters (Q3 minus Q1 divided by 2).
    /// Positive = company is beating by more each quarter (improving execution).
    /// Negative = beat quality deteriorating (one-off vs structural outperformer).
    /// Missing when fewer than 2 quarters of history are available.
    /// </summary>
    [LoadColumn(94)] public float EpsSurpriseSlopeQ3 { get; set; }

    // ── L: Multi-signal confluence ─────────────────────────────────────────────

    /// <summary>
    /// Count of independently bullish signals firing simultaneously (0–5 scale).
    /// Each of the following adds 1 when it reads bullish:
    ///   (1) analyst buy pressure accelerating this week (BuyScoreMomentum &gt; 0)
    ///   (2) consensus buy% improving vs 14D ago (AllBuyPctDelta14D &gt; 0)
    ///   (3) options call bias growing (PutCallRatioDelta5D &lt; 0)
    ///   (4) positive price return vs market last 14D (ReturnVsMarket14D &gt; 0)
    ///   (5) short interest declining (SiMomentum &lt; 0)
    /// A count of 4–5 is a strong confluence signal; 0–1 is noise.
    /// </summary>
    [LoadColumn(95)] public float BullishConfluenceCount { get; set; }

    [LoadColumn(96)] public float VolatileAtr { get; set; }

    [LoadColumn(97)] public float VolatilitySpike { get; set; }

    [LoadColumn(98)] public float SectorMomentum28D { get; set; }

    [LoadColumn(99)] public float NetInsiderSentiment30DExtended { get; set; }

    // ── Meta / training-only columns ──────────────────────────────────────────

    /// <summary>
    /// Recency weight assigned during training (exponential decay by snapshot age).
    /// Not a model feature — used as ExampleWeightColumnName for sample weighting.
    /// Defaults to 1.0 (no weight) during inference.
    /// </summary>
    [ColumnName("SampleWeight")]
    public float SampleWeight { get; set; } = 1f;
}
