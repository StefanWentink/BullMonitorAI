# E-1: Current Engine Audit — Mapping to v2 Pillar Structure

## Summary

The current scoring system has **three parallel engines** running simultaneously:

| Engine | File | Purpose |
|--------|------|---------|
| **Legacy** | `StockScoringEngine.cs` | 8 dimensions + Overall + Income (excluded). Geometric mean aggregation. |
| **Factor Ring** | `FactorRingEngine.cs` | 4 pillars + 4 bridges + ForwardMomentumScore + ConvictionScore. |
| **Four-Pillar** | `FourPillarEngine.cs` | Foundation/Trajectory/Timing/Environment → multiplicative ConvictionScore. |

The Factor Ring and Four-Pillar engines already represent partial implementations of the v2 architecture concepts. The v2 redesign should consolidate all three into the single 4-pillar structure defined in `EPIC.md`.

---

## Current Legacy Engine: Dimension → v2 Pillar Mapping

### AnalystConviction (3 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| ConsensusLabel | 0.30 | Current Signal | Analyst Consensus | Static consensus reading |
| AnalystRatio | 0.45 | Current Signal | Analyst Consensus | Asymmetric buy/hold/sell formula |
| ConsensusDrift | 0.25 | Signal Momentum | Analyst Momentum | 90-day buy-ratio trend → pure momentum signal |

### Momentum (6 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| RsRating | configurable | Current Signal | Price Strength | 12M relative percentile |
| TrendAlignment | 0.45 | Current Signal | Price Strength | SMA position + golden cross |
| TechnicalScore | 0.20 | Current Signal | Price Strength | TipRanks composite |
| Momentum12M | 0.25 | Current Signal | Price Strength | Overlaps with RsRating — dedup candidate |
| SmartMoneyFlow | 0.20 | Signal Momentum | Institutional Momentum | 7d/30d investor flow changes |
| IndicatorConsensus | 0.20 | Current Signal | Price Strength | Technical breadth |

### Fundamental (8 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| PeRatio | 0.25 | Foundation | Valuation | Static valuation |
| PegRatio | 0.20 | Foundation | Valuation | Growth-adjusted value |
| PriceToBook | 0.05 | Foundation | Valuation | Asset-based |
| PriceToSales | 0.10 | Foundation | Valuation | Revenue-based |
| ReturnOnEquity | 0.20 | Foundation | Profitability | Quality metric |
| TipRanksFundamental | 0.05 | Foundation | Composite Quality | Black-box score |
| PriceFCF | 0.10 | Foundation | Valuation | Cash-flow-based |
| QualityMargins | 0.15 | Foundation | Profitability | Net margin + gross margin + ROA |

### Growth (6 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| ZacksRevisionMomentum | 0.15 | Signal Momentum | Estimate Momentum | Zacks rank = revision signal |
| EpsGrowth | 0.22 | Current Signal | Earnings Power | Forward estimate ratio |
| EpsGrowthAcceleration | 0.15 | Signal Momentum | Earnings Acceleration | OLS slope of YoY EPS growth |
| RevenueGrowth | 0.18 | Current Signal | Earnings Power | YoY revenue growth |
| AnalystUpside | 0.20 | Current Signal | Analyst Consensus | Upside %, PT-purity-adjusted |
| EpsSurprise | 0.10 | Current Signal | Earnings Power | Latest beat magnitude |

### Sentiment (4 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| SmartScore | 0.35 | Current Signal | Composite Signal | TipRanks proprietary blend |
| NewsSentiment | 0.25 | Current Signal | Crowd Sentiment | Buzz-amplified news |
| BloggerSignal | 0.20 | Current Signal | Crowd Sentiment | Positive ratio × count confidence |
| InvestorActivity | 0.20 | Current Signal | Crowd Sentiment | Retail investor score |

