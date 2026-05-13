# Scoring Engine Improvement Opportunities -- From Time-Series Data

> **Status:** Draft -- pointers only, not ready for implementation
> **Depends on:** [TIMESERIES-EXPANSION-BACKLOG.md](TIMESERIES-EXPANSION-BACKLOG.md)
> **Context:** How new/expanded time-series data can improve scoring leaves, replace snapshot-dependent signals, and add new signals.

---

## SmartScore 1-10 Time-Series

**Does not exist in the API.** Searched all 27 tabs x 3 symbols. SmartScore is always `{ "update": "...", "value": 7 }` -- point-in-time only. No history array anywhere.

SmartScore history can only be built from our own daily snapshots (`TipRanksRating.SmartScore`). The `SmartScoreChange` and `SmartScoreLevel` leaves already do this. Cannot be improved from API side.

---

## Current Scoring Architecture (Reference)

### 4 Pillars + 4 Bridges + Coherence

| Component | Leaves | Primary data sources |
|---|---|---|
| **Momentum Pillar** | RsRating, PriceVsMa50, PriceVsMa200, RelativeVolume, DistributionDayCount | StockPrice, FinvizSnapshot |
| **Conviction Pillar** | ZacksRankImprovement, PtRevisionBurst14D, ConsensusDrift90D, TechnicalBreakout, ScoreVelocity20D, InvestorFlowAcceleration, SmartScoreChange, NewsSentiment, BloggerSentiment, SmartScoreLevel | TipRanksRating (snapshot), TipRanksAnalystRating, TipRanksConsensusSnapshot, FinvizSnapshot, StockScoreHistory |
| **Growth Pillar** | EpsBeatStreak, RevenueBeatStreak, EpsGrowthAcceleration, RevenueCagr5Y, EpsCagr5Y, EpsSurprise | TipRanksEarningsRecord, **EdgarMetrics** |
| **Quality Pillar** | GrossMargin, NetMargin, ReturnOnEquity, FcfMargin, DebtTrend, CurrentRatio, GrossMarginTrend, InterestCoverage, SgaLeverage, NetMarginTrend | **EdgarMetrics**, FinvizSnapshot |
| **SmartMoney Bridge** (M-C) | HedgeFundTrend, InsiderBuySellRatio, OptionsSkew | TipRanksHedgeFundActivity, TipRanksInsiderTransaction, TipRanksOptionsActivity |
| **EstimateEngine Bridge** (C-G) | EpsSurpriseAccel, RevenueSurpriseAccel, EpsDispersion | TipRanksEarningsRecord |
| **CompoundingQuality Bridge** (G-Q) | PegRatio, EarningsQuality, FcfTrend, SbcAdjustedFcfMargin, DilutionRate, RevenueAcceleration, RoeTrend, RdIntensity | **EdgarMetrics**, TipRanksRating (PEG) |
| **ValueCatalyst Bridge** (Q-M) | PeRatio, 52WHighProximity, FundamentalScore, PiotroskiSignal | **EdgarMetrics**, FinvizSnapshot, TipRanksRating |

---

## 1. Replace EDGAR-Computed Metrics With TipRanks Quarterly Ratios

**This is the biggest opportunity.** EdgarMetrics requires fetching raw XBRL facts, computing ratios, handling varying GAAP concepts. TipRanks `stock-financials` provides **83 pre-computed standardized ratios per quarter, 9.5 years**.

### Direct replacements (same metric, better source):

| EdgarMetrics field | TipRanks quarterly ratio | Advantage |
|---|---|---|
| `GrossMarginLatest` | `grossProfitMargin` (quarterly) | **Quarterly** vs annual; more timely |
| `NetMarginLatest` | `netProfitMargin` (quarterly) | Quarterly, standardized |
| `RoeTtm` | `returnOnEquity` (quarterly) | Pre-computed, no XBRL parsing |
| `FcfMarginLatest` | derivable from CF fields | Pre-computed |
| `OcfNiRatio` (earnings quality) | `incomeQuality` (quarterly) | **Exact match** |
| `InterestCoverage` | `interestCoverageRatio` (quarterly) | Pre-computed |
| `SgaToRevenueTrend` | derivable from `sgaToRevenue` quarterly | **39 quarterly points** vs 5 annual |
| `RevenueCagr5Y/3Y` | derivable from IS `totalRevenue` (39Q) | More granular |
| `EpsCagr5Y/3Y` | derivable from IS `epsDiluted` (39Q) | More granular |

