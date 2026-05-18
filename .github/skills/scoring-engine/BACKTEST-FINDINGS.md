# Backtest Findings — Weight Redistribution v1

**Date:** 2026-05-16
**Data window:** ~4 rolling weekly periods (March 30 – April 28 2026)
**Method:** Rolling weekly backtest — score full universe each Monday, pick top-20, measure 14d/30d forward returns vs universe median
**Tests:** 11 scenarios (2 composites + 4 pillars + 3 combos + 2 discovery), all passed (4.6 hours runtime)

---

## ⚠️ Caveat

4 weekly periods is a very small sample. Results are **directional, not statistically significant**.
Structural insights (per-share signals bad, momentum good, insider bad) are more trustworthy than exact numbers.
Re-run after 8+ weeks of data to validate.

---

## Key Metrics Explained

- **Median Excess 30d**: Median of (stock return − universe median return) across all test weeks. Positive = signal adds alpha.
- **Hit Rate 30d**: Percentage of weeks where the top-20 picks beat the universe median. 50% = coin flip, 60%+ = meaningful, 70%+ = strong.

---

## Weight Distribution Principles

Three principles drove the redistribution:

### 1. Alpha Quality (Median Excess × Hit Rate)
Signals with high median AND high hit rate get maximum weight. High median + low hit rate = outlier-driven (reduce). Negative median + low hit rate = zero-weight.

### 2. Signal Depth (diversification within a parent)
A sub-pillar/pillar's weight should reflect `quality × depth`:
- **High alpha + deep (3+ strong children)** → heavy weight — diversified, resilient
- **High alpha + shallow (1 signal carrying everything)** → moderate weight — fragile
- **Low alpha + deep** → moderate weight — blend sometimes exceeds parts
- **Low alpha + shallow** → minimal weight

### 3. Effective Weight Propagation
A signal's real influence = `signal_weight × sub-pillar_weight × pillar_weight`. The strongest backtested signals must rank highest in effective weight too.

---

## Pillar Weights

| Pillar | Original | After redistribution | After post-peak fix | Rationale |
|---|---|---|---|---|
| Foundation | 0.15 | 0.10 | **0.15** | Restored: weak pillar needs more voice to anchor against post-peak momentum traps |
| Current Signal | 0.25 | 0.40 | **0.35** | Reduced: 40% was too much backward-looking signal weight |
| Signal Momentum | 0.35 | 0.35 | **0.35** | Unchanged |
| Relative Positioning | 0.25 | 0.15 | **0.15** | Unchanged |

**Post-peak fix rationale:** Top-20 stocks were all post-peak: huge quarterly runs now declining. CS (40%) + SM (35%) = 75% backward-looking signals that stay lit after the turn. Foundation at 10% was too weak to pull scores down. Rebalancing to 15/35/35/15 plus the Momentum Exhaustion gate addresses this.

---

## Top 10 Effective Weights (post-redistribution)

| Signal | Med30d | HR30d | AlphaQ | Effective W | Pillar |
|---|---|---|---|---|---|
| Momentum12M | +17.3% | 72.5% | 12.54 | **3.38%** | RelativePositioning |
| BeatStreak | +4.0% | 57.5% | 2.30 | **2.45%** | SignalMomentum |
| EpsSurpriseTrend | +7.6% | 65.0% | 4.94 | **2.45%** | SignalMomentum |
| PutCallRatio | +6.7% | 70.0% | 4.69 | **2.16%** | CurrentSignal |
| CallDominance | +6.2% | 65.0% | 4.03 | **2.16%** | CurrentSignal |
| RevenueAcceleration | +5.2% | 67.5% | 3.51 | **2.10%** | SignalMomentum |
| PTRaiseRatio30D | +6.7% | 76.3% | 5.11 | **1.93%** | SignalMomentum |
| UpsideImprovement | +13.3% | 62.5% | 8.31 | **1.93%** | SignalMomentum |
| RevenueSurpriseAccel | +10.0% | 72.5% | 7.25 | **1.92%** | CurrentSignal |
| InvestorHolding | +8.2% | 67.5% | 5.54 | **1.92%** | CurrentSignal |