### InsiderActivity (4 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| RecencyFlow | 0.30 | Signal Momentum | Insider Momentum | 45d halflife recency-weighted flow |
| NetBuyerRatio | 0.30 | Current Signal | Institutional Conviction | Share-weighted log-ratio |
| ClusterSignal | 0.25 | Current Signal | Institutional Conviction | Independent buyer count |
| InsiderSizeSignal | 0.15 | Current Signal | Institutional Conviction | Net value / market cap |

### ShortPressure (4 leaves)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| ShortInterestLevel | 0.40 | Current Signal | Short Side | Inverted SI % or SVR5 proxy |
| ShortVolumeTrend | 0.30 | Signal Momentum | Short Momentum | SVR5−SVR20 (covering = bullish) |
| ShortInterestTrend | 0.20 | Signal Momentum | Short Momentum | SI delta between snapshots |
| DaysToCover | 0.10 | Current Signal | Short Side | FINRA DTC |

### Execution (8 leaves, excluded from Overall)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| EpsBeatStreak | 0.25 | Current Signal | Earnings Power | Consecutive beat count |
| RevenueBeatStreak | 0.10 | Current Signal | Earnings Power | Consecutive revenue beats |
| RevenueSurpriseAccel | 0.05 | Signal Momentum | Earnings Acceleration | OLS slope revenue surprises |
| PtRevisionVelocity | 0.18 | Signal Momentum | Estimate Momentum | 90d quality-weighted PT changes |
| PtRevisionBurst | 0.15 | Signal Momentum | Estimate Momentum | 14d post-earnings burst |
| EpsSurpriseAcceleration | 0.15 | Signal Momentum | Earnings Acceleration | OLS slope EPS surprises |
| HedgeFundAccumulation | 0.08 | Signal Momentum | Institutional Momentum | 13F quarterly trend |
| OptionsSentiment | 0.04 | Signal Momentum | Institutional Momentum | Put/call ratio trend |

### Income (3 leaves, excluded from Overall)
| Leaf | Weight | v2 Pillar | v2 Subpillar | Notes |
|------|--------|-----------|--------------|-------|
| DividendYield | 0.50 | Foundation | Income Quality | Yield curve |
| Stability | 0.30 | Foundation | Income Quality | Zacks rank + inverse volatility |
| PayoutSustainability | 0.20 | Foundation | Income Quality | Payout ratio curve |

---

## Current Factor Ring Engine: Mapping to v2

### MomentumPillar (6 leaves)
| Leaf | Weight | v2 Pillar | Notes |
|------|--------|-----------|-------|
| RsRating | 0.30 | Current Signal / Price Strength | Same as legacy |
| SmaAlignment | 0.30 | Current Signal / Price Strength | Finviz-sourced |
| Rsi | 0.15 | Current Signal / Price Strength | RSI(14) sweet zone |
| MultiFrameReturn | 0.15 | Current Signal / Price Strength | 1M/3M/6M blend |
| ShortVolumeTrend | 0.05 | Signal Momentum / Short Momentum | SVR5−SVR20 |
| RelativeVolume | 0.05 | Relative Positioning / Volume | CAN SLIM breakout |

### ConvictionPillar (8 leaves)
| Leaf | Weight | v2 Pillar | Notes |
|------|--------|-----------|-------|
| ConsensusLabel | 0.15 | Current Signal | Same as legacy |
| AnalystRatio | 0.22 | Current Signal | Same formula |
| BestAnalystRatio | 0.15 | Current Signal | Top-ranked analysts only (NEW — not in legacy) |
| InsiderActivity | 0.12 | Current Signal | Reuses legacy InsiderActivityDimension |
| HedgeFundAccumulation | 0.12 | Signal Momentum | Same computation |
| ShortInterest | 0.08 | Current Signal | Inverted SI level |
| InstitutionalOwnership | 0.08 | Current Signal | O'Neil sweet spot |
| NewsSentiment | 0.08 | Current Signal | Same |

