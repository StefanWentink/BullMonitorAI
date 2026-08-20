# ADR-003: Velocity/Acceleration Leaf Experiment & Weight Correction (August 2026)

**Date**: 2026-08-20  
**Status**: Accepted  
**Deciders**: Stefan Wentink  
**Context**: Targeted experiment adding velocity/acceleration variants to 4 confirmed-strong level signals that previously lacked a trend counterpart, followed by skip-period leaf quintile backtest validation (150K+ observations, 12-week horizon).

---

## Context

Following the July 2026 sentiment-momentum and score-delta work (`SmartScoreDelta`, `ZacksRankWeeklyDelta`, `SentimentVelocity14D`, etc.), a systematic sweep of `GemBoostRegistry` and `ScoringEngineV2` was performed to identify remaining **level-only** signals — proven strong in prior backtests but with no velocity/acceleration leaf — that might benefit from the same "is it improving" treatment already validated elsewhere in the engine.

Four candidates were identified and implemented as new leaves:

| New Leaf | Subpillar | Pillar | Hypothesis |
|---|---|---|---|
| `EpsBeatMagnitudeTrend` | EarningsMomentum | SignalMomentum | Within an active beat streak, is the beat *magnitude* itself growing (not just streak count)? |
| `CoverageBreadthDelta` | MarketPosition | RelativePositioning | Is analyst coverage count itself expanding (new-analyst discovery)? |
| `QualityWeightedConsensusDelta` | AnalystConsensus | CurrentSignal | Is quality-weighted analyst consensus itself improving (90d vs prior 90d)? |
| `FinraShortChangeAcceleration` | ShortMomentum | SignalMomentum | Is the FINRA short-position change itself accelerating (2nd derivative)? |

A backfill of `StockScoreHistory` was run with `overwrite=true` to populate these new leaves across historical Mondays, followed by `LeafExtraction_SmokeTest` and the full `LeafQuintileAnalysis` skip-period backtest (`SkipPeriodLeafBacktestEngine`, 4-week delta lookback, standard 4/8/12w horizons).

---

## Results

| Leaf | Observation Count | 12w Spread | 12w Monotonicity | Verdict |
|---|---|---|---|---|
| `CoverageBreadthDelta` (Level) | 153,445 | **+0.0227** | 0.75 | Real signal, but **inverted** vs. hypothesis |
| `QualityWeightedConsensusDelta` | 48,481 | +0.0058 (Q1>Q5) | 0.75 | Weak, negligible magnitude |
| `FinraShortChangeAcceleration` | 153,445 | −0.0008 | 0.25 (worse than random) | Confirmed noise |
| `EpsBeatMagnitudeTrend` | 0 | n/a | n/a | Insufficient data — condition too rare (active streak ≥3 quarters with computable trend) |

### Key finding: `CoverageBreadthDelta` sign was backwards

The strongest result of this experiment. Rising analyst coverage (`recentCoverage90 > priorCoverage90`) was assumed bullish (new-analyst discovery = pre-momentum tell), but the data shows the **opposite**: Q1 (declining/flat coverage) outperformed Q5 (rising coverage) at all horizons, most cleanly at 12w. Likely explanation: by the time new analysts initiate coverage, the momentum thesis is already priced in; stable/mature coverage indicates an established, less crowded position that still has room to run.

---

## Decisions

### 1. `QualityWeightedConsensusDelta` — zeroed

- Weight: 0.04 → **0.00**
- `BestBuyDominance` restored to its original 0.12 (budget returned)
- Rationale: weak and diminishing spread with horizon; not a genuine forward signal at current sample size (48K obs, smaller than most leaves due to `AnalystSuccessRate` field sparsity).

### 2. `CoverageBreadthDelta` — sign flipped, weight unchanged

- Changed `Sigmoid(...)` → `InverseSigmoid(...)` on the raw coverage-count delta
- Weight stays at 0.05
- Rationale: real, monotonic signal (mono=0.75, 12w spread 0.0227) once corrected for direction. This is a genuine addition to `MarketPosition` going forward.

### 3. `FinraShortChangeAcceleration` — zeroed