### New metrics unlocked (NOT available from EDGAR today):

| TipRanks ratio | Scoring use |
|---|---|
| `returnOnInvestedCapital` | **Quality pillar** -- gold standard capital efficiency, better than ROE |
| `cashConversionCycle` | **Quality pillar** -- working capital efficiency |
| `freeCashFlowYield` | **ValueCatalyst bridge** -- complement/replace PEG |
| `priceToFreeCashFlowRatio` | **ValueCatalyst bridge** -- better than P/E for capex-heavy |
| `enterpriseValueMultiple` | **ValueCatalyst bridge** -- capital-structure-neutral valuation |
| `receivablesTurnover` / `inventoryTurnover` | **Quality pillar** -- revenue quality |
| `operatingCashFlowPerShare` / `freeCashFlowPerShare` | **CompoundingQuality** -- dilution-adjusted |

### Trend computation upgrade:

| Current (EDGAR) | With TipRanks financials |
|---|---|
| `GrossMarginTrend` -- 5Y annual OLS (5 points) | 39 quarterly points, catches inflections sooner |
| `NetMarginSlope8Q` -- EDGAR quarterly (often sparse) | Complete quarterly data, no gaps |
| `FcfMarginSlope8Q` -- EDGAR quarterly | Complete quarterly FCF margin |
| `RevenueGrowthAcceleration6Q` -- EDGAR quarterly | Complete quarterly revenue |

**Action:** Create `TipRanksQuarterlyMetrics` service (like `EdgarMetricsService`) from B-04 data. Score engine consumes TipRanks preferred, EDGAR fallback.

---

## 2. New Scoring Leaves From New Data

### From B-01: Buybacks (TipRanksBuyback, 12+ years)

| Leaf | Formula | Where |
|---|---|---|
| **BuybackAcceleration** | 4Q trailing avg vs prior 4Q avg | CompoundingQuality bridge |
| **BuybackYield** | Annual buyback / market cap | ValueCatalyst bridge |

Buyback acceleration + insider buys = management alignment composite. 12+ years enables backtest.

### From B-02: Bloggers (TipRanksBloggerPost)

| Leaf | Formula | Where |
|---|---|---|
| **BloggerBurstPositive14D** | Quality-weighted buy posts in 14d / avg monthly rate | Conviction pillar |

**Replaces** snapshot `BloggerSentiment` (weight 0.06). Individual posts enable quality-weighting by blogger rank/successRate + recency weighting + burst detection. Strictly better than current aggregate snapshot.

### From B-03: Media Coverage (TipRanksMediaCoverage, ~5 months)

| Leaf | Formula | Where |
|---|---|---|
| **MediaCoverageSentimentShift** | Buy ratio OLS slope over 12 weeks | Conviction pillar |
| **MediaCoverageIntensity** | Total articles/week trend | Conviction pillar |

**Replaces** snapshot `NewsSentiment` (weight 0.10). Weekly B/H/S gives 5 months of directional trend vs point-in-time score. Stock going 10%->40% buy ratio over 8 weeks is a massive signal.

### From A-01: StrongBuy/StrongSell in consensus

| Leaf | Formula | Where |
|---|---|---|
| **StrongBuyVelocity** | StrongBuy count growth rate over 6 months | Conviction pillar |
| **ConvictionConcentration** | StrongBuy / (Buy + StrongBuy) ratio trend | Conviction pillar |

MSFT has 21 strongBuy out of 53 buy (40% concentration). Rising concentration = analysts becoming MORE convicted. Currently dropped at every layer.

### From A-02: Insider informative breakdown