### GrowthPillar (6 leaves)
| Leaf | Weight | v2 Pillar | Notes |
|------|--------|-----------|-------|
| EpsBeatStreak | 0.20 | Current Signal | Same |
| RevenueBeatStreak | 0.10 | Current Signal | Same |
| EpsGrowthAcceleration | 0.20 | Signal Momentum | Same |
| RevenueCagr5Y | 0.20 | Foundation | EDGAR-sourced (NEW) |
| EpsCagr5Y | 0.15 | Foundation | EDGAR-sourced (NEW) |
| EpsSurprise | 0.15 | Current Signal | Same |

### QualityPillar (10 leaves)
| Leaf | Weight | v2 Pillar | Notes |
|------|--------|-----------|-------|
| GrossMargin | 0.14 | Foundation / Profitability | EDGAR-sourced |
| NetMargin | 0.11 | Foundation / Profitability | EDGAR-sourced |
| ReturnOnEquity | 0.14 | Foundation / Profitability | EDGAR TTM |
| FcfMargin | 0.14 | Foundation / Profitability | EDGAR FCF/revenue |
| DebtTrend | 0.10 | Foundation / Balance Sheet | YoY net debt change |
| CurrentRatio | 0.08 | Foundation / Balance Sheet | Finviz current ratio |
| GrossMarginTrend | 0.06 | Signal Momentum / Quality Momentum | 5Y OLS slope |
| InterestCoverage | 0.05 | Foundation / Balance Sheet | Fortress/distress |
| SgaLeverage | 0.08 | Signal Momentum / Quality Momentum | Operating leverage trend |
| NetMarginTrend | 0.10 | Signal Momentum / Quality Momentum | 8Q margin slope |

### Bridges (4 dimensions)
| Bridge | Connects | v2 Pillar | Key signals |
|--------|----------|-----------|-------------|
| SmartMoney | M↔C | Signal Momentum / Institutional | InvestorFlow, ConsensusDrift, Options, SmartScore |
| EstimateEngine | C↔G | Signal Momentum / Estimates | PtRevisionVelocity, PtRevisionBurst, ZacksRank, Surprise Accel |
| CompoundingQuality | G↔Q | Foundation + Signal Momentum | RevenueCagr, EpsCagr, GrossMarginExpansion, RoicTrend |
| ValueCatalyst | Q↔M | Current Signal | PeRatio, PegRatio, PriceFCF, EarningsYield |

---

## Current Four-Pillar Engine: Mapping to v2

| Pillar | Sub-pillars | v2 Mapping |
|--------|------------|------------|
| **Foundation** | Profitability, Financial Health, Competitive Position, Quarterly Momentum | → v2 Foundation (quarters-scale data) |
| **Trajectory** | Estimate Revisions, Earnings Proof, Institutional Recognition, Smart Money Positioning | → v2 Signal Momentum (days-weeks trajectory) |
| **Timing** | Fresh Catalysts, Sentiment Shift, Price Lag Detection, Technical Confirmation | → v2 Current Signal + Conviction Gate (unpriced catalyst detection) |
| **Environment** | Trend Health, Volume Dynamics, Risk Level | → v2 Relative Positioning (market structure) |

The Four-Pillar engine's `ConvictionScore = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor` is conceptually closest to the v2 Conviction Gate.

---

## Additional Mechanisms

| Mechanism | Engine | v2 Mapping |
|-----------|--------|------------|
| EarningsRisk penalty | Legacy | → Conviction Gate modifier |
| PT Purity discount | Legacy | → Signal Momentum / Estimate quality filter |
| Short interest cap | Legacy | → Conviction Gate cap |
| InvestmentProfile classification | Legacy + Ring | → Derived output (post-scoring) |
| SellAnalysis (11 conditions) | Legacy | → Risk Layer / Conviction Gate blockers |
| StockInsights | Legacy | → UI presentation layer (keep as-is) |
| ProfileScores (Compounder/Catalyst/Momentum) | Legacy | → Derived composites from v2 pillars |
| CoherenceBridge | Ring | → Conviction Gate coherence multiplier |
| ConvictionModifiers | Ring | → Conviction Gate episodic modifiers |
| ForwardMomentumScore | Ring | → v2 Signal Momentum composite |
| StretchOverallScore | Legacy | → v2 calibration function |

