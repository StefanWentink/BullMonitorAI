# BullMonitor Backlog

Items parked for later pickup. Ordered roughly by impact.

---

## 🟢 Active Sprint — Pillar Band Widening & Signal Depth

### S1. Timing Pillar — Score Delta Signals (Zacks + SmartScore) ✅
- [x] Added `ZacksRankDelta` leaf with continuous sigmoid in SentimentShift sub-pillar.
- [x] Replaced SmartScoreChange with `SmartScoreTrajectory` (continuous sigmoid, 7d×0.6 + 21d×0.4 blend).

### S2. Timing Pillar — Conviction Momentum (Best Analyst Trend) ✅
- [x] Added `ConvictionMomentum` leaf (30% of FreshCatalysts): best-analyst Buy% delta using TipRanksRatingHistory snapshots.
- [x] Sigmoid mapping: +30pp = 95, 0 = 40, -30pp = 5. Blends short-term vs trend delta.

### S3. Timing Pillar — Insider Sell Pressure ✅
- [x] Added `InsiderSellPressure` leaf in SentimentShift (distinct sellers × recency decay, inverted 85→5).

### S4. Timing Pillar — Price Pattern Recognition ✅
- [x] Added `HigherLowPattern` leaf in PriceLagDetection (swing low detection in 20d, 0→95 scoring).

### S5. Foundation Pillar — Widen Ceiling Past 68 ✅
- [x] Added `ApplyQualityPremium`: when ALL sub-pillars ≥70, Foundation gets a consistency bonus (up to +15%).
  - Separates genuine compounders (85/80/82/78 across all four) from one-dimensional stocks (95/50/90/60).
  - When all ≥55, mild +2-4% bonus. Below that, no adjustment.
- [ ] ~~Add `RevenueGrowthRate` leaf~~ — deferred (ring engine already has RevenueAcceleration).
- [ ] ~~Adjust Profitability curves~~ — deferred (premium approach lifts ceiling without needing curve surgery).

### S6. Trajectory Pillar — Lower the 48 Floor ✅
- [x] Added `ApplyTrajectoryCoherence`: when 2+ of (estimates, earningsProof, institutional) are all ≤30, apply 15-25% penalty.
  - When all three weak = floor drops to ~32 instead of ~48.
  - When 2+ are strong (≥75), apply 5-10% confirmation bonus.
- [ ] ~~Make EstimateRevisions return 0–10 when declining~~ — solved by coherence penalty instead.
- [ ] Add `InstitutionalMomentum` leaf: change in institutional ownership % over 90d (future sprint).

### S8. Leaf-Level Price Context — Remaining 30% of Cross-Signal Work ✅
- [x] **FreshCatalysts context gate**: When `IsActivelyDeclining`, PtRevisionBurst ×0.50 and InsiderBuyRecency ×0.40 — speculative catalysts during death cross are dampened.
- [x] **SentimentShift price confirmation**: SmartScoreTrajectory and ZacksRankDelta discounted when 90d price velocity < −10%. Discount scales: −10%→×0.70, −20%→×0.55, −30%+→×0.40.
- [x] **InstitutionalRecognition market regime**: HedgeFundAccumulation discounted when 90d price velocity < −15% (value-trap guard). Uses price velocity as lightweight regime proxy instead of coupling to Environment pillar. −15%→×0.80, −25%→×0.70, −35%+→×0.60.
- [x] **EstimateRevisions contradiction**: PtRevisionVelocity leaf dampened when score > 60 AND 90d price velocity < −15%. Analysts raising targets while price collapses = leaf-level contradiction. −15%→×0.65, −25%→×0.50, −35%+→×0.40.

