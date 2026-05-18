---
name: scoring-engine
description: >-
  Factor Ring spec — 4 pillars, 4 bridges, leaf definitions, curves, EdgarMetrics, research backing
---

# Scoring Engine — Factor Ring Specification

## When to read this file
Read before any work in:
- `BullMonitor.Data.Analysis` (engine, curves, dimensions)
- `StockAnalysisData` extensions
- `StockAnalysisOptions` weight changes
- Any new `ScoringCurves` method

Also read:
- **`forward-momentum.md`** — ForwardMomentumScore spec
- **`BACKTEST-FINDINGS.md`** — empirical weight redistribution v1 (rolling backtest) + v2 (leaf quintile backtest, 2026-05-16)

---

## Two-Score Philosophy

The engine produces **two independent scores** from the same underlying data:

### `OverallRingScore` (0–100)
"How good is this stock cross-sectionally right now?"
Computed by the Factor Ring (4 pillars + 4 bridges).
Used for: stock detail view, ranking table, Q2 thesis tracking.

### `ForwardMomentumScore` (0–100)
"Which stocks are developing into the biggest winners over the next 2–12 weeks?"
Computed by the ForwardMomentum composite (7 change-signal leaves).
Full spec in `forward-momentum.md`.
Used for: ConvictionPick ordering, Q1 answer.

### `ConvictionScore` (0–100) — the Q1 answer
```
ConvictionScore = (OverallRingScore × 0.40) + (ForwardMomentumScore × 0.60)
```
The 60/40 weighting toward forward momentum is deliberate:
**You are not buying the best stock. You are buying the stock the market has not yet priced.**

Alpha lives in `OverallRingScore` 52–78 with strong `ForwardMomentumScore` ≥ 62.
A stock at ring 90 is already fully recognised and priced. No edge there.

---

## Research Backing Per Leaf

Each leaf must have empirical justification. Key papers referenced:

| Paper | Finding | Used in |
|---|---|---|
| Jegadeesh & Titman (1993) | 3–12 month price momentum earns significant abnormal returns | Momentum pillar (RS Rating, MultiFrameReturn) |
| Chan, Jegadeesh & Lakonishok (1996) | Earnings estimate revision momentum predicts returns | Growth pillar, Estimate Engine bridge, ForwardMomentum leaf 1 |
| Brav & Lehavy (2003) | PT revisions contain incremental return info beyond recommendations | Estimate Engine bridge, ForwardMomentum leaf 2 |
| Womack (1996) | Analyst recommendation changes predict short-term returns | Conviction pillar, Smart Money bridge, ForwardMomentum leaf 3 |
| O'Neil CAN SLIM (1988) | Stage-2 breakout near 52W high with volume = best entry | Value Catalyst bridge, ForwardMomentum leaf 4 |
| Sloan (1996) | Accruals anomaly: high accruals → underperformance | Compounding Quality bridge (EarningsQuality leaf) |
| Piotroski (2000) | 9-point balance sheet F-score predicts value stock returns | Value Catalyst bridge (PiotroskiSignal leaf) |
| Asquith, Pathak & Ritter (2005) | High short interest predicts underperformance | Conviction pillar (ShortInterest leaf, inverted) |
| Grinblatt & Titman (1989, 1993) | Institutional momentum (fund buying) predicts returns | Smart Money bridge, ForwardMomentum leaf 6 |
| Fama & French (2015) | Profitability (RMW) and investment (CMA) factors | Quality pillar (GrossMargin, FCFMargin, ROE) |
| Asness, Moskowitz & Pedersen (2013) | Factor convergence is disproportionately powerful | ConvictionScore convergence premium |

---

## Core Principle

**Null ≠ Zero.** Missing data reduces confidence; it does not penalise the stock.
`WeightedDimensionScore` re-normalises weights across available leaves automatically.
Every leaf returns `double?` — null means "data unavailable", never pass a hardcoded 0
to represent "no data".

---

## Architecture: The Ring

```
            MOMENTUM (P1)
           /               \
   [Smart Money]       [Value Catalyst]
        /                       \
CONVICTION (P2)             QUALITY (P4)
        \                       /
   [Estimate Engine]  [Compounding Quality]
           \               /
            GROWTH (P3)
```

