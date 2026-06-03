# ADR-002: Signal Surge Redesign & Leaf Weight Revision (June 2026)

**Date**: 2026-06-02  
**Status**: Accepted  
**Deciders**: Stefan Wentink  
**Context**: Post-quintile-analysis weight revision run on 168 leaves × 3 horizons, 157K observations

---

## Context

After the first full leaf quintile analysis (2026-06-02), several previously-weighted leaves were confirmed to be **inverse predictors** and two Signal Surge signals were identified as actively harmful. Simultaneously, the most underweighted proven signal (`BuybackSupport`) had been sitting at a negligible weight despite being one of the strongest non-price predictors in the entire dataset.

The analysis covered:
- 168 leaves across all pillars/sub-pillars
- 3 forward horizons: 4w, 8w, 12w
- Two signal types per leaf where applicable: Level (absolute state) and Delta4w (week-over-week change)
- Q1–Q5 quintile spread, monotonicity score, and Q1 hit rate

---

## Decisions

### 1. BreakoutReadiness sub-pillar — fully redistributed away from squeeze/volume

**Problem**: `ConsolidationSqueeze` showed only +0.006% Q1 spread at 4w (noise), and `VolumeSurge3v20` was actively inverse (−1.0% to −2.8% across all horizons). Both had been weighted as primary signals.

**Root cause**: Volume surges and volatility squeezes are **concurrent** with breakouts, not predictive. They occur *during* or *after* the event, not before.

**Decision**:
- `ConsolidationSqueeze`: 0.22 → **0.00** (conditional on 12w horizon only, not 4w target)
- `VolumeSurge3v20`: stays 0.00 (already zeroed; confirmed correct)
- `RelativeStrengthBreakout`: 0.12 → **0.40** (1.59–2.31× fingerprint lift across ALL scenarios)
- `HigherLowsPattern`: 0.15 → **0.35** (1.40–1.84× fingerprint lift in ALL large-N daily scenarios)
- `ObvRising`: 0.13 → **0.25** (1.15–1.36× consistent fingerprint)

**Consequence**: BreakoutReadiness now reflects genuine structural pre-breakout conditions (sector relative strength, ascending lows, on-balance volume) rather than the breakout event itself.

---

### 2. PriceTargetMomentum — demote absolute upside, promote raise ratio

**Problem**: `AvgPriceTargetUpside` (Level) has a Q1 spread of **−2.60% at 4w** — it is a confirmed inverse predictor. High PT upside does NOT predict outperformance; it reflects stocks analysts are most uncertain about or already beaten down.

**What works**: The *direction of change* — are analysts raising or cutting their PTs? `PTRaiseRatio30D` maps to the `PTCoverage` leaf (+2.54% Q1 4w, 75% mono), which captures analyst confidence in a directional way.

**Decision**:
- `PTRaiseRatio30D`: 0.30 → **0.40** (promoted to leading leaf)
- `UpsideImprovement`: 0.35 → **0.20** (delta of upside is marginally +1.8%; not as clean)
- `BestPTDelta`: 0.25 → **0.30** (best-analyst PT change is directional and clean)

---

### 3. BuybackSupport — most underweighted proven signal

**Problem**: `BuybackSupport` showed +3.67% Q1 spread at 4w and +5.99% at 8w, with 75% monotonicity and N=17K observations. It outperforms ZacksRank (+2.54% Q1 4w) and `InvestorHolding` (+3.64%) at the 4w horizon. It had been weighted at 0.15 in `InstitutionalPositioning`.

**Decision**:
- `BuybackSupport`: 0.15 → **0.25**
- `HedgeFundHolderCount`: 0.45 → **0.40**
- `HedgeFundNetAccumulation`: 0.30 → **0.25**

**Rationale**: Management buybacks reduce float and signal management confidence in intrinsic value. The signal is binary (active / inactive) but empirically proven to be one of the most consistent non-price predictors at both 4w and 8w horizons.

---

### 4. VolumeAccumulation sub-pillar — near-zeroed