---

## Key Observations for v2 Implementation

### 1. Signal Deduplication Required
- **RsRating** appears in both Legacy Momentum AND Ring MomentumPillar
- **Momentum12M** overlaps with RsRating (same underlying signal)
- **HedgeFundAccumulation** appears in Legacy Execution, Ring Conviction, AND SmartMoney bridge
- **ConsensusLabel/AnalystRatio** duplicated between Legacy and Ring

### 2. Pillar Boundary Violations in Current Architecture
- Legacy Growth mixes **static signals** (EpsGrowth, RevenueGrowth) with **momentum signals** (ZacksRevisionMomentum, EpsGrowthAcceleration)
- Legacy Momentum mixes **price signals** (RS, SMA) with **flow signals** (SmartMoneyFlow)
- Ring QualityPillar mixes **static quality** (GrossMargin, ROE) with **quality trends** (GrossMarginTrend, NetMarginTrend, SgaLeverage)

### 3. v2 Architectural Improvements
- Clean separation: **static measurement** (Current Signal) vs **rate-of-change** (Signal Momentum)
- Foundation uses only slow-moving quarterly data (EDGAR, fundamentals)
- Relative Positioning is entirely new — sector rank, RS percentile, volume context
- Conviction Gate replaces ad-hoc penalties/caps with a single coherent gating mechanism

### 4. Reusable Computations (keep as-is in v2)
- `WeightedDimensionScore` with coverage penalty
- `GeometricMeanDimensionScore` for Overall aggregation
- `AsymmetricBuyRatio` formula
- `ComputeEpsBeatStreak` / `ComputeRevenueBeatStreak`
- `ComputePtRevisionScoreWithWindow` (quality-weighted with time decay)
- `ComputeHedgeFundScore` (recency-weighted quarterly trend)
- `ComputeOptionsSentimentScore` (trend-aware P/C)
- `ComputeInsiderActivityDimension` (4-leaf composite)
- `ComputeSellAnalysis` (11 independent conditions)
- All `ScoringCurves.*` normalization functions

### 5. New v2 Signals Not Yet Implemented
- Sector-relative RS (vs sector peers, not just universe)
- Sector momentum (is the sector itself leading?)
- Estimate revision breadth (% of analysts revising up)
- Volume profile scoring (accumulation/distribution days)
- Multi-timeframe RSI alignment
- Institutional 13F position sizing changes
- EDGAR quarterly earnings surprise vs filed (not estimate)

---

## Leaf Count Summary

| Engine | Unique Leaves | Shared Leaves | Total |
|--------|--------------|---------------|-------|
| Legacy | ~15 unique | ~31 shared with Ring | 46 |
| Factor Ring | ~12 unique | ~20 from Legacy | 32 |
| Four-Pillar | 0 unique (reuses Ring) | All from Ring | ~16 sub-pillars |
| **v2 Target** | 265 (from LEAF-SPECIFICATION.md) | — | 265 |

The gap from current (~50 unique leaves) to v2 (265 leaves) is primarily:
- Signal Momentum variants of every Current Signal leaf (~80 new)
- Relative Positioning sector/peer signals (~40 new)
- Foundation EDGAR-derived signals (~30 new)
- Conviction Gate derived signals (~20 new)
- Expanded variants and timeframe splits (~45 new)

---

## Next Step: E-2 — Momentum Primitives

With the audit complete, E-2 should implement the core **momentum computation primitives** that underpin the Signal Momentum pillar:
1. `SignalDelta(current, previous)` — raw change
2. `SignalVelocity(history, windowDays)` — OLS slope over window
3. `SignalAcceleration(history, windowDays)` — second derivative
4. `ZScore(value, mean, stddev)` — standard deviation distance
5. `PercentileRank(value, distribution)` — relative position

These primitives are needed by ~80% of Signal Momentum leaves and should be built first.