---

## Zero-Weighted Signals (25 total)

All preserved in code for future re-testing. Zero-weight signals are excluded from the scoring calculation and **hidden in the frontend** (pillar-radar and dimension-bars filter out `weight === 0`).

### Per-share absolute values (proxy stock price, not quality)
- RevenuePerShare, NetIncomePerShare, ShareholdersEquityPerShare, TangibleBookPerShare
- OperatingCfPerShare, FreeCashFlowPerShare

### Confirmed negative alpha
- InterestCoverage (−6.7%), PTConvergence (−8.6%), PeAttractiveness (−4.4%)
- SmartScore (−4.2%), SmartScoreDelta (−2.0%), ZacksRankDelta (−4.2%)
- EpsBeatRate4Q (−2.9%), EpsGrowthYoYLatest (−3.0%), EpsGrowthAcceleration (−2.2%)
- OperatingProfitMargin (−2.5%), ReturnOnTangibleAssets (−2.4%)
- AssetTurnover (−3.7%), InventoryTurnover (−3.1%), FcfOcfRatio (−2.7%), SbcToRevenue (−4.1%)
- BuybackMagnitude (−3.2%), BuybackSupport (−1.8%), BloggerQualityWeighted (−3.0%)
- NewsSentimentDelta (−2.0%), CoverageBreadth (−2.8%), DebtRisk (−2.7%), RoeQuality (−2.4%)

### Insider signals (contrarian trap in this universe/timeframe)
- NetBuySellRatio3M, InformativeBuyRatio, BuyDollarMagnitude
- RecentInsiderBuy30D, InsiderBuyersCount90D, InvestorScore

---

## Sub-Pillar Gems Uncovered by Sibling Removal

These sub-pillars were negative before redistribution but should flip positive:

| Sub-pillar | Before | Expected After | Key action |
|---|---|---|---|
| PriceTarget | −1.5% | ~+7% | Removed PTConvergence (−8.6%), AvgPTUpside (+10.8%) unmasked |
| Valuation | −1.8% | ~+6% | Removed PeAttractiveness (−4.4%), PegRatio (+9.4%) unmasked |
| CapitalEfficiency | −5.8% | ~+3% | Removed 6 destroyers, RdToRevenue (+4.7%) at 0.60 weight |
| InsiderPosition | −4.2% | ~+4% | Only InsiderConsensus90D (+4.4%) kept at 1.00 |
| ScoreMomentum | +1.9% | ~+7% | Removed ZacksRankDelta (−4.2%), AiScoreDelta (+8.0%) at 0.65 |

---

## Promising but Insufficient Data (watch list)

These signals showed explosive 14d returns on only 1 week of data:

| Signal | 14d Mean | 14d HR | Sub-pillar |
|---|---|---|---|
| PriceVsSma20 | +41.9% | 75% | TechnicalPosition |
| PriceMomentum (composite) | +41.1% | 90% | PriceMomentum |
| RangePosition52W | +38.4% | 90% | MarketPosition |
| FiftyTwoWeekRangePosition | +27.4% | 90% | TechnicalPosition |
| PriceVsSma50 | +27.3% | 60% | TechnicalPosition |
| VolumeVsAverage | +24.5% | 70% | TechnicalPosition |
| PriceVsSma200 | +18.1% | 70% | TechnicalPosition |
| PerfRanking | +17.1% | 80% | MomentumRanking |

---

## Missed Signals — Unused Data Sources

### EdgarMetrics (completely unused in v2 engine)

The `EdgarMetrics` record on `StockAnalysisData` contains 18 pre-computed fields from SEC EDGAR filings that are **not consumed by any signal**.

**Overlap analysis:** Of 18 fields, 7 duplicate existing signals (OcfNiRatio ≈ IncomeQuality, RdToRevenue already wired from TipRanks, InterestCoverage already zero-weighted, EpsYoYGrowthLatest ≈ TipRanks estimates, RevenueCagr3Y overlaps 5Y, EpsCagr3Y overlaps 5Y, DebtTrend partially overlaps DebtRisk). **12 are genuinely new signals** measuring different things (trend vs level, multi-year vs single-quarter, filed vs estimated):

