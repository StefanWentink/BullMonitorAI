# Code Metrics Baseline Report — Phase A

Generated: 2025-07-15 (updated after test cleanup)

## 1. Warning Summary (893 total warnings, down from 1,061 after removing test classes)

| Rule | Count | Category |
|---|---|---|
| CS8669 | 182 | Nullable annotations |
| S1244 | 104 | SonarAnalyzer: float equality |
| **S3776** | **72** | **Cognitive Complexity** |
| CA1861 | 62 | Constant arrays (mostly EF migrations — ignorable) |
| S3358 | 52 | Nested ternary expressions |
| CS0618 | 48 | Obsolete usage |
| **CA1502** | **46** | **Cyclomatic Complexity** |
| S1172 | 46 | Unused parameters |
| S6580 | 42 | Prefer `string.Contains(char)` |
| S125 | 26 | Commented-out code |
| S1199 | 22 | Nested code blocks |
| S2139 | 22 | Exception logging |
| **CA1506** | **16** | **Class Coupling** |
| S4487 | 14 | Unread private fields |

**Key insight:** 134 warnings are structural complexity (S3776 + CA1502 + CA1506). These are the primary targets.

---

## 2. Cognitive Complexity Hotspots (S3776, threshold ≥ 15)

| Score | Method | File |
|---|---|---|
| **72** | `ComputeConvictionModifiers` | `FactorRingEngine.cs:847` |
| **55** | `ComputeInsights` | `StockScoringEngine.cs:1682` |
| **45** | `GetPortfolioSummaryAsync` | `PortfolioEndpoints.cs:99` |
| **40** | `ComputeFundamentalDimension` | `StockScoringEngine.cs:1907` |
| **40** | *(method at line 203)* | `StockAnalysisService.cs:203` |
| **38** | *(method at line 256)* | `MlTrainingDataQuery.cs:256` |
| **38** | `ProactiveSwitchOpportunities` | `PortfolioIntelligenceService.cs:239` |
| **36** | `ComputePiotroski` | `EdgarMetricsComputer.cs:320` |
| **30** | *(dto mapping)* | `TipRanksPayloadDto.cs:921` |
| **28** | `Match` | `SectorIndustryMatcher.cs:104` |
| **26** | *(method at line 400)* | `StockAnalysisService.cs:400` |
| **25** | `ComputeAnalystConvictionDimension` | `StockScoringEngine.cs:595` |
| **25** | *(method)* | `StockPriceImportService.cs:119` |
| **22** | *(4 methods)* | `StockAnalysisService.cs`, `PortfolioIntelligenceService.cs`, `PortfolioEndpoints.cs` |

---

## 3. Cyclomatic Complexity Hotspots (CA1502, threshold > 25)

| CC | Method | Project |
|---|---|---|
| **96** | `ToSnapshotData` | `BullMonitor.Mine.TipRanks` |
| **89** | `ComputeConvictionModifiers` | `BullMonitor.Data.Analysis` |
| **77** | `ToRatingEntity` | `BullMonitor.Services.Stock` |
| **59** | `ComputeInsights` | `BullMonitor.Data.Analysis` |
| **58** | `Build` (EF model) | `BullMonitor.Data.EF` |
| **41** | `GetMomentumWatch` | `BullMonitor.Data.Analysis` |
| **40** | `ClassifyInvestmentProfile` | `BullMonitor.Data.Analysis` |
| **39** | `MapToDetail` | `BullMonitor.Data.Analysis` |
| **39** | `MergeExtended` | `BullMonitor.Mine.TipRanks` |
| **39** | `ComputePiotroski` | `BullMonitor.Data.Abstractions` |
| **36** | `GetPortfolioSummaryAsync` | `BullMonitor.Api` |
| **35** | `Build` (ML pipeline) | `BullMonitor.ML` |
| **35** | `ComputeSellAnalysis` | `BullMonitor.Data.Analysis` |
| **35** | `BuildPositionsAsync` | `BullMonitor.Data.Analysis` |
| **34** | `MapToSummary` | `BullMonitor.Data.Analysis` |
| **34** | `GetSnapshot` | `BullMonitor.Mine.TipRanks` |
| **32** | `ComputeFundamentalDimension` | `BullMonitor.Data.Analysis` |
| **32** | `EvaluateThesis` | `BullMonitor.Data.Analysis` |
| **32** | `ApplyBaselineFallbackAsync` | `BullMonitor.Data.Analysis` |
| **27** | `Compute` | `BullMonitor.Data.Analysis` |