**8 scored nodes. Each produces a `ScoreDimension` with `Score` (0–100) and `Coverage` (0–100%).**

### Overall score weighting

| Node | Type | Relative weight | ~% of overall |
|---|---|---|---|
| Momentum | Pillar | 2.0 | 15.4% |
| Smart Money | Bridge M↔C | 1.25 | 9.6% |
| Conviction | Pillar | 2.0 | 15.4% |
| Estimate Engine | Bridge C↔G | 1.25 | 9.6% |
| Growth | Pillar | 2.0 | 15.4% |
| Compounding Quality | Bridge G↔Q | 1.25 | 9.6% |
| Quality | Pillar | 2.0 | 15.4% |
| Value Catalyst | Bridge Q↔M | 1.25 | 9.6% |

Pillar + bridge + pillar cluster = 40.4%. Pillar share of cluster ≈ 38%. Bridge share ≈ 24%.

`Income` dimension is retained as a standalone non-scoring dimension for income investor view.

---

## ScoreDimension changes

Add `Coverage` (0–100 %) to `ScoreDimension`:

```csharp
public record ScoreDimension(
    string Key,
    string Label,
    string Description,
    int Order,
    double? Score,
    double Weight,
    IReadOnlyList<ScoreDimension>? Leaves = null,
    double Coverage = 100.0);  // NEW
```

Coverage computation:
```csharp
static double ComputeCoverage(ScoreDimension[] leaves) =>
    leaves.Length == 0 ? 0.0
    : leaves.Count(l => l.Score.HasValue) * 100.0 / leaves.Length;
```

---

## Data sources by node

| Node | Primary sources | Notes |
|---|---|---|
| Momentum | RS Rating, TipRanks technical, Finviz, FINRA SVR | RSI + multi-frame perf are new Finviz leaves |
| Smart Money | TipRanks investor flows, consensus history, options | SmartScore moved here from Sentiment |
| Conviction | TipRanks analyst/insider/hedge, FINRA+Finviz short, Finviz inst% | Short interest combined daily leaf |
| Estimate Engine | Zacks rank, TipRanks PT revisions, analyst upside | Pure analyst estimate momentum |
| Growth | Zacks EPS, TipRanks earnings history, EDGAR 5Y CAGR | EDGAR adds authoritative track record |
| Compounding Quality | TipRanks PEG, EDGAR OCF/NI, EDGAR FCF trend | Earnings quality signal is new |
| Quality | EDGAR filed margins/ROE/FCF/debt, Finviz current ratio | All authoritative filed numbers |
| Value Catalyst | P/E live, 52W position, TipRanks FundamentalScore, EDGAR Piotroski | Where value meets technical catalyst |

**FMP and Yahoo: removed from all scoring paths.**

---

## Pillar 1 — MOMENTUM

> "Is the price doing what strong stocks do?"

| Leaf key | Source | Signal | Curve |
|---|---|---|---|
| `RsRating` | Computed | 12M market-relative return percentile 1–100 | `(x-1)/99 → [0,1]` |
| `SmaAlignment` | TipRanks / Zacks | Price vs SMA-21/50/200 + golden cross + 52W breakout | Proportional pts/max_pts |
| `Rsi` | Finviz `Rsi14` | RSI(14): peak zone 40–65; overbought >75 = penalty | `ScoringCurves.Rsi` |
| `MultiFrameReturn` | Finviz `PerfMonth/Quarter/HalfYear` | Weighted return: 1M×50% + 3M×35% + 6M×15% | `ScoringCurves.Momentum12M` family |
| `ShortVolumeRatio` | FINRA `ShortVolumeDaily` | SVR5 − SVR20 trend; rising = negative signal | Inverted, existing |
| `RelativeVolume` | Finviz `RelativeVolume` | Rel.vol > 1.5× on positive price = breakout | `ScoringCurves.RelativeVolume` |

**Leaf weights:** RsRating=0.30, SmaAlignment=0.30, Rsi=0.15, MultiFrameReturn=0.15, ShortVolumeRatio=0.05, RelativeVolume=0.05