| EdgarMetrics field | Natural home | What it measures vs existing signals |
|---|---|---|
| **PiotroskiScore** | RP.QualityRanking | Fundamentals-based quality checklist (0–9). Existing QualityRanking has only price-based signals (RsRating, PerfRanking). **Different dimension.** |
| **EpsCurveSlope8Q** | F.Profitability or SM.EarningsMom | OLS slope of 8Q EPS trajectory. Existing EpsSurpriseTrend measures *surprise vs consensus*, not *absolute trajectory smoothness*. **Different angle.** |
| **EpsCurveR2** | F.Profitability | Trajectory confidence — gates EpsCurveSlope. No equivalent anywhere. **New.** |
| **GrossMarginTrend** | F.Profitability | 5Y gross margin OLS slope. OperatingProfitMargin (zero-weighted) was a *level*, not a *trend*. **New.** |
| **FcfMarginSlope8Q** | F.CapitalEfficiency | FCF margin trend. CapEff currently has only RdToRevenue after zeroing 6 destroyers. **Fills a gap.** |
| **RevenueCagr5Y** | F.RevenueStability | Filed multi-year compounding. RevenueGrowthLatest is single-quarter, RevenueAcceleration is QoQ delta. **Third lens.** |
| **EpsCagr5Y** | F.Profitability or CS.EarningsPower | Long-horizon filed EPS compounding vs TipRanks point-in-time estimates. **Complementary.** |
| **DilutionRate** | F.ShareholderReturns | Filed share count dilution. Replaces zero-weighted BuybackMagnitude/BuybackSupport. **Same home, better signal.** |
| **SbcAdjustedFcfMargin** | F.CapitalEfficiency | FCF after SBC deduction — more honest for tech. **New.** |
| **SgaToRevenueTrend** | F.Profitability | Operating leverage (cost scaling with revenue). Not covered anywhere. **New.** |
| **NetMarginSlope8Q** | F.Profitability | Quarterly margin expansion trend. **New.** |
| **RevenueGrowthAccel6Q** | SM.EarningsMomentum | 6Q revenue inflection detection. Existing RevenueAcceleration is QoQ only. **Complementary.** |

### Distribution: 9 of 12 land in Foundation

| Pillar | New signals | Impact |
|---|---|---|
| **Foundation** | 9 (EpsCurveSlope, R², GrossMarginTrend, FcfMarginSlope, RevenueCagr5Y, EpsCagr5Y, DilutionRate, SbcAdjustedFcfMargin, SgaToRevenueTrend, NetMarginSlope) | Currently weakest pillar at 0.10. If even half show positive alpha, Foundation could climb to 0.15–0.20. |
| **SignalMomentum** | 1 (RevenueGrowthAccel6Q) | Adds depth to EarningsMomentum |
| **RelativePositioning** | 1 (PiotroskiScore) | Adds fundamentals-based quality to QualityRanking |
| **CurrentSignal** | 0 | Already deepest pillar (13 proven signals) |

**Key insight:** Foundation's weakness may be partly a *data gap*, not an inherent problem. Most Foundation signals currently come from TipRanks point-in-time estimates. EDGAR trend signals (slopes, CAGRs, R²) measure something fundamentally different — multi-quarter trajectory from filed financials.

### ScoreVelocity (available but unused)

`ScoreVelocity` contains OLS-based 20-day score trend — designed for a ForwardMomentumScore leaf but never wired. Could be a powerful signal in SignalMomentum.ScoreMomentum once we have enough daily snapshots.

### Priority additions (highest expected alpha, data already available)

**STATUS: WIRED** — All 6 priority signals plus 6 additional EDGAR signals are now live in the engine at low weight (2–5% per signal). They need backtest validation before weight can be increased.

