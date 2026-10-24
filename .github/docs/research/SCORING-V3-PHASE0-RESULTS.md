# Scoring V3 – Phase 0 Results (post-fix re-run)

Date: 2026-10-24. Fixes applied 2026-10-23 (see `SCORING-V3-PHASE0-AUDIT.md`): `<= upper` bounds on time-series includes, `AdjustedClose` for returns and RS anchors. `StockScoreHistory` fully re-backfilled (`overwrite: true`), then 5 scenarios re-run (85 min, 5/5 passed).

Pre-fix results are preserved in `docs/BacktestResults_v2Engine_preFix` and `tst/docs/BacktestResults_v2Engine_preFix`.

## Gate 0 verdict
Reproduction within ±0.3% **not met**, for the expected reason: data was leaking and splits were unadjusted. New values are the **V3 baseline**.

## Headline scenarios (top 20, weekly, 26 weeks)

| Scenario | Excess 30d old | Excess 30d new | Hit 30d old → new | Top 10% old → new |
|---|---|---|---|---|
| RelativePositioning | +7.82% | +7.50% | 56.5 → 54.3 % | 25.2 → 23.9 % |
| ConvictionScore | +5.80% | +4.85% | 58.3 → 55.7 % | 18.7 → 17.2 % |
| VelocityAdjustedScore | +3.91% | +4.65% | 55.4 → 56.1 % | 15.0 → 16.7 % |

- RelativePositioning remains strongest; ConvictionScore lost ~1 pt (part of earlier edge was leakage).
- VelocityAdjusted change is within noise (tie rate 47%).
- Effect of the `<= upper` fix vs `AdjustedClose` is not separated.

## Leaf analysis (4-week quintile spread)
- **Unchanged (robust):** PerfYear +6.49→+6.48, Momentum12M, PriceVsSma200, PerfHalfYear/Perf6MRanking, FiftyTwoWeekRangePosition, RangePosition52W, PerfQuarter/PerfRanking.
- **Collapsed (were leakage or lost history):** PTRaiseRatio30D (was #2, +7.99%), HedgeFundSharesChange, UpDayBias, GrossMarginTrend, MediaBearishAbsence. Insider leaves N fell from ~140k to ~60; QualityWeightedConsensus N 172k → 247.
- **Ignore:** new top entries with N 27–63 (ProximityBoost, RecentInsiderBuy30D, VolumeAnomaly, UpgradeRatio90D) are noise.
- Skip-period: price/momentum leaves still PREDICTIVE; ZacksRank, MarketCap near-identical; static fundamentals (RdToRevenue, TangibleBookPerShare, QuickRatio) still positive but unverified for independent value (likely size/sector proxies).

## Conclusions
1. Only price/volume-derived signals have long, trustworthy point-in-time history; momentum is not a leakage artefact.
2. Analyst, insider, options, hedge-fund, media, short-interest data cannot be backtested over 2025+ (no point-in-time history). Small N does not mean "does not predict".
3. **Action: snapshot these sources daily from now on** so they become testable.
4. EDGAR needs a filing date (`Filed`) for point-in-time use; until then exclude from validation.

## Open items
- `Prices` include in `BuildIntervalQuery` still uses `Close` (feature side, production scoring) – decision pending.
- `QuarterlyRatios`, `DrugPipelineEntries` still unbounded by date.
- Separate effect of both fixes (optional A/B run).
- Fase 1 starts price/volume-only.
