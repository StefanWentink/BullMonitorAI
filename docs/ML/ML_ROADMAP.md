# ML Roadmap

**Epic**: E-07 ML Model Training & Validation  
**Status**: Infrastructure complete — scenario development phase  
**Last updated**: 2026-05-12

---

## Current State

The ML infrastructure is fully operational with 9 `IScoreContributor` implementations,
20+ `ILabelStrategy` variants, walk-forward training via `RisePredictionTrainer` and
`RingOutcomeTrainer`, and `MlModelRegistry` for model discovery.

- ✅ FastTree + LightGBM trainers with walk-forward validation
- ✅ 9 contributors: ForwardMomentum, ExplosiveGains, PennyCohort, RingOutcome, ScoreAnomaly, etc.
- ✅ 20+ label strategies covering absolute return, market-relative, consensus momentum, earnings, squeeze, etc.
- ✅ Ensemble blending (3-checkpoint averaging)
- ✅ Model registry with AUC gating (InferenceMinAuc = 0.72)
- ✅ Recency weighting (half-life 90d)

## What's Missing

1. **No per-scenario enable/disable** — stale strategies clutter training runs
2. **No breakout detection** — the highest-value question ("what precedes an explosive rise?") is unasked
3. **No pre-breakout signal analysis** — even when models train, we can't explain *why*
4. **Existing strategies not tracked** — EarningsCatalyst, Squeeze, ConvictionDecay exist as code but aren't in the backlog
5. **No model staleness monitoring** — enabled models silently degrade, disabled ones stay forgotten

## Data Availability

| Source | First Snapshot | What It Provides for ML |
|---|---|---|
| Prices, EDGAR, FINRA | Jan 2025 | OHLCV, fundamentals, short interest — sufficient for breakout detection |
| TipRanks snapshots | ~Apr 1 2026 | SmartScore, consensus, insider, sentiment — enriches feature vectors |
| TipRanks deltas | ~Apr 8 2026 | Score trajectories, consensus drift |
| Zacks snapshots | ~Apr 1 2026 | Rank, EPS estimates, earnings dates |
| Finviz snapshots | ~May 1 2026 | RSI, SMA, volume profile, sector performance |
| Score history | Jan 2025 | Pillar scores, velocities (weekly cadence) |

**Implication**: Breakout detection (ML-02*) can start from Jan 2025 using price + EDGAR + FINRA.
Feature vectors get richer after Apr 2026 when TipRanks/Zacks/Finviz snapshots become available.
Models improve automatically as history grows.

## Phases

### Phase A — Operational Control (ML-01)
Enable/disable scenarios in config. Stop training stale models during active development.

### Phase B — Breakout Detection (ML-02a/b/c)
Train classifiers to predict explosive price moves. Three horizons:
single-week (25%+), two-week (35%+), consecutive-up-day streak (8+).

### Phase B+ — Event-Driven Models (ML-07, ML-08)
Earnings catalyst and squeeze setup predictors. Both have existing label strategy code
and available data (EDGAR EPS since Jan 2025, FINRA short interest since Jan 2025).
Highly actionable — directly answer "buy before earnings?" and "is this a squeeze setup?"

### Phase C — Signal Analysis & Monitoring (ML-03, ML-11)
Extract feature importance from breakout models. Generate statistical profiles
of pre-breakout conditions. Monitor model staleness and AUC drift.
Feed insights back into scoring engine design.

### Phase D — Sell Signals & Extensions (ML-04/05/06/09/10)
Reversal detection, score decay predictor, sector-relative breakouts,
volume-confirmed breakouts, analyst upgrade cascade.