| Signal | Sub-pillar | Weight | Curve |
|---|---|---|---|
| EpsCurveSlope8Q × R² | Profitability | 0.03 | Sigmoid(slope, 0.02, 15) × R² confidence |
| GrossMarginTrend | Profitability | 0.03 | Sigmoid(gmt, 0, 30) |
| SgaToRevenueTrend | Profitability | 0.02 | InverseSigmoid(sga, 0, 20) |
| NetMarginSlope8Q | Profitability | 0.02 | Sigmoid(nms, 0, 25) |
| FcfMarginSlope8Q | CapitalEfficiency | 0.05 | Sigmoid(fms, 0, 25) |
| SbcAdjustedFcfMargin | CapitalEfficiency | 0.05 | Sigmoid(safm, 0.10, 8) |
| RevenueCagr5Y (3Y fallback) | RevenueStability | 0.05 | Sigmoid(cagr, 0.08, 8) |
| DilutionRate | ShareholderReturns | 0.05 | InverseSigmoid(dr, 0, 15) |
| PiotroskiScore | QualityRanking | 0.04 | LinearCurve(ps, 0, 9) |
| QuarterlyRoeTrend6Q | QualityRanking | 0.03 | Sigmoid(qt, 0, 20) |
| RevenueGrowthAccel6Q | EarningsMomentum | 0.04 | Sigmoid(rga, 0, 15) |

### Sub-Pillar Score Stretch

**Problem:** With ~179 signals across 32 sub-pillars, the law of large numbers compressed all weighted averages into a narrow 40–65 range. No stock could distinguish itself.

**Solution:** Non-linear power curve (`StretchScore`) applied per sub-pillar after `WeightedAverage`:
- Below 50: compressed via gamma=1.35 (mediocre scores pushed lower)
- Above 50: expanded via gamma=0.62 (strong scores amplified)

| Raw Sub-pillar | After Stretch | Effect |
|---|---|---|
| 40 | 33 | Mediocre pushed down |
| 45 | 42 | Slightly below midpoint |
| 50 | 50 | Anchor (unchanged) |
| 55 | 59 | Modest uplift |
| 60 | 68 | Clear separation starts |
| 65 | 76 | Strong performance visible |
| 70 | 83 | Excellent territory |
| 75 | 89 | Near-ceiling |

This expands the effective scoring range from ~45–62 to ~35–85, making top stocks score 70–85.

### Gem Boost (leaf-level, quadratic — replaces tier-based interpolation)

**REPLACED** the 3-tier interpolation with a continuous **quadratic function**: `boost = maxBoost × score²`. This gives near-zero boost for mediocre scores and accelerating boost for high scores — a score of 51 vs 74 now gets meaningfully different treatment.

Expanded from 10 → 18 leaves across 4 tiers:

| Tier | Leaf | MaxBoost | At 50 | At 75 | At 90 |
|---|---|---|---|---|---|
| 1 | Momentum12M | 40% | 10.0% | 22.5% | 32.4% |
| 1 | UpsideImprovement | 38% | 9.5% | 21.4% | 30.8% |
| 1 | RevenueSurpriseAccel | 36% | 9.0% | 20.3% | 29.2% |
| 2 | EpsSurpriseTrend | 34% | 8.5% | 19.1% | 27.5% |
| 2 | PTRaiseRatio30D | 32% | 8.0% | 18.0% | 25.9% |
| 2 | PutCallRatio | 30% | 7.5% | 16.9% | 24.3% |
| 2 | EpsSurpriseAcceleration | 30% | 7.5% | 16.9% | 24.3% |
| 3 | InvestorHolding | 28% | 7.0% | 15.8% | 22.7% |
| 3 | BeatStreak | 26% | 6.5% | 14.6% | 21.1% |
| 3 | FinraShortChange | 24% | 6.0% | 13.5% | 19.4% |
| 3 | PegRatio | 22% | 5.5% | 12.4% | 17.8% |
| 3 | Momentum6M | 22% | 5.5% | 12.4% | 17.8% |
| 4 | RSRating | 20% | 5.0% | 11.3% | 16.2% |
| 4 | SmartScoreDelta | 18% | 4.5% | 10.1% | 14.6% |
| 4 | EpsGrowthAcceleration | 16% | 4.0% | 9.0% | 13.0% |
| 4 | BuyRatioTrend | 16% | 4.0% | 9.0% | 13.0% |
| 4 | SellCountDecline | 14% | 3.5% | 7.9% | 11.3% |
| 4 | ShortVolumeRatioTrend | 14% | 3.5% | 7.9% | 11.3% |