### S7. Environment Pillar — Upper Band Compression ✅
- [x] Tighter RSI sweet zone (48–55 = 100) already implemented in prior sprint.
- [x] AccumulationDistribution already implemented (MFM × volume-weighted average).
- [x] NEW: Cross-signal coherence modifier in ConvictionScore formula.
  - Trajectory ≥65 + Environment ≤25 → 0.78–0.92 penalty ("analysts are late, market disagrees").
  - Trajectory ≥65 + Environment ≤40 → 0.93 mild penalty.
  - Trajectory ≥60 + Environment ≥60 + Timing ≥60 → 1.08 confirmation bonus.
  - Trajectory ≥70 + Environment ≥70 → 1.05 confirmation bonus.

---

## 🟡 Queued — Signal Quality & Trustworthiness

### Q0a. PriceLag Context Guard — Suppress on Active Decline ✅
- [x] Added `IsActivelyDeclining` gate: ≥4 distribution days in last 10 OR weekly return < −5% → PriceLag floors at 12.

### Q0b. ScoreVelocity28d — Misleading Metric ✅
- [x] UI labels renamed: "Rise 7d/28d" → "Δ7d / Δ28d" with descriptive tooltips.
- [x] Minimum-age gate: snapshot must be ≥40% of target window old (prevents first-score artifacts).
- [x] Per-day normalisation deferred (raw delta is more intuitive for users).

### Q0c. Score System Reading Wrong Field — ConvictionScore vs OverallScore ✅
- [x] **Root cause**: `ScoreVelocityCalculator`, `ComputeVelocity`, `ComputeStability`, and `PortfolioIntelligenceService` all read the **legacy obsolete** `OverallScore` field from `StockScoreHistory`, while the ranking system uses `ConvictionScore` (four-pillar). Velocity/stability/delta numbers tracked the wrong metric.
- [x] Added `EffectiveScore` helper on `StockScoreHistory` (in `ScoreVelocityCalculator`) and `StockScores` (computed property) that returns `ConvictionScore ?? OverallScore`.
- [x] Updated all velocity, stability, and portfolio intelligence calculations to use `EffectiveScore`.
- [x] Updated entry-score capture in `PortfolioEndpoints` to use `ConvictionScore ?? OverallScore`.

---

## 🟡 Queued — Sync Performance & Architecture

### Q1. Sync Staleness Bug — Stocks Restarting Instead of Skipping ✅
- [x] **Root cause found**: `ComputeMostRecentWorkingDay` had `AddDays(todayCounts ? 1 : -1)` — the `+1` produced a **future date** (tomorrow). `MinFreshDate = tomorrow` meant `HasRatingOnOrAfter(stockId, tomorrow)` was always false → nothing ever skipped → full re-sync every run.
- [x] Fixed to `AddDays(todayCounts ? 0 : -1)` — today (when data is ready) or yesterday (when not yet).
- [x] Adjusted cutoff from 15:00 Dutch to 22:00 Dutch (aligns with US market close + data provider refresh).
- [x] Added `MinFreshDate` to sync diagnostic log message for visibility.

### Q2. ~~Separate Sync Worker API (Aspire)~~ — DROPPED
> **Rationale**: Q1 fix (future-date bug) was the real issue — syncs were re-processing everything every run. With skipping working correctly, sync overhead is minimal. Splitting into a separate API adds operational complexity (two deployments, shared DB, Aspire orchestration) for no user-visible benefit. Invest in Q3 (N+1 audit) instead.

### Q3. General Sync Performance Audit ✅
- [x] **Fixed O(N×M) LINQ in `BulkFillFromPolygon`**: `stockWithPriceMissingForDate.Select().Contains()` was O(N) per bar — replaced with `HashSet` lookup (O(1)). ~500 stocks × ~5000 bars/day = 2.5M → 5K comparisons per trading day.
- [x] `UpdateAllLatestPrices` is serial but each iteration is I/O-bound (single API call + DB) — parallelism here is rate-limited by TipRanks, not code.
- [x] `MaxDegreeOfParallelism = 1` is intentional — external providers throttle. Safe to override per-provider if rate limits allow.
- [x] `SyncOne` single inserts are fine — bulk `GetAlreadySyncedAsync` pre-filters, so only new stocks hit the DB. No N+1.
- [x] No batching opportunity in `SyncOne` — each stock produces exactly 1 entity.

