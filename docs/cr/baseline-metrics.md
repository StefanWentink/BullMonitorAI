# CR-0 Baseline Metrics

## Previous Baseline (2025-07-24)

| Metric | Value |
|---|---|
| **Warnings** | 466 |
| **Tests** | 26/26 pass |
| **S3776** | 70 |
| **CA1502** | 44 |
| **CA1506** | 14 |
| **S125** | 22 |
| **S1172** | 42 |
| **Duplicated static methods** | 21 groups |

---

## Current Baseline (2025-07-25)

**Date**: 2025-07-25  
**Branch**: `feature/architecture`  
**Build**: ✅ Success (168 warnings)  
**Tests**: 26/26 pass (BullMonitor.Data.Analysis.Tests)

---

## Warning Summary (168 total)

| Rule | Count | Category | Δ from baseline |
|---|---|---|---|
| S3776 | 38 | Cognitive complexity | -32 |
| S3358 | 34 | Ternary simplification | -24 |
| CA1502 | 24 | Cyclomatic complexity | -20 |
| S125 | 18 | Commented-out code (all StockScoringEngine) | -4 |
| S1172 | 16 | Unused parameters | -26 |
| S6608 | 6 | Collection expression | -2 |
| S2681 | 6 | Code block alignment | 0 |
| S1854 | 6 | Dead store | 0 |
| CA1506 | 6 | Class coupling (all StockAnalysisService) | -8 |
| S3267 | 4 | Loop simplification | -2 |
| S1481 | 4 | Unused local variable | new |
| S1199 | 2 | Nested code block | -2 |
| S3398 | 2 | Static member | new |
| S1066 | 2 | Merge if statement | new |

### Changes from previous baseline
- **Total warnings**: 466 → 168 (**-298**, -64%)
- **Structural complexity (S3776+CA1502+CA1506)**: 128 → 68 (-47%)
- **Dead code (S125+S1172)**: 64 → 34 (-47%)
- `[Obsolete]` fields: 0 (clean)
- `UseRingEngine` feature flag: 0 (clean)

## Complexity Hotspots (S3776 + CA1502)

| File | S3776 | CA1502 | LOC |
|---|---|---|---|
| StockScoringEngine.cs | 12 | — | 2158 |
| StockAnalysisService.cs | 10 | — | 1336 |
| PortfolioIntelligenceService.cs | 6 | — | 632 |
| FactorRingEngine.cs | 4 | — | 1107 |
| FourPillarEngine.cs | 2 | — | 2133 |
| StockDimensionExtensions.cs | 2 | — | — |
| StockNarrativeEngine.cs | 2 | — | — |

## Class Coupling (CA1506)

| File | Count |
|---|---|
| StockAnalysisService.cs | 6 |

## Dead Code Indicators

| Category | Items |
|---|---|
| `[Obsolete]` fields | 0 |
| `UseRingEngine` feature flag | 0 |
| S125 commented-out code | 18 (all in StockScoringEngine) |
| S1172 unused parameters | 16 (12 FourPillarEngine, 2 FactorRingEngine, 2 StockAnalysisService) |
| S1854 dead stores | 6 |
| S1481 unused locals | 4 |

## Duplication (21 groups)

| Method | Files |
|---|---|
| Build | MlTrainingDataQuery.cs, FeatureBuilder.cs, RingFeatureBuilder.cs |
| BuildRegime | FredProvider.cs, MacroImportService.cs |
| Compute | EdgarMetricsComputer.cs, FactorRingEngine.cs, FourPillarEngine.cs |
| ComputeDistributionDays | FactorRingEngine.cs, FourPillarEngine.cs |
| Create | FactorRingEngine.cs, StockScoringEngine.cs |
| CreateFailure | ProviderResult.cs, RatingData.cs, StockPriceData.cs, EarningsData.cs |
| ExtractLatestPrice | YahooFinanceBenchmarkProvider.cs, YahooFinanceProvider.cs |
| From | ProviderResult.cs, MlMissing.cs |
| InsiderRoleWeight | FourPillarEngine.cs, FeatureBuilder.cs |
| IsUnauthorized | YahooFinanceBenchmarkProvider.cs, YahooFinanceProvider.cs |
| Merge | ProviderResult.cs, TipRanksFundamentalsExtensions.cs |
| ParseDate | FinvizParsingExtensions.cs, ZacksParsingHelper.cs |
| ParseDecimal | FinvizParsingExtensions.cs, ZacksParsingHelper.cs |
| ParseLong | FinvizParsingExtensions.cs, ZacksParsingHelper.cs |
| ParseMarketCap | ZacksEarningsExtensions.cs, ZacksSnapshotExtensions.cs |
| ToDomainModel | FinraShortInterestExtensions.cs, FinraShortVolumeExtensions.cs, FinraThresholdListExtensions.cs |
| ToEntity | FinraDataExtensions.cs, FinvizDataExtensions.cs, StockPriceDataExtensions.cs, ZacksDataExtensions.cs |
| ToFundamentalsData | EdgarFundamentalsExtensions.cs, TipRanksFundamentalsExtensions.cs |
| ToLatestPrice | TipRanksPriceExtensions.cs, ZacksPriceExtensions.cs |
| ToPriceHistory | TipRanksPriceExtensions.cs, ZacksPriceExtensions.cs |
| ToRatingConsensus | TipRanksRatingExtensions.cs, ZacksRatingExtensions.cs |
| ToSnapshotData | FinvizSnapshotExtensions.cs, TipRanksSnapshotExtensions.cs, ZacksSnapshotExtensions.cs |

