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
| **ML-02a** | Breakout detector: single-week explosive rise (25%+) | MODEL | M | P0 | New |
| **ML-02b** | Breakout detector: two-week sustained rise (35%+) | MODEL | M | P1 | New |
| **ML-02c** | Breakout detector: consecutive-up-day streak (8+) | MODEL | M | P1 | New |
| **ML-03** | Pre-breakout signal analysis & feature importance | ANALYSIS | L | P1 | New |
| **ML-04** | Reversal detector: post-drop recovery | MODEL | M | P2 | New |
| **ML-05** | Sector-relative breakout detector | MODEL | M | P2 | New |
| **ML-06** | Volume-confirmed breakout variant | MODEL | S | P2 | New |
| **ML-07** | Earnings catalyst predictor | MODEL | M | P1 | New |
| **ML-08** | Squeeze setup predictor | MODEL | M | P1 | New |
| **ML-09** | Score decay predictor (sell signal) | MODEL | M | P2 | New |
| **ML-10** | Analyst upgrade cascade | MODEL | M | P2 | New |
| **ML-11** | Model staleness monitor | INFRA | S | P1 | New |

---

## Execution Order

### Wave 1 — Operational Control (P0)
1. **ML-01** Scenario enable/disable
2. **ML-02a** Single-week breakout detector
3. → **Train, evaluate AUC, review results together**

### Wave 2 — Broader Horizons (P1)
4. **ML-07** Earnings catalyst predictor (data exists, highly actionable)
5. **ML-08** Squeeze setup predictor (FINRA data exists, complements ML-02a)
6. **ML-02b** Two-week sustained rise
7. **ML-02c** Consecutive-up-day streak
8. **ML-03** Pre-breakout signal analysis (on ML-02a/b/c results)
9. **ML-11** Model staleness monitor
10. → **Review feature importance, feed back into scoring engine**

### Wave 3 — Extensions (P2)
11. **ML-04** Reversal detection (feeds E-15 Dip Investigation)
12. **ML-09** Score decay predictor (sell signal complement to breakout)
13. **ML-06** Volume-confirmed breakout (quick variant of ML-02a)
14. **ML-10** Analyst upgrade cascade (needs TipRanks analyst event depth)
15. **ML-05** Sector-relative breakout (needs sector ETF price data)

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

**Definition**:
- **Target event**: Stock price rises ≥ X% (default 25%) within 5 trading days (Mon→Fri close).
- **Start detection**: First day of the 5-day window. Qualified by: the prior 5 trading days
  had < 10% cumulative gain (the rise wasn't already underway).
- **Minimum price**: $10 at the start of the observation window.
- **Feature window**: Score history + provider snapshots from the 5 trading days (1 week) before
  the start day. Variant: also look at 10 trading days (2 weeks) before.

**Scope sketch**:
- New `ILabelStrategy`: `WeeklyBreakoutStrategy` — scans price history for 5-day windows
  with ≥ X% gain, preceded by a calm week (< 10%).
- Feature vector: pillar scores, velocities, short interest, insider buys, analyst consensus,
  volume profile — whatever is available at the snapshot nearest the start date.
- Configurable threshold (25% default) so variants can be trained (20%, 30%).

**Acceptance criteria**:
- [ ] `WeeklyBreakoutStrategy` implements `ILabelStrategy`
- [ ] Excludes stocks < $10
- [ ] Calm-period gate: prior 5 days < 10% gain
- [ ] Walk-forward AUC and positive-label distribution logged

---

### ML-02b. Breakout Detector: Two-Week Sustained Rise
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Definition**:
- **Target event**: Stock price rises ≥ X% (default 35%) within 10 trading days.
- **Start detection**: First day where the 10-day cumulative gain begins. Prior 5 days < 10% gain.
- **Minimum price**: $10.
- **Feature window**: 5–10 trading days before start.

May reveal that sustained rises correlate with different signals than explosive single-week moves
(e.g., earnings beat + analyst upgrades vs. squeeze setups).

**Acceptance criteria**:
- [ ] `BiWeeklyBreakoutStrategy` implements `ILabelStrategy`
- [ ] Excludes stocks < $10
- [ ] 10-trading-day window, configurable threshold (default 35%)
- [ ] Walk-forward AUC logged

---

### ML-02c. Breakout Detector: Consecutive-Up-Day Streak
**Type**: MODEL | **Effort**: M | **Priority**: P1 | **Status**: New

**Definition**:
- **Target event**: Stock has ≥ X consecutive up-days (default 8, configurable 8–10).
  An "up day" = Close > previous Close.
- **Start detection**: First green day after a period where at least 1 week had no more than
  2 consecutive up-days (the streak is "new").
- **Minimum price**: $10.
- **Feature window**: 5–10 trading days before the streak start.

Different signal profile — may correlate with accumulation, low-volume pre-breakout, improving fundamentals.

**Acceptance criteria**:
- [ ] `ConsecutiveRiseStrategy` implements `ILabelStrategy`
- [ ] Excludes stocks < $10
- [ ] Configurable streak length (default 8)
- [ ] Streak-start isolation (must follow a "calm" week)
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