---

## 🟠 Queued — Stock Narrative & Sell Signals

### Q4. StockNarrativeEngine (Replace Strengths/Warnings) ✅
- [x] Created `StockNarrativeEngine` (static, pure) with Generate() method.
- [x] Wired to `StockDetailResult.Narrative` property.
- [x] Categories: strength, concern, catalyst, metric, sell_signal with severity levels.

### Q5. Dashboard — Wire MyPortfolio Panel ✅ (Code Complete)
- [x] **Investigated**: Both backend (`GET /api/portfolio`) and frontend (`dashboard.component.ts` → `loadRateThenPortfolio()`) are fully wired. Panel has: sell alerts, replacement counts, P&L in USD/EUR, 7d/30d trends, FX effect.
- [x] Panel displays "No positions held yet" when no transactions exist — this is expected behavior, not a bug.
- [x] Sell signals already shown: `shouldSell` flag (buyAdvice = Sell/Strong Sell OR overallScore < 40 OR velocity28d < -5). Produces ⚠ badge and warning icon per row.
- [x] Switch opportunities loaded via `getSwitchOpportunities()` — replacement count column already implemented.
- [ ] **Remaining**: Portfolio health summary (aggregate stats like total P&L, weighted avg score, % in sell-alert) could be added as a header row — low priority, purely cosmetic.

---

## 🔵 Queued — ML Models

### Q6. Model Consolidation (Done in registry — ✅ 27→17 strategies)
### Q7. DrawdownRisk + ConvictionDecay models (✅ Strategies created, need training data pipeline)

---

## High Impact

### 1. Sector-Relative Scoring ✅
- [x] Added `SectorPercentile` (0–100) to `StockSummaryResult` + TypeScript model.
- [x] Computed via `ApplySectorPercentiles` after ranking — groups by sector, percentile-ranks within each (min 5 stocks).

### 2. Historical Backtest
Use StockScoreHistory to simulate: "if I bought every Diamond stock at signal and sold on ExitSignal, what's my annualised return?" Validates the scoring philosophy empirically. Could be a simple endpoint returning CAGR, Sharpe, max drawdown.

### 3. Score Stability Indicator ✅
- [x] Added `ScoreStability` (0–100) to `StockSummaryResult` + TypeScript model.
- [x] Computed via `ScoreVelocityCalculator.ComputeStability` — σ of OverallScore over 20 snapshots, mapped to 0–100 (100 = stable).

### 4. Earnings Countdown / Earnings Watch Panel ✅
- [x] Added `DaysUntilEarnings` and `EpsBeatStreak` to `StockSummaryResult` + TypeScript model.
- [x] Added `GET /api/analysis/earnings-watch?maxDays=14&minBeatStreak=2` endpoint — filters ranked stocks by earnings proximity and beat streak, ordered by imminence then ConvictionScore.
- [x] Reuses existing `GetRankedStocksQuery` (no new DB query needed).

### 5. Price Alert / Notification Integration
When SellAnalysis flips to "Sell" or `SellConviction` hits High, push notification (SignalR or email). Turns passive dashboard into active advisor.

---

## Medium Impact

### 6. Multi-Currency P&L ✅
- [x] Already implemented: Dashboard portfolio panel shows Cost/Value/P&L in both USD and EUR, plus FX Effect column. EUR rate loaded via `loadRateThenPortfolio()` → `getUsdEur()`.

### 8. ML Training Logger Crash ✅
- [x] **Root cause**: `RisePredictionTrainer.cs` line 124 — walk-forward log message had 5 placeholders (`{Model}`, `{Train}`, `{SplitDate}`, `{Test}`, `{SplitDate}`) but only 4 arguments. The missing 5th arg for the second `{SplitDate}` caused `IndexOutOfRangeException` in the structured-logging formatter.
- [x] Fixed by adding the 5th argument and renaming duplicate placeholder to `{SplitDate2}`.
- [x] Also fixed same duplicate-name pattern in `RingOutcomeTrainer.cs` (preventive).

