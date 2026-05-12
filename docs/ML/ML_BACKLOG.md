# E-07 ML Training & Validation — Sub-Story Backlog

> Extracted from E-07 to give ML development its own execution plan.  
> Parent: [BACKLOG.md](../../BACKLOG.md) | ML Roadmap: [ML_ROADMAP.md](ML_ROADMAP.md)  
> Pattern follows [BACKTEST_BACKLOG.md](../BacktestResults/BACKTEST_BACKLOG.md).

---

## Global Constraints

### Minimum Price Filter
All ML scenarios **exclude stocks priced below $10** at the snapshot date.
Sub-$10 stocks have fundamentally different volatility characteristics and pollute breakout signals with noise.

### Data Sources
See [ML_ROADMAP.md — Data Availability](ML_ROADMAP.md#data-availability) for earliest dates per source.

---

## Sub-Story Summary

| ID | Title | Type | Effort | Priority | Status |
|---|---|---|---|---|---|
| **ML-01** | Scenario enable/disable in config | INFRA | XS | P0 | ✅ Done |
| **ML-02a** | Breakout detector: single-week explosive rise (7 variants) | MODEL | M | P0 | New |
| **ML-02b** | Breakout detector: two-week sustained rise (7 variants) | MODEL | M | P1 | New |
| **ML-02c** | Breakout detector: consecutive-up-day streak (7 variants) | MODEL | M | P1 | New |
| **ML-03** | Pre-breakout signal analysis & feature importance | ANALYSIS | L | P1 | New |
| **ML-04** | Reversal detector: post-drop recovery | MODEL | M | P2 | New |
| **ML-05** | Sector-relative breakout detector | MODEL | M | P2 | New |
| **ML-06** | Volume-confirmed breakout variant | MODEL | S | P2 | New |
| **ML-07** | Earnings catalyst predictor | MODEL | M | P1 | New |
| **ML-08** | Squeeze setup predictor | MODEL | M | P1 | New |
| **ML-09** | Score decay predictor (sell signal) | MODEL | M | P2 | New |
| **ML-10** | Analyst upgrade cascade | MODEL | M | P2 | New |
| **ML-11** | Model staleness monitor | INFRA | S | P1 | New |

### ML-02 Variant Matrix (21 models across 3 families)

Each base scenario (ML-02a/b/c) has 7 variants that test different hypotheses about
window length, gain threshold, and calm-gate strictness. Variants are organised into
3 implementation tiers to manage training time.

#### ML-02a Variants — Single-Week Explosive Rise

| Variant | Window | Threshold | Calm Gate | Tier | Hypothesis |
|---|---|---|---|---|---|
| **02a-v1** (base) | 5 days | 25% | <10% prior 5d | 1 | Classic explosive move |
| **02a-v2** | 5 days | 15% | <10% prior 5d | 3 | Lower bar — more events, noisier. Same pre-conditions? |
| **02a-v3** | 5 days | 20% | <10% prior 5d | 1 | Sweet spot between signal density and quality |
| **02a-v4** | 5 days | 25% | <5% prior 5d | 3 | Stricter calm — "dead calm before the storm" |
| **02a-v5** | 5 days | 35% | <10% prior 5d | 2 | Extreme moves only — squeeze/catalyst-driven |
| **02a-v6** | 3 days | 20% | <10% prior 5d | 1 | Tighter window — gap-and-go patterns |
| **02a-v7** | 3 days | 15% | <10% prior 5d | 2 | More achievable 3-day move — different feature profile? |

#### ML-02b Variants — Two-Week Sustained Rise

| Variant | Window | Threshold | Calm Gate | Tier | Hypothesis |
|---|---|---|---|---|---|
| **02b-v1** (base) | 10 days | 35% | <10% prior 5d | 1 | Classic sustained breakout |
| **02b-v2** | 10 days | 25% | <10% prior 5d | 2 | Same threshold as 02a — does duration change pre-conditions? |
| **02b-v3** | 10 days | 50% | <10% prior 5d | 3 | Doubler territory in 2 weeks — rare but high alpha |
| **02b-v4** | 15 days | 35% | <10% prior 5d | 3 | 3-week grind — institutional accumulation? |
| **02b-v5** | 15 days | 25% | <10% prior 5d | 2 | 3-week moderate rise — largest sample size |
| **02b-v6** | 10 days | 35% | <5% prior 10d | 3 | Extended calm gate — 2 weeks quiet before explosion |
| **02b-v7** | 20 days | 40% | <10% prior 10d | 3 | Monthly breakout — longer institutional thesis plays |

#### ML-02c Variants — Consecutive-Up-Day Streak

| Variant | Streak | Calm Gate | Min Cumul. Gain | Tier | Hypothesis |
|---|---|---|---|---|---|
| **02c-v1** (base) | 8 days | ≤2 consec up prior 5d | none | 1 | Classic accumulation streak |
| **02c-v2** | 6 days | ≤2 consec up prior 5d | none | 3 | Lower streak — more common, signal or noise? |
| **02c-v3** | 10 days | ≤2 consec up prior 5d | none | 3 | Two full weeks of green — almost always institutional |
| **02c-v4** | 8 days | ≤2 consec up prior 5d | ≥10% | 1 | Streak + magnitude — filters out trivial drift |
| **02c-v5** | 6 days | ≤2 consec up prior 5d | ≥8% | 2 | More achievable combo — enough days + gain to be meaningful |
| **02c-v6** | 8 days | ≤2 consec up prior 10d | none | 3 | Extended calm — streak truly emerges from nothing |
| **02c-v7** | 8 days | ≤2 consec up prior 5d | ≥15% | 3 | High-conviction streak — clear trend change |

#### Implementation Tiers

| Tier | Models | Strategy |
|---|---|---|
| **Tier 1** (6 models) | 02a-v1, 02a-v3, 02a-v6, 02b-v1, 02c-v1, 02c-v4 | One base + one interesting variant per family. Implement first. |
| **Tier 2** (+5 models) | 02a-v5, 02a-v7, 02b-v2, 02b-v5, 02c-v5 | Fill in the comparison matrix. Only after Tier 1 shows signal. |
| **Tier 3** (+10 models) | 02a-v2, 02a-v4, 02b-v3, 02b-v4, 02b-v6, 02b-v7, 02c-v2, 02c-v3, 02c-v6, 02c-v7 | Diminishing returns — only if Tier 1+2 show signal. |

#### Key Cross-Variant Comparisons

| Comparison | Question Answered |
|---|---|
| 02a-v1 vs 02b-v2 | Same 25% threshold — does *duration* change pre-conditions? |
| 02a-v3 (20%/5d) vs 02c-v5 (6d/8%) | Quick spike vs steady grind — different mechanisms? |
| 02a-v5 (35%/5d) vs 02b-v3 (50%/10d) | Extreme moves — squeeze vs accumulation? |
| 02a-v4 (strict calm) vs 02a-v1 | Does requiring dead calm improve precision? |
| 02c-v1 vs 02c-v4 | Does adding magnitude to streaks change feature importance? |

---

## Execution Order

### Wave 1 — Operational Control (P0)
1. **ML-01** Scenario enable/disable
2. **ML-02a** Single-week breakout detector (Tier 1: v1, v3, v6)
3. → **Train, evaluate AUC, review results together**

### Wave 2 — Broader Horizons (P1)
4. **ML-07** Earnings catalyst predictor (data exists, highly actionable)
5. **ML-08** Squeeze setup predictor (FINRA data exists, complements ML-02a)
6. **ML-02b** Two-week sustained rise (Tier 1: v1)
7. **ML-02c** Consecutive-up-day streak (Tier 1: v1, v4)
8. **ML-02a/b/c Tier 2 variants** (02a-v5, 02a-v7, 02b-v2, 02b-v5, 02c-v5) — only if Tier 1 shows signal
9. **ML-03** Pre-breakout signal analysis (on all trained ML-02 models)
10. **ML-11** Model staleness monitor
11. → **Review feature importance, cross-variant comparisons, feed back into scoring engine**

### Wave 3 — Extensions (P2)
12. **ML-02 Tier 3 variants** (remaining 10 models) — only if Tier 1+2 show signal
13. **ML-04** Reversal detection (feeds E-15 Dip Investigation)
14. **ML-09** Score decay predictor (sell signal complement to breakout)
15. **ML-06** Volume-confirmed breakout (quick variant of ML-02a)
16. **ML-10** Analyst upgrade cascade (needs TipRanks analyst event depth)
17. **ML-05** Sector-relative breakout (needs sector ETF price data)

---

## Sub-Story Details

### ML-01. Scenario Enable/Disable in Config
**Type**: INFRA | **Effort**: XS | **Priority**: P0 | **Status**: New

**Problem**: All `ILabelStrategy` implementations are always active during training.
During development of new scenarios, stale or experimental strategies consume training time
and clutter the model registry. No way to disable without deleting code or commenting out.

**Goal**: Per-scenario enable/disable via `appsettings.json`. Trained model files and metrics
are NOT deleted — they stay on disk but are skipped during training and inference.

**Scope sketch**:
- Add `DisabledScenarios` list to `MlOptions` (list of `ModelName` strings to skip).
- `RisePredictionTrainer` and `RingOutcomeTrainer` check the list before training a strategy.
- `MlModelRegistry` still discovers disabled models' `.zip` files, but marks them as `Disabled`.
- Contributors skip disabled models during inference.

**Config example**:
```json
{
  "ML": {
    "DisabledScenarios": [
      "absolute_return_28d_10pct",
      "penny_1to10_75pct"
    ]
  }
}
```

**Acceptance criteria**:
- [ ] `DisabledScenarios` in `MlOptions`
- [ ] Trainers skip disabled strategies
- [ ] Registry reports disabled status
- [ ] Contributors skip disabled models at inference
- [ ] Existing `.zip` files and metrics preserved

---

### ML-02a. Breakout Detector: Single-Week Explosive Rise
**Type**: MODEL | **Effort**: M | **Priority**: P0 | **Status**: New

**Problem**: We don't know what precedes a stock rising 25%+ in a single week.
If we can identify the pre-conditions, we can score stocks that currently exhibit those conditions.

**Definition** (base — v1):
- **Target event**: Stock price rises ≥ X% within Y trading days.
- **Start detection**: First day of the window. Qualified by: the prior Z trading days
  had < C% cumulative gain (the rise wasn't already underway).
- **Minimum price**: $10 at the start of the observation window.
- **Feature window**: Score history + provider snapshots from the 5 trading days (1 week) before
  the start day. Variant: also look at 10 trading days (2 weeks) before.

**Variants** (see variant matrix above for full parameters):
- **v1** (base): 5d/25%/calm <10% — classic explosive move
- **v3**: 5d/20%/calm <10% — sweet spot threshold, more positive labels
- **v6**: 3d/20%/calm <10% — gap-and-go patterns (earnings, FDA)
- **v5** (Tier 2): 5d/35%/calm <10% — extreme moves, likely squeeze-driven
- **v7** (Tier 2): 3d/15%/calm <10% — most achievable short-window move
- **v2** (Tier 3): 5d/15%/calm <10% — low bar, noisy but large sample
- **v4** (Tier 3): 5d/25%/calm <5% — dead calm before the storm

**Implementation**: Single `WeeklyBreakoutStrategy` class parameterised by (windowDays,
thresholdPct, calmDays, calmMaxPct). Each variant is a separate `ILabelStrategy` instance
registered with its own `ModelName` (e.g., `breakout_5d_25pct`, `breakout_3d_20pct`).

**Acceptance criteria**:
- [ ] `WeeklyBreakoutStrategy` implements `ILabelStrategy` with configurable parameters
- [ ] All Tier 1 variants (v1, v3, v6) registered and trainable
- [ ] Excludes stocks < $10
- [ ] Calm-period gate configurable per variant
- [ ] Walk-forward AUC and positive-label distribution logged per variant
- [ ] Cross-variant AUC comparison table in training output

---

### ML-02b. Breakout Detector: Two-Week Sustained Rise
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Problem**: Sustained multi-week rises may correlate with different pre-conditions than
explosive single-week moves (e.g., earnings beat + analyst upgrades vs squeeze setups).

**Definition** (base — v1):
- **Target event**: Stock price rises ≥ X% within Y trading days.
- **Start detection**: First day where the Y-day cumulative gain begins. Prior Z days < C% gain.
- **Minimum price**: $10.
- **Feature window**: 5–10 trading days before start.

**Variants** (see variant matrix above for full parameters):
- **v1** (base): 10d/35%/calm <10% prior 5d — classic sustained breakout
- **v2** (Tier 2): 10d/25%/calm <10% prior 5d — same as 02a threshold, different duration
- **v5** (Tier 2): 15d/25%/calm <10% prior 5d — 3-week moderate rise, largest sample
- **v3** (Tier 3): 10d/50%/calm <10% — doubler territory, very rare
- **v4** (Tier 3): 15d/35%/calm <10% — 3-week grind, institutional accumulation
- **v6** (Tier 3): 10d/35%/calm <5% prior 10d — extended calm, very selective
- **v7** (Tier 3): 20d/40%/calm <10% prior 10d — monthly breakout, thesis plays

**Implementation**: Same `WeeklyBreakoutStrategy` class with longer window parameters.
Model names: `breakout_10d_35pct`, `breakout_15d_25pct`, etc.

**Key comparison**: 02b-v2 (10d/25%) vs 02a-v1 (5d/25%) — same gain, different duration.
If feature importance diverges, sustained rises have fundamentally different mechanisms.

**Acceptance criteria**:
- [ ] `BiWeeklyBreakoutStrategy` (or shared `WeeklyBreakoutStrategy`) implements `ILabelStrategy`
- [ ] Tier 1 variant (v1) registered and trainable
- [ ] Excludes stocks < $10
- [ ] Configurable window/threshold/calm parameters
- [ ] Walk-forward AUC logged

---

### ML-02c. Breakout Detector: Consecutive-Up-Day Streak
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Problem**: Consecutive green days signal different mechanics (accumulation, improving
fundamentals) than sudden spikes. Identifying what precedes a streak may reveal
accumulation patterns invisible to threshold-based detectors.

**Definition** (base — v1):
- **Target event**: Stock has ≥ X consecutive up-days (Close > prior Close).
- **Start detection**: First green day after a calm period (≤2 consecutive up-days in prior window).
- **Optional**: Minimum cumulative gain during the streak (filters out trivial drift).
- **Minimum price**: $10.
- **Feature window**: 5–10 trading days before the streak start.

**Variants** (see variant matrix above for full parameters):
- **v1** (base): 8 days, no min gain — classic accumulation streak
- **v4**: 8 days, ≥10% cumulative — streak + magnitude (filters noise)
- **v5** (Tier 2): 6 days, ≥8% cumulative — more achievable combo
- **v2** (Tier 3): 6 days, no min gain — lower streak, signal or noise?
- **v3** (Tier 3): 10 days, no min gain — two full green weeks, very rare
- **v6** (Tier 3): 8 days, extended calm (10d) — streak from total silence
- **v7** (Tier 3): 8 days, ≥15% cumulative — high-conviction trend change

**Implementation**: `ConsecutiveRiseStrategy` class parameterised by (streakLength,
calmDays, maxConsecUpInCalm, minCumulativeGainPct). Model names:
`streak_8d`, `streak_8d_10pct`, `streak_6d_8pct`, etc.

**Key insight**: v1 vs v4 tests whether adding a magnitude gate changes feature importance.
If it does, raw streaks catch different stocks than meaningful streaks.

**Acceptance criteria**:
- [ ] `ConsecutiveRiseStrategy` implements `ILabelStrategy` with configurable parameters
- [ ] Tier 1 variants (v1, v4) registered and trainable
- [ ] Excludes stocks < $10
- [ ] Configurable streak length + optional min cumulative gain
- [ ] Streak-start isolation (calm period gate)
- [ ] Walk-forward AUC logged

---

### ML-03. Pre-Breakout Signal Analysis
**Type**: ANALYSIS | **Effort**: L | **Priority**: P1 | **Status**: New

**Problem**: ML-02* trains classifiers, but we also need human-interpretable insight:
"what do breakout stocks have in common before they break out?"

**Goal**: Feature importance analysis on trained breakout models + statistical profile
of pre-breakout conditions.

**Scope sketch**:
- Extract feature importance from tree ensembles (ML-02a/b/c).
- Compute median/mean/distribution of each feature for positive-label (breakout) vs
  negative-label (no breakout) rows.
- Generate report: "Stocks that broke out 25% in a week had, on average: Foundation 72
  (vs 55 baseline), Trajectory velocity +3.2 (vs +0.4), short interest 4.2% (vs 7.1%),
  insider buy in prior 30d: 38% (vs 12%)."
- Feed insights back into scoring engine weight adjustments.

**Acceptance criteria**:
- [ ] Feature importance extracted from trained models
- [ ] Pre-breakout statistical profile generated
- [ ] Comparison against non-breakout baseline
- [ ] Report consumable by scoring engine decisions

---

### ML-04. Reversal Detector: Post-Drop Recovery
**Type**: MODEL | **Effort**: M | **Priority**: P2 | **Status**: New

**Problem**: Complementary to breakout detection — can we identify which stocks recover
after a significant drop? Feeds the "buy the dip" vs "avoid the knife" question (E-15).

**Definition**:
- **Target event**: Stock drops ≥ 15% in 5 trading days, then recovers ≥ 50% of the drop
  within the next 10 trading days.
- **Feature window**: Provider snapshots from the week before the drop started.
- **Minimum price**: $10 before the drop.

**Acceptance criteria**:
- [ ] `DropRecoveryStrategy` implements `ILabelStrategy`
- [ ] Labels: 1 = recovers ≥ 50% of drop, 0 = doesn't
- [ ] Walk-forward AUC logged

---

### ML-05. Sector-Relative Breakout Detector
**Type**: MODEL | **Effort**: M | **Priority**: P2 | **Status**: New

**Problem**: A 25% rise in biotech is different from 25% in a utility. Sector-relative
breakout detection controls for sector momentum.

**Definition**: Same as ML-02a but gain threshold is relative to sector ETF return
over the same period. "Stock rose 25% more than its sector."

**Acceptance criteria**:
- [ ] Sector ETF returns computed from `SectorEtfMap`
- [ ] Relative gain used for labelling
- [ ] Compare AUC vs absolute ML-02a

---

### ML-06. Volume-Confirmed Breakout
**Type**: MODEL | **Effort**: S | **Priority**: P2 | **Status**: New

**Problem**: Many price spikes on low volume are noise. Volume confirmation separates signal
from noise.

**Definition**: Same as ML-02a but adds constraint: average volume during the breakout week
must be ≥ 1.5× the 20-day average volume before it.

**Acceptance criteria**:
- [ ] Volume confirmation gate added as a `WeeklyBreakoutStrategy` variant
- [ ] Compare AUC / positive-rate vs unfiltered ML-02a

---

### ML-07. Earnings Catalyst Predictor
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Problem**: You have `EarningsCatalystStrategy` and `EarningsMomentumStrategy` as existing
label strategies but they aren't tracked in the backlog. EDGAR EPS data goes back to Jan 2025,
TipRanks earnings dates are available. The question "given the current score profile, will this
stock gap up on earnings?" is extremely actionable — it answers *when* to buy (before earnings)
vs *when to wait*.

**Definition**:
- **Target event**: Stock gaps up ≥ 5% on the first trading day after earnings release.
- **Feature window**: Score snapshot + provider data from the 5 trading days before earnings.
- **Minimum price**: $10.
- **Key features**: EPS beat streak, Foundation score, estimate revision velocity, short interest
  (squeeze + earnings = amplified move), insider activity pre-earnings.

**Note**: Existing `EarningsCatalystStrategy` and `EarningsMomentumStrategy` should be reviewed
and potentially refactored to align with this definition.

**Acceptance criteria**:
- [ ] `EarningsCatalystStrategy` aligned or new strategy created
- [ ] Excludes stocks < $10
- [ ] Walk-forward AUC logged
- [ ] Positive-label distribution analysed (expected ~20-30% of earnings events)

---

### ML-08. Squeeze Setup Predictor
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Problem**: Existing `SqueezeStrategy` label strategy exists but isn't tracked. FINRA short
interest data goes back to Jan 2025. The classic alpha question: "high short interest +
improving fundamentals = squeeze incoming?" Many explosive single-week moves (ML-02a) *are*
squeezes — this model isolates that mechanism.

**Definition**:
- **Target event**: Stock with short interest ≥ 10% of float rises ≥ 20% in 10 trading days.
- **Feature window**: Score snapshot + FINRA short data from 5 days before.
- **Minimum price**: $10.
- **Key features**: Short interest %, days-to-cover, short volume trend (SVR5 vs SVR20),
  Foundation score (quality floor = more likely to squeeze vs collapse), insider buys.

**Acceptance criteria**:
- [ ] `SqueezeStrategy` aligned or new strategy created
- [ ] Excludes stocks < $10
- [ ] Walk-forward AUC logged
- [ ] Compare with ML-02a to quantify overlap

---

### ML-09. Score Decay Predictor (Sell Signal)
**Type**: MODEL | **Effort**: M | **Priority**: P2 | **Status**: New

**Problem**: Breakout detection answers "what to buy." The complement is "which currently
high-scoring stocks will lose conviction in the next 28 days?" Existing `ConvictionDecayStrategy`
label strategy exists but isn't tracked. Directly feeds sell-signal timing (E-11 stop-loss,
E-04 better alternatives).

**Definition**:
- **Target event**: Stock's ConvictionScore drops ≥ 15 points within 28 days.
- **Feature window**: Current score snapshot + velocities.
- **Minimum price**: $10.
- **Key features**: Velocity trends (especially negative Trajectory/Timing velocity),
  short interest rising, insider sells, earnings miss history.

**Acceptance criteria**:
- [ ] `ConvictionDecayStrategy` aligned or new strategy created
- [ ] Walk-forward AUC logged
- [ ] Feeds portfolio sell-signal logic when deployed

---

### ML-10. Analyst Upgrade Cascade
**Type**: MODEL | **Effort**: M | **Priority**: P2 | **Status**: New

**Problem**: `Basic_ML.md` identified analyst event granularity as "the most important nuance."
Individual analyst upgrades/downgrades have different impact based on analyst quality, firm,
and clustering. The question: "≥3 upgrades from quality analysts within 14 days — what happens
next?" leverages TipRanks analyst data already collected.

**Definition**:
- **Target event**: Stock receives ≥ 3 Buy/StrongBuy ratings from analysts with success rate
  ≥ 60% within a 14-day window, followed by ≥ 10% price gain in the next 20 trading days.
- **Feature window**: Score snapshot at the cascade start.
- **Minimum price**: $10.
- **Key features**: Analyst count, average analyst quality, PT consensus change, prior
  Trajectory score (does recognition build on recognition?).

**Data dependency**: Requires TipRanks analyst rating events (~Apr 2026+). Limited backtest
window initially.

**Acceptance criteria**:
- [ ] New `AnalystCascadeStrategy` implements `ILabelStrategy`
- [ ] Quality-gated: only analysts with success rate ≥ 60%
- [ ] Walk-forward AUC logged
- [ ] Compare predictive power vs simple analyst count

---

### ML-11. Model Staleness Monitor
**Type**: INFRA | **Effort**: S | **Priority**: P1 | **Status**: New

**Problem**: Without monitoring, disabled models (ML-01) stay disabled forever and enabled ones
silently degrade. Need to track when each model was last trained, its AUC trend over time,
and flag when a model's live performance diverges from training metrics.

**Goal**: Automated staleness detection so the user knows which models need retraining or
should be disabled.

**Scope sketch**:
- Track `LastTrainedUtc` and `TrainingAuc` per model in `MlModelRegistry`.
- Add `StalenessWindowDays` to `MlOptions` (default 30) — models older than this get flagged.
- `GET /api/ml/models` response includes `isStale: true/false` per model.
- Log a warning at startup for any stale model.
- Optional: compare inference-time prediction distribution against training baseline
  (distribution shift detection).

**Acceptance criteria**:
- [ ] Staleness flag on model registry response
- [ ] Configurable staleness window
- [ ] Startup warning for stale models
- [ ] Dashboard shows stale badge (future — not blocking)
