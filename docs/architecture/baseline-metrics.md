# Code Metrics Baseline Report — Phase A

Generated: 2025-07-15 (updated after CR Round 2 completion on 2025-07-18)

## 1. Warning Summary

| Metric | Pre-CR (R1 baseline) | Post-R1 | Post-R2 | Post-R3 | Total Δ |
|---|---|---|---|---|---|
| **Total warnings** | 893 | 777 | 235 | 209 | −684 (−77%) |
| **Structural complexity (S3776+CA1502+CA1506)** | 134 | 120 | 120 | 120 | −14 |
| **Top cognitive complexity** | 72 | 38 | 38 | 38 | −34 |
| **Feature flag branches** | 14 | 0 | 0 | 0 | Eliminated |
| **Duplicated methods** | 8+ | 0 | 0 | 0 | Eliminated |
| **Dead projects** | 0 (FMP removed) | 0 | 0 | 0 | — |
| **Dead DB tables** | 2 (FmpRatings, YahooRatings) | 2 | 0 | 0 | Dropped via migration |

### Round 2 Changes
- **CR-1**: Removed `AppendContributorDimensionsAsync` no-op method
- **CR-2**: Inlined 8 wrapper methods (3× TryParseDate, 2× NormalizeConsensusLabel, 3× OlsSlope via `using static`)
- **CR-5**: Fixed 4 S1481 (unused locals), 4 S1125 (`== true/false` → `is true/false`)
- **Suppressions**: CS8669 (194, EF migration nullability noise), S1244 (102, intentional float equality), S1186 (migrations empty Down())
- **Migration**: `DropFmpAndYahooRatings` — removes dead FmpRatings and YahooRatings tables

### Round 3 Changes
- **CR-1/2/3/4**: No actionable items found (diminishing returns)
- **CR-5**: Suppressed 6 intentional-pattern warnings to suggestion level (S1125, S1133, S1075, CS9107, S4487)

### Current Warning Breakdown (235 total)

| Rule | Count | Category |
|---|---|---|
| S3776 | 66 | Cognitive Complexity |
| CS0618 | 48 | Obsolete usage (deferred — needs field removal) |
| S3358 | 46 | Nested ternary expressions |
| S1172 | 44 | Unused parameters (mostly interface-mandated) |
| CA1502 | 40 | Cyclomatic Complexity |
| S6580 | 34 | Format provider for date parsing |
| S2139 | 22 | Exception handling (catch blocks need logging) |
| S125 | 22 | Commented-out code (mostly design-decision docs) |
| S4487 | 14 | Unread private fields (ML _logger — kept intentionally) |
| CA1506 | 14 | Class Coupling |
| Others | ~85 | Minor rules (< 12 each) |

### Suppressed (intentional/noise)

| Rule | Count | Reason |
|---|---|---|
| CS8669 | 194 | EF migration nullable annotations — auto-generated |
| S1244 | 102 | Float equality — intentional sentinel checks in scoring |
| S1186 | 8 | Empty `Down()` in migrations — by design |
| CA1861 | ~50 | Constant arrays in migrations — auto-generated |

---

## 2. Cognitive Complexity Hotspots (S3776, threshold ≥ 15)

### Resolved in CR-4

| Score | Method | Technique |
|---|---|---|
| ~~72~~ | `ComputeConvictionModifiers` | `ModifierContext` record + 15 sub-methods |
| ~~55~~ | `ComputeInsights` | `InsightContext` record + 3 section methods |
| ~~45~~ | `GetPortfolioSummaryAsync` | `BuildPositionResponse` helper |
| ~~40~~ | `ComputeSellAnalysis` | 11 `Evaluate*` methods |

### Remaining Top Hotspots

| Score | Method | File |
|---|---|---|
| **38** | `Build` | `MlTrainingDataQuery.cs:256` |
| **37** | `GetMomentumWatch` | `StockAnalysisService.cs:194` |
| **36** | `ComputePiotroski` | `EdgarMetricsComputer.cs:321` |
| **30** | *(dto mapping)* | `TipRanksPayloadDto.cs:921` |
| **30** | *(sell analysis sub)* | `StockScoringEngine.cs:1759` |
| **28** | `Match` | `SectorIndustryMatcher.cs:104` |
| **27** | `BuildPositionsAsync` | `PortfolioIntelligenceService.cs:239` |

---

## 3. Cyclomatic Complexity Hotspots (CA1502, threshold > 25)

| CC | Method | Project | Status |
|---|---|---|---|
| **96** | `ToSnapshotData` | `BullMonitor.Mine.TipRanks` | Unchanged |
| ~~89~~ | `ComputeConvictionModifiers` | `BullMonitor.Data.Analysis` | **Resolved** |
| **77** | `ToRatingEntity` | `BullMonitor.Services.Stock` | Unchanged |
| ~~59~~ | `ComputeInsights` | `BullMonitor.Data.Analysis` | **Resolved** |
| **58** | `Build` (EF model) | `BullMonitor.Data.EF` | Unchanged |
| ~~40~~ | `ComputeSellAnalysis` | `BullMonitor.Data.Analysis` | **Resolved** |
| **40** | `ClassifyInvestmentProfile` | `BullMonitor.Data.Analysis` | Unchanged |
| **39** | `MapToDetail` | `BullMonitor.Data.Analysis` | Unchanged |
| **39** | `MergeExtended` | `BullMonitor.Mine.TipRanks` | Unchanged |
| **39** | `ComputePiotroski` | `BullMonitor.Data.Abstractions` | Unchanged |
| ~~36~~ | `GetPortfolioSummaryAsync` | `BullMonitor.Api` | **Resolved** (→ ~25) |
| **35** | `Build` (ML pipeline) | `BullMonitor.ML` | Unchanged |
| **31** | `BuildPositionsAsync` | `BullMonitor.Data.Analysis` | Reduced (was 35) |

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

✅ **Fully resolved.** `UseRingEngine` removed in CR-1 (14 references across 6 files → 0).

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