- Weight: 0.10 → **0.00**
- `FinraShortChange` restored to its original 0.70
- Rationale: confirmed noise at every horizon; monotonicity actively degrades with longer horizons (0.50 → 0.25), meaning the signal gets *less* reliable the longer you hold, the opposite of what a real signal should do.

### 4. `EpsBeatMagnitudeTrend` — kept at low weight, marked unevaluated

- Weight stays at 0.05 (funded by trimming `RevenueGrowthAccel6Q` 0.15→0.10, unchanged from initial implementation)
- Rationale: the backtest engine produced **zero quintile rows** for this leaf — the condition (active beat streak ≥3 quarters with a computable OLS slope) is too rare in the current data window to evaluate. Not rejected, not confirmed. Re-run the leaf backtest in a future quarter once more earnings history accumulates across the universe.

---

## Lessons Learned

1. **A strong level signal's "obvious" trend direction is not a safe assumption.** Both `CoverageBreadthDelta` and (less clearly) `QualityWeightedConsensusDelta` violated intuition. Every new velocity/delta leaf must be backtested before being trusted, exactly like every other leaf in this engine — no exceptions for "should logically work."
2. **Rare-condition leaves need a data-sufficiency check before backtesting.** `EpsBeatMagnitudeTrend`'s precondition (active streak ≥3) filtered out nearly the entire universe. Future conditional leaves should be checked against expected observation count before committing engineering time to a backtest run.
3. **The existing evidence-based leaf lifecycle continues to work well**: implement → backfill → smoke test → quintile backtest → weight/sign correction → document in an ADR. This is now the fourth iteration of this exact cycle (following ADR-002, the SkipPeriod Aug11 revision, and the July 2026 sentiment work) and should remain the standard workflow for any new leaf.

---

## Next Steps / Further Improvements Planned

See the companion section in `.github/skills/scoring-engine/SKILL.md` (or `BACKTEST-FINDINGS.md`) for the live backlog. Priorities identified during this session:

1. **Re-run `EpsBeatMagnitudeTrend` in Q4 2026** once more earnings quarters have accumulated — current data window is too young for its 3-quarter minimum precondition.
2. **Investigate why `CoverageBreadthDelta` inverts** — is this purely an efficient-market/information-diffusion effect, or a proxy for something else (e.g. sell-side initiations cluster after a stock has already run)? Consider decomposing "coverage growth after a run-up" vs. "coverage growth on a quiet stock" as two different leaves.
3. **Revisit `QualityWeightedConsensusDelta` with a longer or shorter window.** 90d-vs-prior-90d may be too slow to catch real inflections, or too noisy given `AnalystSuccessRate` sparsity (only 48K obs vs. 153K for FINRA/coverage leaves built on more complete data). Try a 30d-vs-prior-30d variant before fully abandoning the concept.
4. **Apply the same rare-condition data-sufficiency check retroactively** to any other conditional leaves already in the engine (e.g. `SellDeclineTrend`, `PreEarningsVolumeAnomaly`) to confirm their backtest sample sizes are still adequate as the universe and time window grow.
   - ✅ **Done 2026-08-20**: `SellDeclineTrend` has 107K-116K obs (sample size fine; mono=0.50 unconditionally matches prior documented finding — event-conditional signal, weak as always-on leaf, correctly treated as a "characteristic signal" exception). `PreEarningsVolumeAnomaly` leaves (`VolumeAnomaly`/`UpDayBias`/`ProximityBoost`) still only 40-81 observations with erratic/flipping quintile results — confirmed the existing 0.01 weight cage (set 2026-07-13) remains correct. No weight changes needed; comment updated in `ScoringEngineV2.cs` to record the re-check.
5. **Consider backfilling `StockScoreHistory` with corrected weights** if a large-scale re-evaluation of live rankings is ever needed — current historical rows retain the pre-correction (wrong-signed / overweighted) leaf values in their JSON breakdowns, which is acceptable for now since `FinalScore` in those rows reflects the code version active at snapshot time, but should be noted if doing longitudinal analysis across this boundary date (2026-08-20).
