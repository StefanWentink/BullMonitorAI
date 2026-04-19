# Scoring Engine — Blind Spot Analysis & Improvement Plan

> Based on deep-probing all TipRanks payload.json files (BMY, GME — Apr 2026) and auditing StockScoringEngine.cs.
> All suggested improvements reference data that is **already being fetched and stored** in entity fields — no new HTTP calls required unless noted.

---

## Current Dimensions (summary)

| # | Dimension | Weight | Key leaves |
|---|---|---|---|
| 1 | AnalystConviction | configurable | ConsensusLabel, AsymmetricRatio, WallStreet |
| 2 | Momentum | configurable | RS Rating, TrendAlignment (SMA), TechnicalScore, Momentum12M, SmartMoneyFlow |
| 3 | Fundamental | configurable | P/E, PEG, P/B, P/S, ROE, TipRanksFundamental |
| 4 | Growth | configurable | ZacksRank, EpsGrowth, RevenueGrowth, AnalystUpside, EpsSurprise |
| 5 | Sentiment | configurable | SmartScore, NewsSentiment, BloggerSignal, InvestorActivity |
| 6 | AiInsight | configurable | AiScore + 4 sub-score leaves |
| 7 | InsiderActivity | configurable | InformativeBuy/Sell ratio, dollar volume, recency |
| 8 | ShortPressure | configurable | ShortInterest, SVR trend, FINRA days-to-cover |
| 9 | Execution | configurable | EpsBeatStreak, RevenueBeatStreak, PtRevisionVelocity, HedgeFundScore, OptionsSentiment |
| — | Income | excluded from Overall | Yield, Stability, PayoutSustainability |

---

## Blind Spots Found

### 1 · Quality margins: StatNetMargin, StatGrossMargin, StatOperatingMargin, StatReturnOnAssets — entity fields exist, NOT used in scoring

These five fields are already fetched from `stock-statistics/payload.json` (`.financial.ttm.ratios`) and stored in `TipRanksRating`, but **no scoring leaf references them**. Together they form a "business quality" signal that the current Fundamental dimension is missing:

- **Net margin** (0.210 BMY) — profitability per revenue dollar; better quality filter than P/E alone.
- **Operating margin** (0.280 BMY) — core business economics before financial structure noise.
- **Gross margin** (0.705 BMY) — pricing power / competitive moat (consistent > 50 % is a moat signal).
- **ROA** (0.085 BMY) — asset efficiency; high ROA + high ROE without excessive leverage is exceptional.
- **ROIC** (0.127 BMY) — NOT yet stored, but available at `.financial.ttm.ratios.returnOnInvestedCapital`. ROIC > WACC is the definitive "value creation" signal.

**Recommended action:** Add a `QualityMargins` composite leaf to `ComputeFundamentalDimension`. Formula:
- Score each margin on a bell-curve (net margin sweet spot ~15–25 %, gross margin sweet spot ~50–80 %).
- Average the available margin scores. Fold into Fundamental at weight 0.15, reducing TipRanksFundamental from 0.20 to 0.10 (it already captures some of this signal, so we partially overlap).

---

### 2 · Insider action filtering: informativeBuy vs uninformativeSell — stored field, scoring treats all actions equally

`TipRanksInsiderTransaction.TransactionType` stores the action string (`informativeBuy`, `uninformativeSell`, `informativeSell`, `uninformativeBuy`). The current `ComputeInsiderActivityDimension` counts buy/sell transactions by `TransactionType.Contains("buy")` and `TransactionType.Contains("sell")` — but does **not** separate *informative* (open-market) from *uninformative* (plan sales, tax withholding, option exercises).

The academic literature is clear: **informativeBuy is the only strong alpha signal**. Uninformative sells are noise by definition (the insider filed a 10b5-1 plan months in advance).

**Recommended action:** Weight `informativeBuy` at 1.0 and `uninformativeBuy` at 0.6 when computing the buy score. Cap the uninformative sell contribution at 0.4× of a comparable informative sell. This is a scoring-curve change only — no new data required.

---

### 3 · Technical indicator breadth: day.scores.summary not stored — free high-quality signal

`stock-technical-analysis/payload.json` at `.day.scores.summary` returns `{buy: 16, neutral: 4, sell: 2}` — the vote count across all 22 indicators (11 oscillators + 11 MA signals). This is more reliable than `TechnicalScore` alone because:

- It distinguishes oscillator sentiment from trend sentiment (separate `oscillators` and `movingAverages` vote buckets).
- It is updated every trading day.
- The buy/sell ratio is directly comparable to analyst B/H/S ratios — existing `AsymmetricBuyRatio` logic works as-is.

**Recommended action:** Store `TechnicalBuyCount`, `TechnicalNeutralCount`, `TechnicalSellCount` on `TipRanksRating`. In `ComputeMomentumDimension`, add a `IndicatorConsensus` leaf (weight 0.20) using `AsymmetricBuyRatio(TechnicalBuyCount, TechnicalNeutralCount, TechnicalSellCount)`. Reduce `TechnicalScore` leaf weight from 0.30 to 0.20 (the composite score already aggregates indicators, but the raw vote count is cleaner).

Three new entity columns needed: `TechnicalBuyCount int?`, `TechnicalNeutralCount int?`, `TechnicalSellCount int?`.