### 7. Watchlist with Entry Targets
"I want MU but only below $100." Store target price per symbol, surface alert when price crosses down. Simple entity + endpoint.

### 8. Foundation Score Calibration (Optional)
Consider reducing `ValuationFloor` weight within Foundation cross-cut from 20% to 10–12%, redistributing to ProfitabilityPower + CompoundingGrowth. Would raise ceiling for high-quality growth stocks. Trade-off: Foundation becomes less defensive.

---

## Frontend

### 9. Insights Panel Reorganization ✅
- [x] **Bug found**: Old `ComputeInsights` emits types `foundation`/`opportunity`/`risk`, but frontend filtered for `strength`/`warning` — type mismatch meant the panel was **always empty**.
- [x] Replaced Strengths & Warnings panel with **Stock Narrative** panel consuming `StockNarrativeEngine` output (the `narrative` field on `StockDetailResult`).
- [x] Added `StockNarrativeItem` to TS model with `category`, `severity`, `headline`, `detail`, `pillar`.
- [x] Panel now groups by 5 categories: ✓ Strengths, ⚡ Catalysts, ⚠ Concerns, 🛑 Sell Signals, 📊 Key Metrics.
- [x] Each item shows pillar tag (foundation/trajectory/timing/environment) when available.
- [x] Added CSS for new categories (catalyst blue, sell red, metric grey) + pillar tag chip.

### 10. Score History Graph — Additional Series & Toggle ✅
- [x] Added `ConvictionScore` as the primary series (purple, thick line) — was missing from the chart.
- [x] All 6 series now toggleable: click legend items to show/hide individual lines.
- [x] Tooltip card height is now dynamic based on visible series count.
- [x] Area fill gradient updated to match ConvictionScore (primary series).
- [x] Legacy ring fields (`MomentumScore`, `FundamentalScore`, `GrowthScore`) already in backend response but not surfaced — four-pillar series are more useful and already displayed.

### 11. Portfolio Dashboard — Qualifying Alternatives Badge ✅
- [x] Already implemented: `replacementCountMap()` feeds a `replacement-count` span with `--warn` (≥5) and `--danger` (≥10) CSS classes + tooltip.

---

## 🟡 Queued — Scoring Improvements

### 14. Timing & Environment Leaf Depth
**Problem**: Timing and Environment pillars have only 3 sub-pillars each (vs Foundation/Trajectory with 4). The Timing pillar ceiling is capped at ~55.6 in practice — no stock has ever scored higher. This compresses the score range and reduces the pillar's discriminating power.
**Investigation needed**:
- Audit which leaves frequently return null (data coverage) vs which are structurally capped (curve shape).
- Consider adding a 4th sub-pillar to each: ML-based timing signal (e.g. a trained DrawdownRisk or CatalystProbability model) for Timing; macro/sector relative strength for Environment.
- Review EarningsProximity — the 90-day estimate may systematically produce low scores when earnings are far away (majority of time).
- Consider widening ScoringCurves or adding a coverage-based floor lift when all 3 leaves are non-null and agree.

### 15. Better Alternatives — 28d Velocity Dominance
**Problem**: The ProactiveSwitchOpportunities comparison between held and candidate stocks leans almost entirely on `velocity28d` (28-day score velocity). This single metric carries disproportionate weight in determining whether a replacement is "better", which can produce misleading recommendations (a stock with one good week looks like a great swap).
**Investigation needed**:
- Trace how `netBenefit` and `reason` are computed in `PortfolioIntelligenceService.GetProactiveSwitchOpportunitiesAsync`.
- Check whether the comparison uses ConvictionScore level, score stability, foundation quality, or just velocity.
- Redesign the comparison to be multi-factor: score level gap + velocity difference + foundation floor + sector match.
- Consider a "swap confidence" score that requires the candidate to be better on ≥2 of 3 axes (level, velocity, stability).

