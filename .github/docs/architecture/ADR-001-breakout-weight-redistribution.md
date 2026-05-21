# ADR-001: Breakout-Informed Weight Redistribution

**Status**: Accepted  
**Date**: 2025-07-14  
**Deciders**: Stefan + Copilot  

## Context

The breakout fingerprint backtest (cross-sectional, $20 min price, price-scaled thresholds, lottery-filtered) produced empirical lift measurements for all scoring leaves. Some leaves showed 4.5× lift (breakout stocks are 4.5× more likely to be in the top quintile on that leaf), while others showed ~1.0× (no signal).

## Decision

Redistribute leaf weights within sub-pillars based on empirical lift, without changing pillar-level weights or architecture.

### Key Changes
| Sub-pillar | Leaf | Old → New | Empirical Lift |
|---|---|---|---|
| AnalystConsensus | AllSellAbsence | 0.14 → 0.24 | 4.5× |
| AnalystConsensus | BestSellAbsence | 0.14 → 0.24 | 4.5× |
| ConsensusMomentum | SellDeclineTrend | 0.20 → 0.35 | 4.5× |
| ShareholderReturns | DividendConsistency | 0.24 → 0.30 | 4.0× |
| CompositeScores | ZacksRank | 0.45 → 0.55 | 3.4× |
| InsiderPosition | InsiderBuyersCount90D | 0.00 → 0.30 | 2.3× |
| EarningsMomentum | BeatStreak | 0.25 → 0.30 | 2.2× |
| ShortInterest | ShortVolumeRatio5D | 0.30 → 0.10 | ~1.0× (noise) |

### Conviction Leaders Composite
Changed from `Overall×0.55 + Analyst×0.20 + Momentum×0.15` to `Overall×0.70 + Analyst×0.12 + Momentum×0.10`.

## Consequences

- Scores will shift on next recalculation — stocks with zero sells + declining sell trend will score higher
- ShortVolumeRatio effectively demoted to noise-level signal
- Conviction Leaders ranking now more strongly correlated with Overall Score
- No architectural change — same sub-pillars, same pillar structure

## Evidence

- Backtest: 3,757 daily breakout events, 1,228 win-streak events
- Cross-sectional methodology (P80 threshold from all stocks on same date)
- Lottery filter excluded stocks with >4 positive + 25% crash ratio
- All findings in `tst/docs/BacktestResults/Breakout/` (18 CSV files)