---

## Pillar 2 — CONVICTION

> "Do the people with the most information agree?"

| Leaf key | Source | Signal | Notes |
|---|---|---|---|
| `ConsensusLabel` | TipRanks | Calibrated Strong Buy→Sell label | Existing `ScoringCurves.ConsensusLabel` |
| `AnalystRatio` | TipRanks | Asymmetric buy/hold/sell + √(n/12) coverage discount | Existing; FMP/Yahoo removed |
| `InsiderActivity` | TipRanks | Share-weighted net insider buy ratio | Existing |
| `HedgeFundAccumulation` | TipRanks | Recency-weighted hedge fund direction | Existing |
| `ShortInterest` | FINRA + Finviz | Combined: FINRA bi-weekly % + Finviz `ShortFloat` (daily fill) | Inverted; new combined leaf |
| `InstitutionalOwnership` | Finviz `InstitutionalOwnership` | O'Neil sweet spot 40–70%; curve peaks there | `ScoringCurves.InstitutionalOwnership` |

**Leaf weights:** ConsensusLabel=0.20, AnalystRatio=0.30, InsiderActivity=0.15, HedgeFundAccumulation=0.15, ShortInterest=0.10, InstitutionalOwnership=0.10

**Short interest combined leaf logic:**
- Prefer Finviz `ShortFloat` (daily) when synced within 3 days
- Fallback to FINRA `ShortInterestPercent` (bi-weekly) otherwise
- One leaf, one curve — no double-counting

---

## Pillar 3 — GROWTH

> "Is the business growing, and is that growth real and accelerating?"