---

## Phase 5 — ML

### 12. Train ML Models
`MlForwardMomentumContributor` ensemble is scaffolded (10 model slots, AUC targets documented). Need to:
1. Export training data from StockScoreHistory + price returns
2. Train `.zip` models via ML.NET CLI or notebook
3. Place in configured model path

Feature vector: 9 ring sub-node scores (already normalized 0–100). EDGAR/Finviz raw values are redundant unless model accuracy plateaus — then add 3–4 supplementary features (EV/EBITDA, RevenueGrowthYoY, RSI14, ShortInterestPercent) as v2.

---

## 🔴 Tech Debt — Legacy Cleanup

### 13. Remove Obsolete Legacy Scoring Fields
**Problem**: The four-pillar engine + ConvictionScore is now the primary scoring system, but the codebase and database still carry the full legacy scoring layer. This causes confusion (Q0c bug: portfolio reading wrong field) and bloats the schema.

**Code cleanup:**
- [ ] Remove `[Obsolete]` fields from `StockScoreHistory` entity: `OverallScore`, `MomentumScore`, `FundamentalScore`, `GrowthScore`, `FoundationScore`, `OpportunityScore`.
- [ ] Remove legacy dimension scores from `StockScores`: `AnalystConvictionScore`, `MomentumScore`, `FundamentalScore`, `GrowthScore`, `SentimentScore`, `AiInsightScore`, `IncomeScore`, `ExecutionScore`.
- [ ] Remove the legacy `ComputeLegacy` / `ComputeWeightedOverall` path from `StockScoringEngine` (the non-ring-engine branch).
- [ ] Remove `UseRingEngine` feature flag and all conditional branches — ring engine is the only engine now.
- [ ] Remove `EffectiveScore` fallback (once legacy fields are gone, `ConvictionScore` is the only score).
- [ ] Clean up `StockScoreSnapshotService`: remove `#pragma warning disable CS0618` blocks for obsolete field writes.
- [ ] Remove legacy score properties from `InvestmentProfile` if they reference old dimension weights.

**Database migration:**
- [ ] Generate EF migration to drop legacy columns from `StockScoreHistory` table.
- [ ] Back up existing data before migration (the legacy columns have historical value for backtest validation, but should be archived, not kept in the live schema).
- [ ] Drop any indexes that only reference legacy columns.

**Frontend cleanup:**
- [ ] Remove `overallScore`, `momentumScore`, `fundamentalScore`, `growthScore` from TypeScript models where they duplicate four-pillar scores.
- [ ] Remove any chart series or display logic referencing legacy score fields.
- [ ] Audit `stock-summary.model.ts` and `stock-detail.model.ts` for dead fields.

**Risk**: Medium — this is a breaking change for any historical analysis that relied on legacy scores. Must run backfill after migration to ensure `ConvictionScore` is populated for all historical snapshots.

---

## 🔴 Tech Debt — Architectural

### 16. Codebase Architecture & Performance Analysis (Research First)
**Problem**: The codebase has grown organically through rapid feature delivery. Before optimizing or extending further, a systematic audit is needed to identify structural weaknesses, unnecessary complexity, duplication, and I/O inefficiencies. Profiling confirmed recalculation is I/O-bound (DB reads per stock × weeks + individual writes) — the scoring engine itself is sub-ms per stock.

**Approach**: Research-first. Measure before changing. No speculative refactors.

**Skill file**: `.github/skills/code-health-analysis/SKILL.md` — full tooling reference, thresholds, patterns, and workflow.

