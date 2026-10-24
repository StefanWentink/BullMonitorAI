# Scoring V3 – Phase 0 Audit Findings

Status: **Gate 0 FAILED (data integrity)**. Stop and discuss before Phase 1.

## Findings

| # | Severity | Finding | Location |
|---|---|---|---|
| 1 | Critical | Look-ahead: many includes have only a lower date bound and no `<= upper`, so with `OrderByDescending(Date).Take(n)` the newest (future) rows win. Affects HedgeFundActivities, OptionsActivities, AnalystRatings, ShortInterests, InsiderTransactions, InsiderMonthlySummaries, MediaCoverages, BloggerPosts, Kpis, Dividends, Buybacks, QuarterlyRatios, DrugPipelineEntries, EarningsRecords. | `StockAnalysisQuery.BuildIntervalQuery` |
| 2 | Critical | EDGAR filter uses `PeriodEnd`/`PeriodStart`, not a filing date; `PeriodEnd > upper` is not excluded. `EdgarFundamental.Date` is the sync date, not the filing date, so no point-in-time filter is possible without a filed-date column. | `EdgarFundamental`, `BuildIntervalQuery` |
| 3 | High | Survivorship: universe is `Stock.IsActive` (current flag), so delisted names are absent historically. | `BuildIntervalQuery` |
| 4 | High | Returns use `StockPrice.Close` although `AdjustedClose` exists; splits create fake returns (outliers like +8012% hidden by winsorizing). | `BacktestQueryService`, `SkipPeriodQueryService`, `StockAnalysisQuery.GetPriceAnchors` |
| 5 | High | `StockScoreHistory` is backfilled through the same leaking query, so velocities and leaf analyses inherit the leakage. | `StockScoreSnapshotService.SnapshotDateAsync` |
| 6 | Medium | Leaf/skip-period tests exclude stocks with `IsKnown == false` today (current-state filter). | `SkipPeriodQueryService.LoadMondaySnapshots` |
| 7 | Medium | Horizons are calendar days (+7/+14/+30), first close on/after target; overlapping weekly samples. | `BacktestQueryService` |
| 8 | Low | Top-N takes 2xN before the forward-price filter, so effective ranks shift. | `BacktestEngine` |

Price-based features (Prices `<= upper`, ZacksRatings, TipRanksRatings, ConsensusSnapshots, ShortVolumeDaily, Finviz) are bounded correctly.

## Implication
Momentum/price leaves are likely valid; non-price leaves (analyst, insider, options, hedge fund, earnings, fundamentals) are untrustworthy until fixed. Existing headline numbers are not a trustworthy baseline.

## Proposed fixes (need approval; each followed by rerun of reference scenarios)
1. Add `<= upper` to every time-series include (bounded changes in `BuildIntervalQuery`).
2. Persist EDGAR filing date (`Filed`) and filter on it; until then exclude EDGAR from validation.
3. Use `AdjustedClose` for returns.
4. Survivorship: report count of stocks with last price < reference+30d; decide on handling.
5. Re-backfill `StockScoreHistory`, rerun reference scenarios, record deltas vs old baseline as new Gate 0 reference.