Capped at 45% to prevent runaway. Combined with the stretch, gem signals scoring high now have strong discriminating power.

### Momentum Exhaustion Gate (post-peak trap fix)

**Critical finding:** Top-20 stocks were all post-peak — strong quarterly runs now declining. The engine rewarded "what happened" rather than "what's about to happen." Added Gate 6:

| Pattern | Penalty | Detection |
|---|---|---|
| Quarter >+20% AND Week <-5% | −10% | Early rollover |
| Half-year >+30% AND Month <-8% | −10% | Sustained giving back |
| Year >+40% AND Quarter <-10% | −10% | Major topping |
| 2+ patterns simultaneously | −18% | Strong post-peak |

Visible in narrative as "⚡ Momentum Exhaustion" with performance breakdown.

### Delta -7d fix

The score delta section on the command center was empty because `searchWindowDays: 4` was too narrow for weekly snapshots. Fixed to `searchWindowDays: 7` and `maxAgeDays` from `7+4=11` to `7+6=13` so Sunday comparisons can reach the previous Monday.

---

---

# Leaf-Level Quintile Backtest — Weight Redistribution v2

**Date:** 2026-05-16
**Data window:** 56 Mondays (2025-01-27 → 2026-02-16)
**Universe:** 4,008 stocks (filtered: excluded StockProviderAvailability.IsKnown=false)
**Snapshots:** 474,360 across 61 Mondays
**Method:** Quintile analysis — for each leaf × signal type (Level/Delta) × horizon (4w/8w/12w), sort all stocks into 5 quintiles by leaf score, measure mean excess return (vs SPY) per quintile. Key metrics: Q1−Q5 spread, monotonicity (% of quintile pairs in correct order), Q1 hit rate.
**Observations:** ~21M leaf data points (compact DataPoint accumulators, not materialized)
**Results:** 876 quintile results, written to `docs/BacktestResults/LeafAnalysis/`

## Why This Test Supersedes v1

The rolling backtest (v1) picks top-20 stocks per signal and measures their returns. This creates **selection bias**: InvestorCrowd "worked" because it selected NVDA/TSLA/AAPL mega-caps that happened to rally. The leaf quintile test measures the **full cross-section** — does higher score predict higher returns across ALL 4,008 stocks? This is statistically robust (220K+ observations per leaf) vs v1's 80 picks.

Where the two tests agree, confidence is very high. Where they disagree, the quintile test is authoritative.

## Key Findings — Where Tests Contradicted

### InvestorCrowd: Rolling 🟡 PROMISING → Quintile 🔴 CATASTROPHIC
- Rolling: +11.16% excess 30d (because top-20 = NVDA, TSLA, AAPL mega-caps in a rally)
- Quintile: All 4 leaves -15% to -31% inverse spreads across all horizons
- **Decision: Sub-pillar weight → 0.00.** The rolling result was mega-cap selection bias.

### RiskPosition: Rolling 🟡 PROMISING → Quintile 🔴 INVERSE
- BetaRisk: -27% 12w, 0% mono. VolatilityRisk: -23% 12w, 0% mono.
- High-beta/high-vol stocks massively outperformed in 2025-2026.
- **Decision: BetaRisk, VolatilityRisk → 0.00.** ShortRisk → 1.00 (only positive leaf).