## Top 10 Files by LOC

| LOC | File |
|---|---|
| 2158 | StockScoringEngine.cs |
| 2133 | FourPillarEngine.cs |
| 1336 | StockAnalysisService.cs |
| 1326 | TipRanksPayloadDto.cs |
| 1296 | ScoringCurves.cs |
| 1107 | FactorRingEngine.cs |
| 707 | EdgarMetricsComputer.cs |
| 660 | FeatureBuilder.cs |
| 632 | PortfolioIntelligenceService.cs |
| 571 | StockAnalysisOptions.cs |

## Gate Status

- [x] Baseline document exists and updated
- [x] Build succeeds (168 warnings)
- [x] Tests pass (26/26)

→ **Proceed to CR-1: Dead Code**

---

## CR Run Results (2025-07-25)

### Summary

| Metric | Previous Baseline | After CR Run | Change |
|---|---|---|---|
| **Build warnings** | 466 | 214 | **-252 (-54%)** |
| **Tests** | 26/26 pass | 26/26 pass | ✅ |
| **S125 (commented-out code)** | 22 | 4 | -18 (rephrased docs) |
| **S1172 (unused params)** | 42 | 20 | -22 |
| **S1854 (dead stores)** | 6 | 0 | -6 |
| **S1481 (unused locals)** | 4 | 0 | -4 |
| **Architecture violations** | 1 (AddTransient) | 0 | -1 |
| **Naming violations (ct)** | 14 files | 0 | -14 |
| **Duplicated methods extracted** | — | 2 (YahooChartHelper) | ✅ |

### CR-1: Dead Code ✅
- Rephrased 9 documentation comments in `StockScoringEngine.cs` that triggered false S125 warnings
- Removed unused `data` parameter from `FourPillarEngine.ComputeFinancialHealth` and `ComputeCompetitivePosition`
- Removed unused `stalenessCutoff` parameter from `StockAnalysisService.ComputeRankedStocksAsync`
- Removed 2 dead `svrAcceleration` variable assignments in `StockScoringEngine.cs`
- Removed dead `analystCount` variable in `StockAnalysisService.GetMomentumWatchAsync`
- Removed 2 useless `convictionModifiers = []` initializers in `StockAnalysisService`

### CR-2: Architecture Violations ✅
- Changed `AddTransient` → `AddSingleton` for MediatR request handlers (all are stateless)
- Renamed `CancellationToken ct` → `cancellationToken` in 14 files:
  - `IScoreContributor` interface + 9 ML contributor implementations
  - `EdgarProviderBase`, `EdgarFundamentalsProvider`
  - `MlEndpoints`

### CR-3: Extract Duplications ✅
- Extracted `YahooChartHelper` with `ExtractLatestPrice` and `IsUnauthorized` from identical code in `YahooFinanceProvider` and `YahooFinanceBenchmarkProvider`
- Evaluated ParseDate/ParseDecimal/ParseLong duplicates → different implementations for different data sources (not true duplicates)
- Evaluated ComputeDistributionDays duplicates → different algorithms (O'Neil vs simplified)

### CR-4: Structural Changes ✅
- No god classes requiring immediate decomposition
- Scoring engines are large (2000+ LOC) but cohesive

### CR-5: Complexity Hotspots ✅
- PortfolioEndpoints has CC 20 and CC 16 methods — borderline, left as-is
- No methods with CC > 25 outside scoring engines

### CR-6: Remaining Warnings (deferred)
- **S6580** (34): Format provider for date/time parsing — requires careful review per call site
- **S2699** (54): Assert-less tests in RollingBacktestScenarios — these are scenario runners, not violations
- **S3776/CA1502** (114): Scoring engine complexity — inherent to domain
- **S3358** (58): Nested ternaries — stylistic, low risk

### Remaining FourPillarEngine S1172 (false positives)
The 6 "value is ignored" warnings for `quality`, `estimateEngine`, `growth`, `momentum` parameters are false positives — these parameters ARE used via local function closures, but the Sonar analyzer doesn't recognize this pattern.