---

## 4. Class Coupling Hotspots (CA1506, threshold > 40)

| Coupling | Type/Method | Project |
|---|---|---|
| **101** | `StockAnalysisService` (class) | `BullMonitor.Data.Analysis` |
| **68** | `TrainAndSaveAsync` (method) | `BullMonitor.ML` |
| **65** | `TrainAndSaveAsync` (method) | `BullMonitor.ML` |
| **62** | `GetSnapshot` (method) | `BullMonitor.Mine.TipRanks` |
| **51** | `MapToDetail` (method) | `BullMonitor.Data.Analysis` |
| **45** | `GetMomentumWatch` (method) | `BullMonitor.Data.Analysis` |
| **43** | `GetMlLeaderboard` (method) | `BullMonitor.Data.Analysis` |

---

## 5. Largest Source Files (excluding migrations)

| LOC | File | Notes |
|---|---|---|
| 1919 | `StockScoringEngine.cs` | Legacy engine + ring engine in one file |
| 1372 | `FourPillarEngine.cs` | Four-pillar computation |
| 1168 | `StockAnalysisService.cs` | Orchestration service — **class coupling 101** |
| 1012 | `TipRanksPayloadDto.cs` | DTO mapping (CC 96 in `ToSnapshotData`) |
| 987 | `ScoringCurves.cs` | Static curve definitions |
| 956 | `FactorRingEngine.cs` | Factor ring computation — **CC 89** |
| 566 | `FeatureBuilder.cs` | ML feature construction |
| 551 | `PortfolioIntelligenceService.cs` | Portfolio analysis |
| 534 | `EdgarMetricsComputer.cs` | Piotroski score (CC 39) |

---

## 6. Feature Flag Debt

| File | `UseRingEngine` refs | Notes |
|---|---|---|
| `StockAnalysisService.cs` | **8** | Dual-path branching throughout |
| `StockAnalysisOptions.cs` | 2 | Flag definition |
| `FactorRingEngine.cs` | 1 | Guard check |
| `IStockScoringEngine.cs` | 1 | Interface member |
| `AnalysisEndpoints.cs` | 1 | Endpoint toggle |
| `StockDetailResult.cs` | 1 | Response model |