### NewsSentiment: Rolling 🔴 WEAK → Quintile MIXED (star leaf hidden)
- MediaBullishRatio: +19% 4w, +33% 8w, 100% mono — #1 short-term signal
- NewsBuzzRatio: -20% delta — toxic, was dragging down entire sub-pillar
- **Decision: MediaBullishRatio 16→40%, NewsBuzzRatio 10→0%.** Sub-pillar weight 4→5%.

## Key Findings — Where Tests Reinforced

### MomentumRanking: Both 🟢 STRONG
- Momentum12M: +35.4% 12w spread, 100% mono, 73% Q1 hit rate — **single best leaf**
- Rolling: 🟢 STRONG, +11.73% excess 30d, 62.5% hit rate
- **Decision: Momentum12M 50→55%, sub-pillar 45→55% of RelativePositioning.**

### CapitalEfficiency: Both 🔴 WEAK
- ReceivablesTurnover: -23% 12w. RdToRevenue: -16% 12w. Both were carrying 90% of weight.
- Rolling: dead last (-6.60% excess 30d)
- **Decision: Both → 0.00. FcfMarginSlope8Q → 0.55, SbcAdjustedFcfMargin → 0.45.** Sub-pillar 10→5%.

### InsiderPosition level: Both 🔴 WEAK
- InsiderConsensus90D: -2.5% 12w. All other level leaves: noise.
- Rolling: -4.90% excess 30d
- **Decision: Keep sub-pillar at 2%.** Insider *delta* signals are positive (captured in SM.InsiderMomentum).

## New Discoveries (Quintile Only)

### SmartScore — Hidden Gem
- 100% monotonicity at 4w, 8w, AND 12w — the most reliable leaf in the engine
- +15.4% 12w spread, 61.8% Q1 hit rate
- Was at **zero weight** while all AI scores (which were weighted) scored -13.5%
- **Decision: SmartScore 0→55% of CompositeScores. All AI scores → 0.00.**

### Static Profitability Ratios — All Toxic
- GrossProfitMargin: -22% 12w. ROE: -18%. ROA: -19%. ROIC: -20%. FreeCashFlowYield: -17%.
- These are priced-in signals — high profitability = already expensive = lower future returns.
- **Decision: All static profitability ratios → 0.00.**

### EDGAR Trend Leaves — Strongest Delta Signals
- SgaToRevenueTrend: +18.1% 12w delta (100% mono) — #1 delta signal in engine
- GrossMarginTrend: +14.8% 12w delta (75% mono)
- FcfMarginSlope8Q: +14.3% 12w delta (75% mono)
- NetMarginSlope8Q: +13.7% 12w delta (75% mono)
- EpsCurveShape: +12.5% 12w delta (100% mono)
- **Decision: These 4+1 leaves go from 10% combined → 87% of Profitability.** Sub-pillar 30→35%.

### EarningsYield — Value Trap
- -12.2% 12w, 25% mono. High earnings yield = cheap for a reason.
- ForwardPeAttractiveness: -8.8% 12w, 0% mono.
- **Decision: Both → 0.00.** PegRatio (19.7% 12w) and EvToEbitda (6.6%) get the freed weight.

### MediaBullishRatio — Time Decay Signal
- Level: #1 at 4w (+19.1%), #1 at 8w (+32.7%), but 12w delta flips to -14.5%
- Bullish media predicts short-term momentum but mean-reverts long-term
- **Decision: High weight as level signal, gem boost added. Future: surface in stock narrative.**
- **TODO:** When MediaBullishRatio scores >80/100, add narrative line: "Strong bullish media sentiment — historically a powerful 4-8 week predictor. Note: tends to mean-revert after 12 weeks."

## ProfitabilityMomentum Delta Leaves — Deferred

The top 4 delta signals (SgaToRevenueTrend, GrossMarginTrend, FcfMarginSlope8Q, NetMarginSlope8Q) show +14-18% 12w spreads when measured as week-over-week changes in their scored values. Creating dedicated delta leaves would require passing prior `StockScoreHistory` breakdowns into the scoring engine (Option 1 — rejected: too much coupling) or computing raw-metric deltas in `EdgarMetrics` (Option 2 — not equivalent because sigmoid compression changes the delta distribution).