**Phase 0 — Research & Tooling Setup (before any analysis)**
- [x] Research best practices for .NET architecture analysis (Roslyn analyzers, code metrics, duplication detection). ✅ Captured in skill file.
- [x] Create skill file documenting tooling stack, thresholds, EF patterns, and workflow. ✅ `.github/skills/code-health-analysis/SKILL.md`
- [x] Install `Microsoft.CodeAnalysis.Metrics` package in `Directory.Build.props` (enables `msbuild /t:Metrics`). ✅ Already present.
- [x] Configure `.editorconfig` with CA1501–CA1506 code metrics rules + SonarAnalyzer S3776 (cognitive complexity) + Roslynator rules. ✅
- [x] Install `Roslynator.Analyzers` NuGet for extended code quality rules. ✅ v4.15.0 added.
- [x] Install `SonarAnalyzer.CSharp` NuGet for cognitive complexity + duplication hints. ✅ Already present (v10.21.0).
- [x] Create `scripts/run-metrics.ps1` PowerShell script to generate and parse metrics XML. ✅
- [ ] Optionally: install JetBrains dupFinder CLI for structural duplication scanning.
- [x] Generate initial baseline metrics report and commit to `docs/architecture/baseline-metrics.md`. ✅

**Phase A — Static Analysis & Metrics (week 1)**
- [x] Run complexity analysis (cyclomatic + cognitive) on all services. Identify methods exceeding CC > 15. ✅ 46 CA1502 + 72 S3776 warnings catalogued.
- [x] Run duplication detection (semantic, not just text). Flag any provider/import service with >30% structural overlap. ✅ 15+ duplicated static methods found across 2-4 files each. Import services correctly use base class — not duplicated.
- [ ] Dependency graph: map project references and identify any circular or unnecessarily tight coupling.
- [x] Method length audit: flag methods > 80 lines (likely candidates for extract-method refactors). ✅ Top 9 files > 500 LOC identified.
- [x] Count conditional branches guarded by `UseRingEngine` or other obsolete flags — quantify cleanup scope. ✅ 14 refs across 6 files, 8 in StockAnalysisService.
- [x] Structural improvement analysis: identify missing abstractions, inheritance opportunities, and utility extraction candidates. ✅ 5 new utility classes proposed, god class decomposition plan, endpoint logic extraction.