| Leaf key | Source | Signal | Curve |
|---|---|---|---|
| `EpsBeatStreak` | TipRanks earnings | Consecutive EPS beats (0–8+) | Existing |
| `RevenueBeatStreak` | TipRanks earnings | Consecutive revenue beats | Existing |
| `EpsGrowthAcceleration` | TipRanks / Zacks | OLS slope of YoY EPS growth (O'Neil "A" criterion) | Existing `ScoringCurves.GrowthAcceleration` |
| `RevenueCagr5Y` | EDGAR `EdgarMetrics.RevenueCagr5Y` | Actual filed 5Y revenue CAGR | `ScoringCurves.RevenueCagr` |
| `EpsCagr5Y` | EDGAR `EdgarMetrics.EpsCagr5Y` | Actual filed 5Y EPS CAGR | Same family |
| `EpsSurprise` | Zacks | Latest EPS vs consensus | Existing |

**Leaf weights:** EpsBeatStreak=0.20, RevenueBeatStreak=0.10, EpsGrowthAcceleration=0.20, RevenueCagr5Y=0.20, EpsCagr5Y=0.15, EpsSurprise=0.15

**EDGAR note:** `RevenueCagr5Y` and `EpsCagr5Y` are authoritative filed numbers, not estimates.
They require `EdgarMetrics` to be populated. If null (EDGAR not synced), these leaves are null — engine degrades gracefully, `DataCoverage` drops.

---

## Pillar 4 — QUALITY

> "Is the business financially healthy, and is the price sane?"

| Leaf key | Source | Signal | Curve |
|---|---|---|---|
| `GrossMargin` | EDGAR `EdgarMetrics.GrossMarginLatest` | Filed gross profit / revenue | `ScoringCurves.GrossMargin` |
| `NetMargin` | EDGAR `EdgarMetrics.NetMarginLatest` | Filed net income / revenue | `ScoringCurves.NetMargin` |
| `ReturnOnEquity` | EDGAR `EdgarMetrics.RoeTtm` | Filed ROE (authoritative, not TipRanks estimate) | Existing `ScoringCurves.ReturnOnEquity` |
| `FcfMargin` | EDGAR `EdgarMetrics.FcfMarginLatest` | FCF / Revenue — "are earnings collectable?" | `ScoringCurves.FcfMargin` |
| `DebtTrend` | EDGAR `EdgarMetrics.DebtTrend` | YoY change in net debt; decreasing = better | `ScoringCurves.DebtTrend` |
| `CurrentRatio` | Finviz `CurrentRatio` | Liquidity: peaks 1.5–2.5 | `ScoringCurves.CurrentRatio` |

**Leaf weights:** GrossMargin=0.20, NetMargin=0.15, ReturnOnEquity=0.20, FcfMargin=0.20, DebtTrend=0.15, CurrentRatio=0.10

---

## Bridge 1 — SMART MONEY (M ↔ C)

> "Is price momentum supported by changing conviction?"

| Leaf key | Source | Signal |
|---|---|---|
| `InvestorFlow` | TipRanks | Weighted 7d/30d portfolio allocation flows |
| `ConsensusDrift` | TipRanks consensus history | 90d buy-ratio trend — improving = rising conviction |
| `OptionsSentiment` | TipRanks options | Put/call flow asymmetry |
| `SmartScore` | TipRanks | Proprietary 1–10 composite (moved from Sentiment) |

**Leaf weights:** InvestorFlow=0.30, ConsensusDrift=0.30, OptionsSentiment=0.20, SmartScore=0.20

---

## Bridge 2 — ESTIMATE ENGINE (C ↔ G)

> "Is analyst conviction backed by actual estimate revisions?"

| Leaf key | Source | Signal |
|---|---|---|
| `ZacksRevision` | Zacks `ZacksRank` | Rank 1–5 as revision momentum: `(5-rank)/4` |
| `PtRevisionVelocity` | TipRanks analyst ratings | Quality-weighted 90d PT revision direction |
| `PtRevisionBurst` | TipRanks analyst ratings | 14-day post-earnings burst |
| `AnalystUpside` | TipRanks + live price | Live consensus PT vs current price |

**Leaf weights:** ZacksRevision=0.25, PtRevisionVelocity=0.30, PtRevisionBurst=0.20, AnalystUpside=0.25

---

## Bridge 3 — COMPOUNDING QUALITY (G ↔ Q)

> "Is the growth worth paying for and financially sustainable?"

| Leaf key | Source | Signal |
|---|---|---|
| `PegRatio` | TipRanks | P/E ÷ EPS growth — Peter Lynch fair valuation test |
| `EarningsQuality` | EDGAR `EdgarMetrics.OcfNiRatio` | OCF / Net Income: >1.0 = cash-backed earnings |
| `FcfTrend` | EDGAR `EdgarMetrics.FcfMarginSlope8Q` | OLS slope of FCF margin over 8 quarters |
| `RdIntensity` | EDGAR `EdgarMetrics.RdToRevenue` | R&D / Revenue: positive for tech/pharma moat (weight 0.10) |

**Leaf weights:** PegRatio=0.35, EarningsQuality=0.30, FcfTrend=0.25, RdIntensity=0.10

**EarningsQuality note (Sloan accrual anomaly):** OCF/NI consistently above 1.1 = real cash earnings.
OCF/NI below 0.7 for 2+ quarters = accruals risk / working capital deterioration.
This is one of the most replicated factors in academic finance and currently absent from the engine.

---

## Bridge 4 — VALUE CATALYST (Q ↔ M)

> "Is improving quality starting to move the price?"

| Leaf key | Source | Signal |
|---|---|---|
| `PeRatio` | TipRanks + live price | Live P/E — valuation at the junction of quality and momentum |
| `52WHighProximity` | Zacks / Finviz `FiftyTwoWeekHighDistance` | Within 3% of / above 52W high = breakout signal |
| `FundamentalScore` | TipRanks | Proprietary 0–100 fundamental score |
| `PiotroskiSignal` | EDGAR `EdgarMetrics.PiotroskiScore` | F-score 0–9: improving balance sheet = value catalyst |

**Leaf weights:** PeRatio=0.30, 52WHighProximity=0.25, FundamentalScore=0.25, PiotroskiSignal=0.20

---

## EdgarMetrics record

Computed by `EdgarMetricsService` from raw `EdgarFundamental` rows.
Lives in `BullMonitor.Data.Abstractions.Models`.

```csharp
public record EdgarMetrics
{
    public double? GrossMarginLatest { get; init; }   // GrossProfit/Revenues, latest annual
    public double? NetMarginLatest { get; init; }     // NetIncomeLoss/Revenues, latest annual
    public double? RoeTtm { get; init; }              // NetIncomeLoss TTM / StockholdersEquity
    public double? FcfMarginLatest { get; init; }     // (OCF - CapEx) / Revenues, latest annual
    public double? OcfNiRatio { get; init; }          // OperatingCashFlow / NetIncomeLoss, latest
    public double? FcfMarginSlope8Q { get; init; }    // OLS slope over last 8 quarters
    public double? RevenueCagr5Y { get; init; }       // ((R_t / R_t-5)^(1/5)) - 1
    public double? EpsCagr5Y { get; init; }           // Same for EarningsPerShareDiluted
    public double? DebtTrend { get; init; }           // (NetDebt_t - NetDebt_t-1) / abs(NetDebt_t-1)
    public double? RdToRevenue { get; init; }         // ResearchAndDevelopmentExpense / Revenues
    public int? PiotroskiScore { get; init; }         // 0–9 F-score
}
```

---

## Feature flag

`StockAnalysisOptions.UseRingEngine` (default: `false` during Phase 2 transition, `true` after validation).

When `false`: existing 9-dimension engine runs.
When `true`: Factor Ring runs.

Both engines can be run in parallel for comparison during the transition period.
`StockAnalysisService` selects the active engine based on this flag.

---

## New ScoringCurves required

All new curves return `double` in [0, 1].

| Method | Behaviour |
|---|---|
| `Rsi(double rsi)` | Sigmoid peak at 40–65. >75: linear penalty to 0. <30: 0.3 (recovery signal, not buy) |
| `GrossMargin(double pct)` | Sigmoid: <10%=0.1, 40%=0.7, 70%=1.0, >90%=0.9 (too high = pricing power risk) |
| `NetMargin(double pct)` | Sigmoid: <0=0.0, 5%=0.4, 15%=0.7, 25%=1.0, plateaus |
| `FcfMargin(double pct)` | Similar to NetMargin; negative FCF = 0.0 |
| `EarningsQuality(double ratio)` | Peak at 1.1–1.3. <0.7=0.0 (accruals danger). >2.0=0.8 (may mean low earnings) |
| `DebtTrend(double pctChange)` | Inverted: decreasing debt = higher score. +30% debt = 0.0. −10% = 0.9 |
| `CurrentRatio(double ratio)` | Bell: <0.8=0.0, 1.0=0.5, 1.5–2.5=1.0, >4.0=0.7 (too much cash = inefficiency) |
| `InstitutionalOwnership(double pct)` | Bell: <10%=0.3, 40%–70%=1.0, >85%=0.6 (forced selling risk) |
| `RevenueCagr(double cagr)` | Same family as existing `RevenueGrowth` |
| `RelativeVolume(double relVol)` | Sigmoid: <0.5=0.2, 1.0=0.5, 1.5=0.7, 2.5+=1.0 |
| `Piotroski(int score)` | Linear: score/9.0 → [0, 1] |

---

## What is retired

| Old dimension | Disposition |
|---|---|
| `AnalystConviction` | Replaced by Conviction pillar + Estimate Engine bridge |
| `Momentum` | Replaced by Momentum pillar (RSI, Finviz perf added) |
| `Fundamental` | Replaced by Quality pillar (EDGAR) + Value Catalyst bridge (P/E) |
| `Growth` | Replaced by Growth pillar (EDGAR CAGR) + Estimate Engine bridge |
| `Sentiment` | SmartScore → Smart Money bridge. Rest retired. |
| `AiInsight` | Retired. News/blogger signals removed from scoring. Too noisy. |
| `InsiderActivity` | Leaf in Conviction pillar |
| `ShortPressure` | Combined leaf in Conviction pillar |
| `Execution` | Beat streaks → Growth pillar. PT revisions → Estimate Engine bridge. |
| FMP WallStreet leaf | Removed. No replacement. |
| Yahoo WallStreet leaf | Removed. No replacement. |