**Total: 14 references across 6 files.** Removing this flag (backlog #13) would eliminate 8 conditional branches in `StockAnalysisService` alone.

---

## 7. Obsolete Field Debt

| File | `[Obsolete]` count |
|---|---|
| `StockScoreHistory.cs` | 8 |
| `StockScoreSnapshotService.cs` | 2 (+ `#pragma warning disable CS0618`) |

These generate 48 CS0618 warnings throughout the build (down from 82 after test removal).

---

## 8. Complexity by Project

| Project | S3776+CA1502+CA1506 warnings |
|---|---|
| **BullMonitor.Data.Analysis** | **74** |
| BullMonitor.ML | 12 |
| BullMonitor.Api | 10 |
| BullMonitor.Mine.TipRanks | 10 |
| BullMonitor.Services.Stock | 10 |
| BullMonitor.Data.Abstractions | 6 |
| BullMonitor.Data.EF | 4 |
| Others | < 4 each |

**BullMonitor.Data.Analysis owns 51% of all complexity warnings.**

---

## 9. Top 10 Refactoring Targets (Ranked by Impact)

| Rank | Target | CC | Cog | Coupling | Why |
|---|---|---|---|---|---|
| 1 | `StockAnalysisService` | — | 40+ | **101** | God class: 1168 LOC, 8 `UseRingEngine` branches, orchestrates everything |
| 2 | `FactorRingEngine.ComputeConvictionModifiers` | **89** | **72** | — | Single method: CC 89, cognitive 72. Must be split. |
| 3 | `ToSnapshotData` (TipRanks) | **96** | 30 | — | Null-coalescing mapping of ~80 fields. Extract to builder. |
| 4 | `StockScoringEngine.ComputeInsights` | 59 | **55** | — | 1919 LOC file; legacy + ring in one class |
| 5 | `ToRatingEntity` | **77** | — | — | DTO→Entity mapper with 77 branches |
| 6 | `PortfolioEndpoints.GetPortfolioSummaryAsync` | 36 | **45** | — | Endpoint handler doing too much business logic |
| 7 | `ComputePiotroski` | 39 | 36 | — | 9-check financial test; extract sub-checks |
| 8 | `MapToDetail` | 39 | — | 51 | High coupling mapper |
| 9 | `PortfolioIntelligenceService` | 35 | 38 | — | Multiple 20+ cognitive methods |
| 10 | `MlTrainingDataQuery` | — | 38 | — | Complex query builder |

---

## 10. Duplication Analysis — Structural Clones

### 10a. Utility Methods Duplicated Across Files

| Method | Duplicated in | Fix |
|---|---|---|
| **`OlsSlope`** | `StockScoringEngine`, `FourPillarEngine`, `EdgarMetricsComputer`, `VelocityComputer` (4×) | Extract to `MathUtilities` static class in `BullMonitor.Common` |
| **`CalculateConsensusRating`** | `FmpRatingExtensions`, `YahooQuoteSummaryResultExtensions` (2×) | Extract to `ConsensusHelper` in `Mine.Abstractions` |
| **`DetermineRatingAction`** | `FmpRatingExtensions`, `YahooQuoteSummaryResultExtensions` (2×) | Same — `ConsensusHelper` |
| **`NormalizeConsensusLabel`** | `TipRanksRatingExtensions`, `TipRanksSnapshotExtensions` (2×) | Single location in `TipRanksRatingExtensions` |
| **`ParseDate` / `ParseDecimal` / `ParseLong`** | `FinvizParsingExtensions`, `ZacksParsingHelper` (2×) | Extract to `ParsingHelper` in `Mine.Abstractions` |
| **`ParseMarketCap`** | `ZacksEarningsExtensions`, `ZacksSnapshotExtensions` (2×) | Single location in Zacks shared helper |
| **`TryParseDate`** | `TipRanksDividendExtensions`, `TipRanksHedgeFundExtensions`, `TipRanksOptionsActivityExtensions` (3×) | Extract to `TipRanksDateHelper` |
| **`ToLatestPrice`** | `FmpHistoricalPriceExtensions`, `TipRanksPriceExtensions`, `ZacksPriceExtensions` (3×) | Common price mapping extension |
| **`ToPriceHistory`** | `TipRanksPriceExtensions`, `ZacksPriceExtensions` (2×) | Common price mapping extension |
| **`ToRatingConsensus`** | `FmpRatingExtensions`, `TipRanksRatingExtensions`, `YahooExtensions`, `ZacksRatingExtensions` (4×) | Shared `RatingConsensusMapper` |
| **`ToRatingEvents`** | `FmpRatingExtensions`, `TipRanksRatingExtensions`, `YahooExtensions` (3×) | Shared mapper |
| **`ExtractLatestPrice` / `IsUnauthorized`** | `YahooFinanceBenchmarkProvider`, `YahooFinanceProvider` (2×) | Extract to shared Yahoo base or helper |
| **`ComputeDistributionDays`** | `FactorRingEngine`, `FourPillarEngine` (2×) | Single location |

**Total: 15+ methods duplicated across 2–4 files each.**

### 10b. Import Service Structural Duplication

Four import services (`FmpRatingImportService`, `ZacksRatingImportService`, `FinvizSnapshotImportService`, `YahooRatingImportService`) are **structurally identical** — same constructor shape, same `BuildRequestAsync` and `ToEntity` pattern, 37 LOC each. The only differences are:
- The generic type parameters (`FmpData`/`FmpRating` vs `ZacksData`/`ZacksRating` etc.)
- The `ToEntity` extension method called

This is correct use of `RatingImportServiceBase<TData, TEntity>` (template method pattern). **Not a duplication problem** — the base class handles the skeleton. `TipRanksRatingImportService` is the only variant with additional logic (`AlsoSync` for price history).

### 10c. Scoring Engine Static File Overlap

| File | Static Methods | LOC | Role |
|---|---|---|---|
| `StockScoringEngine.cs` | 46 | 1919 | Legacy + ring-era scoring |
| `FourPillarEngine.cs` | 44 | 1372 | Four-pillar computation |
| `FactorRingEngine.cs` | 23 | 956 | Factor ring with ConvictionScore |
| `ScoringCurves.cs` | 58 | 987 | Curve definitions |

These 4 files total **5,234 LOC** of pure static scoring logic. Shared methods (`OlsSlope`, `ComputeDistributionDays`) should be extracted. The `StockScoringEngine` legacy path should be removed (#13).

---

## 11. Structural Improvement Opportunities

### 11a. Missing Abstractions — Extract to Shared Utilities

| New Class | Location | Methods to Extract |
|---|---|---|
| `MathUtilities` | `BullMonitor.Common` | `OlsSlope`, `WeightedAverage`, `Percentile` |
| `ParsingHelper` | `BullMonitor.Mine.Abstractions` | `ParseDate`, `ParseDecimal`, `ParseLong`, `ParseMarketCap` |
| `ConsensusHelper` | `BullMonitor.Mine.Abstractions` | `CalculateConsensusRating`, `DetermineRatingAction`, `NormalizeConsensusLabel` |
| `TipRanksDateHelper` | `BullMonitor.Mine.TipRanks` | `TryParseDate` (3 copies) |
| `PriceMappingExtensions` | `BullMonitor.Mine.Abstractions` | `ToLatestPrice`, `ToPriceHistory`, `ToStockPrices` (shared interface) |

### 11b. God Class Decomposition — `StockAnalysisService`

`StockAnalysisService` (1168 LOC, coupling 101) mixes:
- Ranked stock queries → extract `RankedStockQuery`
- Detail mapping → extract `StockDetailMapper`
- Summary mapping → extract `StockSummaryMapper`
- Momentum watch → extract `MomentumWatchService`
- ML leaderboard → move to `MlService`
- `UseRingEngine` branching → remove (#13)

### 11c. Endpoint Business Logic Extraction

`PortfolioEndpoints.GetPortfolioSummaryAsync` (CC 36, cognitive 45) contains:
- Transaction grouping, P&L calculation, EUR conversion, unrealized gain/loss
- Should be extracted to `PortfolioSummaryService` in `BullMonitor.Data.Analysis`

### 11d. Scoring Engine File Consolidation (post-#13)

After removing the legacy path:
- `StockScoringEngine.cs` should contain only the ring-engine `Compute` entry point
- `FourPillarEngine.cs` handles pillar computation
- `FactorRingEngine.cs` handles ring aggregation + conviction
- Shared helpers (`OlsSlope`, `ComputeDistributionDays`) move to `MathUtilities`

---

## 12. Quick Wins (Low Effort, High Noise Reduction)

| Action | Warnings eliminated | Effort |
|---|---|---|
| Remove `UseRingEngine` flag (#13) | ~10 CC + 8 branches | Medium |
| Remove `[Obsolete]` fields + migration (#13) | 48 CS0618 | Medium |
| Extract `OlsSlope` to `MathUtilities` | 3 duplications | Trivial |
| Extract `CalculateConsensusRating`/`DetermineRatingAction` | 4 duplications | Trivial |
| Extract `ParseDate`/`ParseDecimal`/`ParseLong` | 6 duplications | Small |
| Extract `TryParseDate` (TipRanks) | 2 duplications | Trivial |
| Extract `ComputeConvictionModifiers` into sub-methods | 2 warnings (CC 89, Cog 72) | Small |
| Move `GetPortfolioSummaryAsync` logic to service | 1 warning (CC 36, Cog 45) | Small |
| Add `string.Contains(char)` overloads | 42 S6580 | Trivial |
| Remove commented-out code | 26 S125 | Trivial |
| Remove unused locals/params | 54 (S1481+S1172) | Trivial |