**Phase B — I/O & Query Pattern Audit (week 1–2)**
- [ ] Trace the full recalculation path: how many DB round-trips per stock? Per batch? Document the N+1 patterns.
- [ ] Identify which `StockAnalysisData` fields are loaded but never used in the four-pillar engine (over-fetching).
- [ ] Audit `StockScoreSnapshotService` write pattern: individual inserts vs. batch `SaveChangesAsync`.
- [ ] Profile actual SQL generated by EF for `GetPriceAnchors`, `GetRankedStocksQuery`, `GetScoreHistory` — check execution plans.
- [ ] Identify opportunities for: batch reads (load all stocks' data in one query), batch writes (bulk insert snapshots), parallelization of pure computation between I/O boundaries.

**Phase C — Architecture Recommendations (week 2)**
- [ ] Produce a findings document with: hotspot list ranked by impact, proposed batch-read/write architecture, duplication removal plan, complexity reduction targets.
- [ ] Prioritize fixes by ROI: effort vs. maintainability/performance gain.
- [ ] Define measurable targets (e.g., recalculation time < 30s for full universe, max CC < 20, zero N+1 patterns).

**Tooling considerations**: `dotnet-counters`, `dotnet-trace`, JetBrains dotMemory/dotTrace, NDepend (or Roslyn analyzers for open-source equivalent), SonarQube for duplication.

---

## 🧹 Cleaning Routine — Execution Plan

**Methodology**: `.github/skills/code-health-analysis/SKILL.md` §Cleaning Routine  
**Baseline**: `docs/architecture/baseline-metrics.md` (893 warnings, 134 structural)

This plan subsumes #13 (Legacy Cleanup) and the refactoring portion of #16. Each step is a gate — do not proceed until the gate condition is met.

### CR-0: Analyze & Document Baseline ✅
- [x] Build with all analyzers → 893 warnings catalogued
- [x] Cognitive complexity hotspots ranked (72 S3776 warnings)
- [x] Cyclomatic complexity hotspots ranked (46 CA1502 warnings)
- [x] Class coupling violations ranked (16 CA1506 warnings)
- [x] Duplication scan: 15+ methods duplicated across 2–4 files
- [x] Feature flag debt: 14 `UseRingEngine` refs, 8 `[Obsolete]` fields
- [x] File size audit: 9 files > 500 LOC
- [x] Baseline document committed

### CR-1: Remove Dead Code
**Target**: Eliminate code that is never executed. Reduces noise for all subsequent steps.

- [ ] **CR-1a**: Remove `UseRingEngine` feature flag and all conditional branches (14 refs, 6 files)
- [ ] **CR-1b**: Remove `[Obsolete]` fields from `StockScoreHistory` (8 fields)
- [ ] **CR-1c**: Remove `#pragma warning disable CS0618` blocks in `StockScoreSnapshotService`
- [ ] **CR-1d**: Remove legacy scoring path from `StockScoringEngine` (the non-ring-engine `Compute`)
- [ ] **CR-1e**: Remove `EffectiveScore` fallback (once legacy fields gone)
- [ ] **CR-1f**: Remove legacy dimension properties from `InvestmentProfile` if referencing old weights
- [ ] **CR-1g**: Generate EF migration to drop legacy columns
- [ ] **CR-1h**: Remove commented-out code (26 S125 warnings)
- [ ] **CR-1i**: Remove unused locals/fields/params (S1481 + S1172 + S4487 — ~76 warnings)

**Gate**: Build succeeds. CS0618 warnings → 0. S125 → 0. `UseRingEngine` refs → 0.

### CR-2: Extract Utility Duplications
**Target**: Consolidate duplicated static methods into shared utility classes.

- [ ] **CR-2a**: Create `MathUtilities` in `BullMonitor.Common` — extract `OlsSlope` from 4 files
- [ ] **CR-2b**: Create `ParsingHelper` in `BullMonitor.Mine.Abstractions` — extract `ParseDate`, `ParseDecimal`, `ParseLong` from 2 files
- [ ] **CR-2c**: Create `ConsensusHelper` in `BullMonitor.Mine.Abstractions` — extract `CalculateConsensusRating`, `DetermineRatingAction` from 2 files
- [ ] **CR-2d**: Consolidate `NormalizeConsensusLabel` to single location in TipRanks
- [ ] **CR-2e**: Consolidate `TryParseDate` to single location in TipRanks (3 copies)
- [ ] **CR-2f**: Consolidate `ComputeDistributionDays` to single location
- [ ] **CR-2g**: Consolidate `ExtractLatestPrice` / `IsUnauthorized` in Yahoo providers
- [ ] **CR-2h**: Evaluate `ToRatingConsensus` (4 files) / `ToRatingEvents` (3 files) — shared mapper or provider-specific

**Gate**: Re-run duplication scan → 0 duplicated static method names. Build succeeds.

### CR-3: Apply Structural Changes
**Target**: Decompose god classes, extract business logic from endpoints.

- [ ] **CR-3a**: Decompose `StockAnalysisService` (coupling 101, 1168 LOC):
  - Extract `StockDetailMapper` (handles `MapToDetail`, CC 39, coupling 51)
  - Extract `StockSummaryMapper` (handles `MapToSummary`, CC 34)
  - Extract `MomentumWatchService` (handles `GetMomentumWatch`, CC 41, coupling 45)
  - Move ML leaderboard to `MlService` (coupling 43)
- [ ] **CR-3b**: Extract `PortfolioSummaryService` from `PortfolioEndpoints.GetPortfolioSummaryAsync` (CC 36, cognitive 45)
- [ ] **CR-3c**: Post-legacy cleanup: consolidate `StockScoringEngine.cs` — remove dead legacy methods, keep ring-engine entry point only

**Gate**: CA1506 class coupling > 50 → 0 types. No endpoint handler with CC > 15. Build succeeds.

### CR-4: Address Complexity Hotspots (Top 10)
**Target**: Reduce the worst methods below CC 20 / cognitive 25.

Work through descending by cognitive complexity:

| # | Method | Cog | CC | Approach |
|---|---|---|---|---|
| 1 | `FactorRingEngine.ComputeConvictionModifiers` | 72 | 89 | Extract 4–5 sub-methods per modifier category |
| 2 | `StockScoringEngine.ComputeInsights` | 55 | 59 | Extract insight builders per dimension |
| 3 | `PortfolioIntelligenceService.ProactiveSwitchOpportunities` | 38 | — | Guard clauses + extract filter/sort helpers |
| 4 | `EdgarMetricsComputer.ComputePiotroski` | 36 | 39 | Extract 9 sub-checks as individual methods |
| 5 | `TipRanksPayloadDto.ToSnapshotData` | 30 | 96 | Extract field-group builders |
| 6 | `SectorIndustryMatcher.Match` | 28 | — | Dictionary lookup instead of switch |
| 7 | `StockScoringEngine.ComputeAnalystConviction` | 25 | — | Extract leaf computations |
| 8 | `StockPriceImportService` (method at :119) | 25 | — | Guard clauses + early returns |
| 9 | `ToRatingEntity` | — | 77 | Extract field-group mappers |
| 10 | `MlTrainingDataQuery` (method at :256) | 38 | — | Extract query-building sub-methods |

**Gate**: Zero methods with CC > 25. S3776 cognitive warnings < 20. Build succeeds.

### CR-5: Address Remaining Warnings
**Target**: Clean up low-severity warnings.

- [ ] **CR-5a**: `string.Contains(char)` overloads (42 S6580)
- [ ] **CR-5b**: Nested ternary simplification (52 S3358)
- [ ] **CR-5c**: Nested code blocks (22 S1199) — flatten with guard clauses
- [ ] **CR-5d**: Redundant boolean expressions (8 S1125)
- [ ] **CR-5e**: Nullable annotations (182 CS8669) — assess and fix or suppress

**Gate**: Total warnings < 300 (from 893).

### CR-6: Verify & Document
- [ ] Re-run full build → new warning count
- [ ] Re-run duplication scan → confirm zero duplicates
- [ ] Update `docs/architecture/baseline-metrics.md` with post-cleanup numbers
- [ ] Summary comparison:

| Metric | Before | Target |
|---|---|---|
| Total warnings | 893 | < 300 |
| Structural (S3776+CA1502+CA1506) | 134 | < 30 |
| Duplicated methods | 15+ | 0 |
| Feature flag branches | 14 | 0 |
| God classes (coupling > 50) | 1 | 0 |
| CS0618 obsolete | 48 | 0 |

---

## 📋 Priority Order (Recommended Execution Sequence)

| Priority | Item | Rationale |
|---|---|---|
| **1** | **CR-1 through CR-6 (Cleaning Routine)** | Subsumes #13 + #16 refactoring. Must complete before feature work to avoid merge conflicts and wasted effort. |
| **2** | **#16 Phase B — I/O Audit** | After clean code, trace recalculation DB patterns. Much easier on decomposed services. |
| **3** | **#14 — Timing & Environment Leaf Depth** | Scoring quality improvement on clean engine. |
| **4** | **#15 — Better Alternatives Redesign** | Portfolio intelligence on decomposed `PortfolioIntelligenceService`. |
| **5** | **#12 — ML Training** | Requires stable scoring (post CR + #14). |
| **6** | **#7 — Watchlist with Entry Targets** | Small feature, independent. |
| **7** | **#2 — Backtest Framework** | Validates final engine form. |
| **8** | **#5 — Price Alert / Notifications** | Infrastructure-heavy, lower ROI now. |
| **9** | **#8 — Foundation Score Calibration** | Optional tuning post-analysis. |