| Leaf | Formula | Where |
|---|---|---|
| **InformativeBuyBurst** | Informative buy count/amount in 3M vs historical avg | SmartMoney bridge |

Current `InsiderBuySellRatio` doesn't distinguish informative from uninformative. CEO selling vested options != CFO buying open market.

### From A-04: KPIs (segment metrics, 9 years)

| Leaf | Formula | Where |
|---|---|---|
| **SegmentGrowthAcceleration** | OLS slope of largest revenue segment growth | Growth pillar |

Company-specific -- MSFT cloud revenue acceleration catches inflections 2-3Q before total revenue moves.

---

## 3. Snapshot-Dependent Signals That Can Be Replaced

| Current signal | Source (snapshot, since Apr/May 2026) | Replace with | Source (time-series) | History gain |
|---|---|---|---|---|
| `BloggerSentiment` | TipRanksRating aggregate | `BloggerBurstPositive14D` | TipRanksBloggerPost (B-02) | ~12 months vs 2 months |
| `NewsSentiment` | TipRanksRating score 0-1 | `MediaCoverageSentimentShift` | TipRanksMediaCoverage (B-03) | 5 months vs 2 months |
| `ConsensusDrift90D` | TipRanksConsensusSnapshot B/H/S | Same + StrongBuy/StrongSell | A-01 fix | Same depth, richer signal |
| Quality pillar (10 leaves) | EdgarMetrics (from XBRL) | Pre-computed quarterly ratios | TipRanksQuarterlyFinancials (B-04) | Same depth, better coverage |
| CompoundingQuality bridge (8 leaves) | EdgarMetrics | Pre-computed quarterly ratios | TipRanksQuarterlyFinancials (B-04) | Same depth, better coverage |

**Cannot replace** (must keep accumulating snapshots):
- `SmartScoreChange` / `SmartScoreLevel` -- no API history
- `InvestorFlowAcceleration` -- no investor flow time-series
- `FundamentalScore` -- proprietary TipRanks score, point-in-time only
- `PeRatio` (daily) -- quarterly ratios too stale for daily P/E

---

## 4. Backtest Depth Unlocked

| Data source | History available on first sync | What can be backtested |
|---|---|---|
| Buybacks (B-01) | **12+ years** (2014-2026) | BuybackAcceleration, BuybackYield |
| Quarterly financials (B-04) | **9.5 years** (2017-2026) | Entire Quality pillar, CompoundingQuality bridge |
| Earnings records (existing) | **8 years** (2018-2026) | Growth pillar, EstimateEngine bridge |
| Dividends (existing) | **17+ years** | Dividend growth strategy |
| HedgeFund holding (existing) | **2+ years** | Institutional accumulation signal |
| Blogger posts (B-02) | ~12 months | Burst detection validation |
| Media coverage (B-03) | ~5 months | Need accumulation for longer backtest |
| Consensus monthly (existing) | 13 months | Drift/velocity validation |

**Key:** B-01 + B-04 give the deepest foundation. Quality + Growth pillars can be backtested against actual forward returns for 2017-2026.

---

## 5. Implementation Priority for Scoring Impact

| # | What | Backlog ref | Scoring impact |
|---|---|---|---|
| **1** | Fix StrongBuy/StrongSell | A-01 | Enriches ConsensusDrift + new StrongBuyVelocity leaf |
| **2** | Quarterly financial ratios | B-04 | **Replaces/upgrades 18+ leaves** across Quality + CompoundingQuality + ValueCatalyst |
| **3** | Buybacks | B-01 | New BuybackAcceleration + BuybackYield leaves, 12Y backtest |
| **4** | MediaCoverage weekly B/H/S | B-03 | Replaces snapshot NewsSentiment with 5-month trend |
| **5** | Blogger individual posts | B-02 | Replaces snapshot BloggerSentiment with quality-weighted burst |
| **6** | Informative insider breakdown | A-02 | Enhances InsiderBuySellRatio in SmartMoney bridge |
| **7** | KPIs (segment metrics) | A-04 | New SegmentGrowthAcceleration leaf (company-specific) |
