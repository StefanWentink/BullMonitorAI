# Breakout Fingerprint Research — Summary

**Date**: 2025-07-14  
**Method**: Cross-sectional quintile affinity analysis  
**Raw data**: `tst/docs/BacktestResults/Breakout/` (18 CSV files)

---

## Methodology

1. **Event detection**: Daily ≥10/15/20/25%, Weekly ≥20/25/30%, Win streaks 8/12 days
2. **Filters**: $20 minimum price, $5 minimum dollar move, price-scaled thresholds, lottery filter
3. **Universe**: All stocks with StockScoreHistory snapshots; SPY always included
4. **Comparison**: On each breakout day, compare the breakout stock's leaf scores against ALL stocks scored on that same date (cross-sectional)
5. **Metric**: "Lift" = fraction of breakout stocks in top-quintile ÷ expected 20%

## Key Findings — Tier 1 (4×+ lift)

| Signal | Lift | Interpretation |
|---|---|---|
| **AllSellAbsence** | 4.5× | Zero sell ratings = strongest pre-breakout signal |
| **SellDeclineTrend** | 4.5× | Sell count actively declining = bears capitulating |
| **DividendConsistency** | 4.0× | Consistent dividend = financial health signal |
| **ZacksRank** (1-2) | 3.4–4.3× | Strong estimates = fundamental tailwind |

## Key Findings — Tier 2 (2–3× lift)

| Signal | Lift | Interpretation |
|---|---|---|
| **NewsBuzzRatio** (LOW) | 2.5× | Under-the-radar = discovery upside (inverted!) |
| **PTCoverage** | 2.5× | Well-covered = institutional quality |
| **InsiderBuyersCount90D** | 2.3× | Multiple insiders buying = skin in the game |
| **RsiPosition** (40-65) | 2.2× | Sweet spot: momentum without overextension |
| **EpsBeatRate8Q** | 2.2× | Proven execution over 2 years |
| **RevenueBeatRate4Q** | 2.0× | Top-line growing faster than expected |
| **RsRating** | 2.0× | Relative strength vs universe |
| **MarketCap** (mid-cap) | 2.0× | Sweet spot: enough liquidity, enough upside |

## Delta Signals (small N but high lift)

| Signal | Lift | N |
|---|---|---|
| **AiScoreDelta** | 4.3× | Small |
| **ZacksRankDelta** | 3.8× | Small |
| **PTDelta** | 2.5× | Medium |

## Confirmed Noise

| Signal | Lift | Action |
|---|---|---|
| **ShortVolumeRatio** | ~1.0× | Demoted to 0.10 weight (from 0.30) |

## Actions Taken

1. Weight redistribution in `ScoringEngineV2.cs` (see ADR-001)
2. GemBoost registry expanded with breakout-validated signals
3. `StockNarrativeEngine` → `GenerateBreakoutReadiness()` method added
4. "Breakout Leaders" tab on dashboard (client-side computation)
5. Breakout chip on command centre score cards