**Current approach:** Boost these leaves heavily as level signals (which already score +9-19% 12w level spreads). The level signal captures "is this company on an improving margin trajectory?" which is the same fundamental insight.

**Future investigation:** Run a targeted leaf backtest filtering to filing-week-only observations to understand whether the delta signal is concentrated on EDGAR filing dates. If so, a filing-event leaf could be more appropriate than a continuous delta mechanism.

## Complete Weight Change Summary

### Leaves set to zero (15 leaves)
GrossProfitMargin, EbitdaMargin, EbitMargin, ReturnOnEquity, ReturnOnAssets, ReturnOnInvestedCapital, ReturnOnCapitalEmployed, FreeCashFlowYield, ReceivablesTurnover, RdToRevenue, EarningsYield, ForwardPeAttractiveness, PriceToBook, NewsBuzzRatio, all 4 AI scores (AiScore, AiFinancialScore, AiTechnicalScore, AiValuationScore)

### Leaves significantly increased (10 leaves)
SmartScore (0→55%), EpsCurveShape (3→21%), GrossMarginTrend (3→21%), SgaToRevenueTrend (2→21%), NetMarginSlope8Q (2→24%), MediaBullishRatio (16→40%), PegRatio (30→50%), Momentum12M (50→55%), FcfMarginSlope8Q (5→55%), RevenueCagr5Y (5→25%)

### Sub-pillar weight changes
| Sub-pillar | Before | After | Direction |
|---|---|---|---|
| Foundation.Profitability | 0.30 | 0.35 | ↑ EDGAR trends |
| Foundation.CapitalEfficiency | 0.10 | 0.05 | ↓ Toxic leaves zeroed |
| Foundation.RevenueStability | 0.35 | 0.30 | ↓ Moderate trim |
| Foundation.ShareholderReturns | 0.10 | 0.15 | ↑ BuybackPresence, DivGrowth |
| CurrentSignal.CompositeScores | 0.03 | 0.08 | ↑ SmartScore 100% mono |
| CurrentSignal.InvestorCrowd | 0.05 | 0.00 | ✖ All leaves inverse |
| CurrentSignal.NewsSentiment | 0.04 | 0.05 | ↑ MediaBullishRatio |
| CurrentSignal.Valuation | 0.14 | 0.10 | ↓ EarningsYield toxic |
| CurrentSignal.EarningsPower | 0.25 | 0.27 | ↑ Freed from InvestorCrowd |
| CurrentSignal.TechnicalPosition | 0.10 | 0.11 | ↑ Small boost |
| SignalMomentum.EarningsMomentum | 0.16 | 0.20 | ↑ RevenueGrowthAccel6Q |
| SignalMomentum.InsiderMomentum | 0.03 | 0.05 | ↑ Delta signals positive |
| SignalMomentum.InstitutionalMomentum | 0.04 | 0.05 | ↑ ShareAccumAccel |
| SignalMomentum.ValuationMomentum | 0.09 | 0.04 | ↓ Not validated |
| RelativePositioning.MomentumRanking | 0.45 | 0.55 | ↑ Best sub-pillar |
| RelativePositioning.RiskPosition | 0.20 | 0.10 | ↓ Beta/Vol toxic |

### Gem Boost changes
- **Removed:** InvestorHolding (leaf zeroed)
- **Added:** SmartScore (0.35, Tier 1), MediaBullishRatio (0.30, Tier 2), EpsCurveShape (0.22, Tier 3), GrossMarginTrend (0.20, Tier 4), NetMarginSlope8Q (0.20, Tier 4)

## Next Steps

1. **Re-run rolling backtest** — validate that v2 weights improve overall grades
2. **Re-run leaf backtest** — verify no regressions from weight changes
3. **ProfitabilityMomentum investigation** — filing-week-only leaf backtest to understand delta signal timing
4. **MediaBullishRatio narrative** — surface time-decay insight in stock detail page
5. **Monitor at 16+ weeks** — enough data for statistical significance on new weight distribution