**Problem**: The `VolumeAccumulation` sub-pillar (SignalMomentum) produced **−1.02% avg 14d excess return** in the rolling backtest scenario — a negative scenario grade. It was weighted at 0.06 in the SignalMomentum aggregate.

**Decision**: Reduced from 0.06 → **0.02** (minimum tracking weight; kept for research continuity but not meaningfully contributing to score).

---

### 5. Signal Surge — two signals replaced

**Removed: Breakout Ready** (was using `breakoutSignalCount` which internally depended on `ConsolidationSqueeze` and `VolumeSurge3v20`)
- `VolumeSurge3v20` is −1.8% inverse at every horizon
- `ConsolidationSqueeze` is noise at 4w (+0.006%); only useful at 12w
- Signal Surge targets a 2–4 week window → this signal is mismatched and harmful

**Added: Buyback Active** (`hasActiveBuyback`)
- +3.67% Q1 spread at 4w, +5.99% at 8w, 75% mono
- Binary but empirically one of the strongest non-price signals available
- Evidence weight in Signal Surge: **5.99** (Q1 8w basis)

**Removed: PT Momentum** (was using `analystUpsidePercent` as Level)
- `AvgPriceTargetUpside` Level = **−2.60% Q1 spread at 4w** — actively harmful
- Using the absolute upside gap as a "positive" signal is conceptually backwards in a growth universe: high upside means price has already been punished, not that it will recover

**Added: PT Raises** (`ptRaiseRatio30D`)
- Proportion of analyst PT actions in last 30 days that are raises (not cuts)
- Maps to `PTRaiseRatio30D` leaf and `PTCoverage` proxy (+2.54% Q1 4w, 75% mono)
- Evidence weight in Signal Surge: **4.62** (Q1 8w basis)

---

### 6. Signal Surge — evidence-proportional weighting

**Previous approach**: Equal-weight average of all non-null signal scores.

**New approach**: Each signal weighted by its Q1 8w excess return spread (evidence strength):

| Signal | Weight |
|---|---|
| Earnings Beat | 9.25 |
| SmartScore | 7.78 |
| Investor Crowd | 7.36 |
| Best Analyst Buys | 6.80 |
| Buyback Active | 5.99 |
| Zacks Rank | 4.70 |
| PT Raises | 4.62 |
| News Buzz (delta) | 2.73 |

**Rationale**: Signals with stronger backtest evidence should contribute proportionally more to the surge score. Equal weighting treats a signal with +9.25% evidence the same as one with +2.73%.

---

## New Summary Fields Added

| Field | Type | Purpose |
|---|---|---|
| `HasActiveBuyback` | `bool` | Any buyback in last 4 quarters (backend-computed) |
| `PtRaiseRatio30D` | `double?` | Analyst PT raises / (raises + cuts) last 30d |

Both fields are computed in `StockAnalysisService`, exposed through `StockSummaryResult`, and mirrored in the Angular `StockSummary` interface.

---

## Alternatives Considered

**Keep ConsolidationSqueeze at lower weight**: Rejected. At 4w horizon the signal is statistical noise (+0.006%). Adding noise to a score reduces its discriminating power. A weight of zero is the correct answer when a signal cannot be validated at the target horizon.

**Keep AvgPriceTargetUpside at low weight (5%)**: Rejected. With a negative Q1 spread, any positive weight for this signal directionally harms the score. Zero is correct until an inverted formulation is proven.

**Use BuzzSentimentDivergence Delta4w (+4.58% Q1 4w)**: Deferred. Only 2,609 observations — insufficient to establish statistical confidence. Will re-evaluate after N grows to 10K+.

---

## Consequences

- BreakoutReadiness sub-pillar is now a genuine structural-momentum detector, not a volume-event detector
- Signal Surge no longer contains any confirmed-inverse signals
- BuybackSupport will have meaningful impact on `InstitutionalPositioning` scores going forward
- `PtRaiseRatio30D` is now a new first-class summary field that can be backtested independently
- Next backtest run (after 12+ weeks of new scoring history) should validate these changes