---

### 4 · EPS estimate dispersion: highEstimateEps − lowEstimateEps — stored but unused as conviction signal

`TipRanksEarningsRecord` stores `HighEstimateEps` and `LowEstimateEps`. The spread between them is an analyst **conviction proxy**: a narrow spread (all analysts aligned) adds confidence to the EPS beat streak; a wide spread means analysts disagree, reducing confidence in a beat prediction.

**Formula:** `dispersionRatio = (high - low) / |consensus|`. Low dispersion (< 0.10) → score boost to EpsBeatStreak. High dispersion (> 0.50) → score dampen.

**Recommended action:** Compute dispersion ratio in `ComputeExecutionDimension` and apply it as a multiplier on the `EpsBeatStreak` leaf score (clamp to [0.6, 1.2]). No new data or migration required.

---

### 5 · P/FCF ratio: stored as PriceFreeCashFlowRatio, unused in scoring

For capital-intensive businesses and any company with high non-cash earnings adjustments, P/FCF is a better valuation metric than P/E. It is already stored in `TipRanksRating.PriceFreeCashFlowRatio`.

**Recommended action:** Add a `PriceFCF` leaf to `ComputeFundamentalDimension` (weight 0.10). Curve: P/FCF < 15 → 1.0 (excellent), sweet spot 15–25 → 0.7–0.9, > 40 → 0.1. When `PriceFreeCashFlowRatio` is null (growth companies with negative FCF), the leaf is simply absent and `WeightedDimensionScore` re-normalises.

---

### 6 · Beta: stored as Beta, unused — risk-adjusted profile enhancement

`TipRanksRating.Beta` is populated but never referenced in scoring or profile classification. Beta is not a scoring input (it is neither quality nor momentum) but it is a useful **profile modifier**:

- Beta < 0.7: defensive / low-volatility — boosts the Compounder profile score.
- Beta > 1.5: high-volatility — boosts the Catalyst/speculative profile, should reduce Compounder.

**Recommended action:** Feed `Beta` into `ClassifyInvestmentProfile` as a profile modifier rather than a scoring dimension. Specifically: if Beta < 0.8 and Fundamental score is high, add +5 to `compounderScore`. If Beta > 1.5 and Momentum score is high, add +5 to `catalystScore`.

---

### 7 · Forward yield vs trailing yield — Income dimension uses whichever is available, but YieldForward is stored separately and ignored

`TipRanksRating.YieldForward` is the **expected** yield based on the next declared dividend divided by current price — more accurate than trailing yield for stocks that recently cut or raised dividends. The Income dimension currently uses `Yield` (trailing). `YieldForward` is already stored but never read.

**Recommended action:** In `ComputeIncomeDimension`, prefer `YieldForward` over `Yield` when both are present. One-line change.

---

### 8 · PayoutRatio — stored, referenced only in a binary sustainability check

`PayoutRatio` is already stored (0.679 for BMY). The Income dimension uses trailing EPS positivity as a sustainability proxy, but a proper payout ratio curve is strictly more informative:

- Payout 20–50 %: optimal (enough reinvestment, reliable income).
- Payout 50–80 %: acceptable.
- Payout > 80 % or > 100 %: elevated risk.

**Recommended action:** Replace the binary `sustainScore` (eps > 0 ? 0.8 : 0.1) with `ScoringCurves.PayoutRatio(payoutRatio * 100.0)` when `PayoutRatio` is available. Add the scoring curve.

---

## Priority Summary

| Priority | Improvement | Effort | New data? |
|---|---|---|---|
| 🔴 High | §2 Informative insider filtering | Low (scoring logic only) | No |
| 🔴 High | §5 P/FCF ratio leaf in Fundamental | Low (one leaf + curve) | No — field already stored |
| 🔴 High | §7 YieldForward preferred over Yield | Trivial (one line) | No |
| 🟠 Medium | §1 Quality margins composite leaf | Medium (3 curves + leaf) | No — fields already stored |
| 🟠 Medium | §3 Technical indicator vote counts | Medium (3 columns + migration + leaf) | Yes — 3 new DB columns |
| 🟠 Medium | §4 EPS estimate dispersion multiplier | Low (inline calculation) | No |
| 🟠 Medium | §8 Payout ratio curve for Income | Low (curve + one substitution) | No |
| 🟡 Low | §6 Beta as profile modifier | Low (classifier only) | No |

---

## Not a Blind Spot (confirmed covered)

- **Hedge fund signal** — `ComputeHedgeFundScore` reads `TipRanksHedgeFundActivity` with recency-weighted quarterly accumulation. Already in Execution dimension.
- **PT revision velocity** — `ComputePtRevisionScore` uses `oldPriceTarget` + analyst success rate. Already in Execution dimension.
- **Options sentiment** — `ComputeOptionsSentimentScore` reads `OptionsFlow`. Already in Execution dimension.
- **RS Rating** — computed in-process from FINRA + price data. In Momentum dimension.
- **Short interest** — confirmed not available from TipRanks. FINRA integration covers it.
- **Consensus history** — `TipRanksConsensusSnapshot` now stores 173 monthly data points back to 2009. Used in consensus chart; not yet used as a scoring signal (multi-year trend could be a future leaf).
