---
name: code-health-analysis
description: Codebase architecture analysis — tooling, metrics, duplication detection, structural improvement methodology, and cleaning routines
version: 3.0.0
---

# Code Health & Architecture Analysis

## Philosophy

**Measure before changing.** Never refactor speculatively. Every structural change must be justified by a metric (complexity, duplication ratio, coupling score, I/O round-trip count, or profiling data).

**Order matters.** Cleanups must follow a dependency-safe order: dead code first, then extractions, then structural changes, then complexity reduction, then cosmetic fixes. Doing them out of order creates merge conflicts and wasted work.

---

## Full CR Sequence

| Step | Name | Gate |
|---|---|---|
| **CR-0** | Analyze & Document Baseline | Baseline doc committed |
| **CR-0.5** | Documentation Restructure | No duplicate content, every doc has single owner |
| **CR-1** | Dead Code Removal | Build succeeds, warning count drops |
| **CR-2** | Architecture Violations | Zero violations on re-scan |
| **CR-3** | Extract Duplications | Zero similar-behavior patterns (not just exact duplicates) |
| **CR-4** | Structural Changes | CA1506 reduced, no method >100 LOC |
| **CR-5** | Complexity Hotspots | Zero methods CC>25 |
| **CR-6** | Remaining Warnings | Fix all low-hanging fruit, then **lower the threshold** for next round |
| **CR-7** | Verify & Document | Before/after comparison committed |
| **CR-7.5** | Awesome-Copilot Review | Decision documented |

### Progressive Tightening (CR-6)

Each CR round must lower the warning ceiling. Track in the baseline doc:

| Round | Threshold |
|---|---|
| Round 1 | <300 |
| Round 2 | <100 |
| Round 3 | <50 |
| Round 4 | 0 ← **current** |
| Round 5+ | 0 (maintain) |

### Method Size Guidance (CR-4)

- **Hard cap**: No single method >100 LOC
- **Target**: Methods should be ≤50 LOC; 50–100 requires justification (e.g., pure scoring curve with many leaves)
- **God-class signal**: Any file >800 LOC should be evaluated for decomposition

### Duplication Scope (CR-3)

"Duplication" includes:
- Exact method copies (trivial)
- **Similar behavioral patterns** — methods doing the same logical steps with different types/parameters
- Repeated structural patterns (e.g., multiple services doing fetch → validate → map → persist with minor variations)
- Extract shared behavior into base classes, generic helpers, or strategy patterns

---

## Cleaning Routine — Structured Improvement Methodology

This is the canonical sequence for codebase health improvements. Each step depends on the prior step being complete. **Never skip steps or reorder.**

### Step 0: Analyze & Document Baseline
**Goal**: Understand the current state objectively before touching code.

| Action | Tool | Output |
|---|---|---|
| Build with all analyzers enabled | `dotnet build` | Warning count by rule ID |
| Identify cognitive complexity hotspots | S3776 warnings | Ranked method list |
| Identify cyclomatic complexity hotspots | CA1502 warnings | Ranked method list |
| Identify class coupling violations | CA1506 warnings | Ranked type list |
| Detect method-level duplication | Static method name cross-reference scan | Duplication matrix |
| Detect feature flag debt | `grep UseRingEngine` / `grep Obsolete` | Reference counts per file |
| Measure file sizes | LOC per file (exclude migrations) | Top-N largest files |
| Document everything | Write `docs/architecture/baseline-metrics.md` | Baseline artifact |

**Gate**: Baseline document exists and is committed. Do not proceed without it.

### Step 1: Remove Dead Code
**Goal**: Delete code that is never executed. This reduces noise in every subsequent step.

**What counts as dead code**:
- Feature flags that will never be toggled back (e.g., `UseRingEngine` — ring engine is permanent)
- `[Obsolete]` fields/properties where the replacement is already in use
- `#pragma warning disable` blocks guarding obsolete field writes
- Commented-out code blocks (S125)
- Unused private methods/fields (S1144, S4487)
- Unused parameters (S1172) — only when the parameter is truly never read
- Empty test classes (already done)

**Order within Step 1**:
1. Remove feature flag + all conditional branches it guards
2. Remove `[Obsolete]` entity fields
3. Generate EF migration to drop columns
4. Remove `#pragma warning disable CS0618` blocks
5. Remove commented-out code
6. Remove unused locals, fields, parameters

**Gate**: Build succeeds. Warning count drops. No behavioral change.

### Step 2: Detect & Fix Architecture Violations
**Goal**: Find code that violates the project's documented architectural decisions. Fix on a clean (dead-code-free) codebase — violations compound in later steps.

**Violation categories to scan** (sourced from `copilot-instructions.md` and skill files):

| Category | Rule | Detection method |
|---|---|---|
| **Placement** | Interfaces/DTOs live in Abstractions, never in implementation projects | Scan `Data.EF`, `Mine.*`, `Api` for `interface I` or `record *Request/Response` declarations |
| **Placement** | Endpoint handlers are static methods in `Api/Endpoints/`, never inline lambdas in `Program.cs` | Grep `Program.cs` for `.Map*(...=>` lambdas with >1 statement |
| **Placement** | Contracts live in `Api/Contracts/`, never in `Program.cs` | Grep `Program.cs` for `record` declarations |
| **DI lifetime** | Everything `AddSingleton` — never `AddScoped` or `AddTransient` (unless justified) | Grep all DI registrations for `AddScoped` or `AddTransient` |
| **DI lifetime** | Never inject `DbContext` directly — use `IFactory<BullMonitorDbContext>` | Grep constructor params and primary constructors for `BullMonitorDbContext` (not `IFactory<`) |
| **Query pattern** | Repositories have no query methods — all reads through QueryServices | Grep `I*Repository` interfaces for methods returning `Task<List<`, `Task<Dictionary<`, `Task<int>` |
| **Query pattern** | Never duplicate Conditions/Skip/Take across command types | Covered by type hierarchy (compile-time) |
| **Provider pattern** | Providers never throw from `GetSnapshot` — wrap in `ProviderResultFactory.CreateFailure` | Grep provider implementations for `throw` in `GetSnapshot` body |
| **Naming** | Primary-constructor parameters: PascalCase. Method parameters: camelCase | Scan primary constructors for lowercase params |
| **Naming** | No abbreviations — `cancellationToken` not `ct`, full descriptive names | Grep for `CancellationToken ct[,\)]` or short param names |
| **Types** | Use `DateOnly` / `TimeOnly` for date-only concepts — never `DateTime` | Grep service/entity code for `DateTime` properties that represent calendar dates |
| **Async** | `CancellationToken` must propagate to every awaitable call | Grep for `await.*\)` without `cancellationToken` in the arg list |
| **Async** | Never `Task.Run` from a service — only in endpoint handlers via `SyncEndpointHelper.AcceptAsync` | Grep services for `Task.Run` |
| **Scoring** | Null means data unavailable, not zero — never pass hardcoded 0 | Grep `WeightedScore` calls for literal `0` or `0.0` |
| **Access** | Static helpers `internal` by preference, not `public` unless cross-project | Grep `public static` in non-API projects |

**Order within Step 2**:
1. Run all detection scans, collect violations into a table
2. Fix placement violations (move types to correct projects)
3. Fix DI violations
4. Fix query/repository pattern violations
5. Fix naming violations
6. Fix type/async violations
7. Build + run tests after each category

**Gate**: Zero architecture violations detected by re-scan. Build succeeds. No behavioral change.

### Step 3: Extract Utility Duplications
**Goal**: Consolidate duplicated static/extension methods into shared utility classes.

**Principle**: Extract to the **lowest common dependency** — the project that all consumers already reference.

| Extraction Target | Destination | Rule |
|---|---|---|
| Math utilities (`OlsSlope`, `WeightedAverage`) | `BullMonitor.Common` | Pure math, no domain knowledge |
| Parsing helpers (`ParseDate`, `ParseDecimal`) | `BullMonitor.Mine.Abstractions` | Used by multiple Mine.* projects |
| Domain helpers (`CalculateConsensusRating`) | `BullMonitor.Mine.Abstractions` | Shared across provider extensions |
| Provider-specific helpers (`TryParseDate`) | Within the provider project | Only used by one provider's extensions |

**Order within Step 2**:
1. Create the utility class with the extracted method (keep `internal static`)
2. Replace all call sites to use the new shared method
3. Delete the old duplicate definitions
4. Build and verify

**Gate**: Zero duplicated method names across files (re-run duplication scan). Build succeeds.

### Step 4: Apply Structural Changes
**Goal**: Decompose god classes, extract services, fix layering violations.

**Structural patterns to apply**:

| Pattern | When to use | Example |
|---|---|---|
| **Extract Service** | Endpoint handler contains business logic (CC > 15) | `GetPortfolioSummaryAsync` → `PortfolioSummaryService` |
| **Extract Mapper** | Mapping method has CC > 25 or coupling > 30 | `MapToDetail` → `StockDetailMapper` |
| **Split Static Class** | Static class > 500 LOC with distinct responsibilities | `StockScoringEngine` → keep entry point, move legacy to separate file or delete |
| **Extract Sub-methods** | Method cognitive complexity > 25 | `ComputeConvictionModifiers` → 4–5 focused sub-methods |
| **Introduce Base/Interface** | Two+ classes share identical structure but differ in type params | Already done well with `RatingImportServiceBase<TData, TEntity>` |
| **Promote to Extension** | Helper method operates on a type it doesn't own | `TipRanksDateHelper.TryParseDate` → extension on `string` |

**Order within Step 3**:
1. God class decomposition (highest coupling first: `StockAnalysisService`)
2. Endpoint logic extraction (move business logic to services)
3. Static class splits (only if > 500 LOC with distinct concerns)
4. Each extraction is a single commit with clear scope

**Gate**: CA1506 (class coupling) warnings reduced. No method > 500 LOC. Build succeeds.

### Step 5: Address Complexity Hotspots
**Goal**: Reduce the top-N methods by cyclomatic/cognitive complexity.

**Approach**: Work through the hotspot list from highest score downward. For each:

1. Read the method and identify the complexity drivers (nested conditionals, null checks, switch arms)
2. Apply the appropriate refactoring:
   - **Long null-coalescing chains** → Extract builder method or use object initializer with `??`
   - **Nested if/else** → Guard clauses (early return) + extract sub-methods
   - **Large switch** → Dictionary lookup or strategy pattern
   - **Loop with conditional logic** → LINQ pipeline or extract filter method
3. Verify CC dropped below threshold (target: CC < 20, cognitive < 25)

**Order within Step 4**: Descending by (cognitive complexity × change frequency). Do the worst first.

**Gate**: Zero methods with CC > 25. S3776 cognitive warnings < 20 (from 72). Build succeeds.

### Step 6: Address Remaining Warnings
**Goal**: Clean up low-severity warnings that don't require structural changes.

| Category | Warnings | Fix |
|---|---|---|
| S6580: Use `char` overload | 42 | `Contains("x")` → `Contains('x')` |
| S3358: Nested ternary | 52 | Extract to local variable or method |
| S1199: Nested code blocks | 22 | Flatten with guard clauses |
| S1125: Redundant boolean | 8–12 | Simplify expression |
| CS8669: Nullable annotations | 182 | Add `?` or `!` as appropriate |
| S1244: Float equality | 104 | Use tolerance comparison or accept (domain-specific) |

**Order within Step 5**: Fix by effort (trivial first: find-and-replace patterns, then judgment calls).

**Gate**: Total warnings < 300 (from 893). Build succeeds.

### Step 7: Verify & Document
**Goal**: Prove the cleanup was effective and document the new baseline.

1. Re-run full build with analyzers → new warning count
2. Re-run duplication scan → confirm zero structural duplicates
3. Update `docs/architecture/baseline-metrics.md` with new numbers
4. Compare before/after:
   - Total warnings: 893 → target < 300
   - Structural complexity (S3776+CA1502+CA1506): 134 → target < 30
   - Architecture violations: target 0
   - Duplicated methods: 15+ → target 0
   - Feature flag branches: 14 → target 0
   - God classes (coupling > 50): 1 → target 0

---

## Hotspot Iteration Protocol

When addressing individual hotspots (Step 5), follow this micro-workflow per method:

```
For each hotspot (descending severity):
  1. READ the method — understand what it does, not just how complex it is
  2. IDENTIFY complexity drivers — list them (nested ifs, null chains, etc.)
  3. PLAN the refactoring — choose pattern (extract method, guard clause, lookup table)
  4. IMPLEMENT — make the change
  5. BUILD — verify no compilation errors
  6. VERIFY — re-check the warning list; confirm the warning is gone
  7. COMMIT — single logical commit per hotspot
```

---

## Duplication Detection Methods

### Method 1: Static Method Name Cross-Reference (used in Phase A)
PowerShell one-liner to find all static methods duplicated across files:

```powershell
Get-ChildItem src -Recurse -Filter *.cs |
  Where-Object { $_.FullName -notmatch 'Migrations|\\obj\\' } |
  ForEach-Object {
    $f = $_
    $content = Get-Content $f.FullName -Raw
    if (-not $content) { return }
    [regex]::Matches($content, '(?:private|internal|public|protected)\s+static\s+[\w<>\[\]?]+\s+(\w+)\s*\(') |
      ForEach-Object { [PSCustomObject]@{ Method = $_.Groups[1].Value; File = $f.Name } }
  } |
  Group-Object Method |
  Where-Object { ($_.Group | Select-Object -ExpandProperty File -Unique).Count -gt 1 } |
  ForEach-Object { "$($_.Name): $( ($_.Group | Select-Object -ExpandProperty File -Unique) -join ', ')" } |
  Sort-Object
```

### Method 2: Semantic Structure Comparison
Compare method signatures (name + parameter types) across files to find methods that do the same thing with different implementations.

### Method 3: Build Warning Analysis
Rules that detect implicit duplication:
- `S125` — commented-out code (often a copy of nearby active code)
- `RCS1163` — unused parameter (often from a copy-paste)
- `S4487` — unread private field (artifact of partial extraction)

---

## Known Duplication Inventory (BullMonitor-specific)

Discovered during Phase A analysis. See `docs/architecture/baseline-metrics.md` §10 for full details.

| Method | Files | Extraction Target |
|---|---|---|
| `OlsSlope` | 4 files | `MathUtilities` in `BullMonitor.Common` |
| `ParseDate/Decimal/Long` | 2 files | `ParsingHelper` in `Mine.Abstractions` |
| `CalculateConsensusRating` | 2 files | `ConsensusHelper` in `Mine.Abstractions` |
| `DetermineRatingAction` | 2 files | `ConsensusHelper` in `Mine.Abstractions` |
| `NormalizeConsensusLabel` | 2 files | Single location in TipRanks |
| `TryParseDate` | 3 files | `TipRanksDateHelper` in `Mine.TipRanks` |
| `ToRatingConsensus` | 4 files | Shared `RatingConsensusMapper` |
| `ToRatingEvents` | 3 files | Shared mapper |
| `ToLatestPrice` | 3 files | Common price mapping |
| `ComputeDistributionDays` | 2 files | Single location |
| `ExtractLatestPrice/IsUnauthorized` | 2 files | Yahoo shared helper |

---

## Structural Improvement Patterns

### God Class Decomposition
**Indicator**: CA1506 coupling > 50, LOC > 500, multiple unrelated responsibilities.

```
Before: StockAnalysisService (1168 LOC, coupling 101)
  - GetRankedStocks()        → extract RankedStockQuery
  - MapToDetail()            → extract StockDetailMapper
  - MapToSummary()           → extract StockSummaryMapper
  - GetMomentumWatch()       → extract MomentumWatchService
  - GetMlLeaderboard()       → move to MlService
  - UseRingEngine branching  → remove (Step 1)

After: StockAnalysisService (< 200 LOC, coupling < 20)
  - Delegates to injected services
  - Single responsibility: orchestration
```

### Endpoint Logic Extraction
**Indicator**: Endpoint handler has CC > 15 or contains loops/LINQ/business rules.

```
Before: PortfolioEndpoints.GetPortfolioSummaryAsync (CC 36, cognitive 45)
  - Transaction grouping, P&L calculation, EUR conversion inline

After: PortfolioSummaryService.ComputeSummaryAsync()
  - Testable service with clear inputs/outputs
  - Endpoint just calls service and returns Results.Ok()
```

### Static Method Extraction to Utilities
**Indicator**: Same method name + similar signature in 2+ files.

```
Before: OlsSlope duplicated in 4 files
After:  MathUtilities.OlsSlope in BullMonitor.Common, called by all 4
```

---

## Tooling Stack

### Built-in (.NET SDK / Visual Studio)

| Tool | What it measures | How to run |
|---|---|---|
| **Roslyn Code Quality Analyzers** (CA1501–CA1506) | Cyclomatic complexity, class coupling, depth of inheritance, maintainability index | Enable in `.editorconfig`; build warns on violations |
| **`Microsoft.CodeAnalysis.Metrics`** NuGet | Full metrics XML report per method/class/namespace | `msbuild /t:Metrics /p:MetricsOutputFile=metrics.xml` |
| **Visual Studio Code Metrics** | Same as above, visual UI | Analyze → Calculate Code Metrics for Solution |
| **VS Dependency Diagrams / Code Maps** | Assembly/namespace/class dependency graphs | Architecture → Code Map |
| **`System.Diagnostics.Metrics`** | Custom app-level metrics (counters, histograms) | Register via `Meter` + `Counter<T>` in code; observe with `dotnet-counters` |
| **dotnet-counters** | Runtime GC, threadpool, HTTP, custom metrics | `dotnet-counters monitor --process-id <pid>` |
| **dotnet-trace** | CPU/allocation traces (cross-platform) | `dotnet-trace collect --process-id <pid>` |

### Recommended Third-Party (Free / OSS)

| Tool | Purpose | Notes |
|---|---|---|
| **Roslynator** (`Roslynator.Analyzers` NuGet) | 500+ analyzers including duplication and simplification | Drop-in, zero config |
| **SonarAnalyzer.CSharp** NuGet | Cognitive complexity, security hotspots | Can run in CI without SonarQube server via `dotnet build` |
| **JetBrains dupFinder** (CLI, free) | Structural code duplication | `dupfinder.exe BullMonitor.sln --output=duplication-report.xml` |
| **JetBrains dotTrace / dotMemory** | Deep CPU/memory profiling | Integrated with VS; `.dtt`/`.dmm` trace files |
| **NDepend** (commercial) | Dependency matrix, code rules, technical debt estimation | CQLinq queries |
| **Benchmark.NET** | Micro-benchmarks with statistical rigor | Already in solution for scoring engine |

### EF Core Specific

| Tool | Purpose |
|---|---|
| **EF Core Query Tags** | Tag queries with caller info for SQL Profiler correlation |
| **`ToQueryString()`** | Inspect generated SQL without executing |
| **MiniProfiler** | Per-request SQL query count and duration |
| **SQL Server Query Store** | Execution plan regression detection |
| **EF Core logging** (`EnableSensitiveDataLogging` + `LogTo`) | See exact SQL + parameters in dev |

## Key Metrics & Thresholds

| Metric | Healthy | Warning | Critical |
|---|---|---|---|
| Cyclomatic Complexity (per method) | ≤ 10 | 11–20 | > 20 |
| Cognitive Complexity (per method) | ≤ 15 | 16–25 | > 25 |
| Maintainability Index | ≥ 60 | 40–59 | < 40 |
| Class Coupling | ≤ 15 | 16–30 | > 30 |
| Depth of Inheritance | ≤ 4 | 5–6 | > 6 |
| Method Length (lines) | ≤ 40 | 41–80 | > 80 |
| Duplication (% of codebase) | < 3% | 3–8% | > 8% |
| DB round-trips per operation | 1–3 | 4–10 | > 10 (N+1) |

## Anti-Patterns to Detect

| Pattern | Detection Method | Fix |
|---|---|---|
| **N+1 Queries** | EF logging shows repeated SELECT in loop | Batch read with `WHERE IN` |
| **God Method** | CC > 25 or LOC > 100 | Extract sub-methods |
| **Feature Flag Debt** | Count `UseRingEngine` branches | Remove dead branch |
| **Over-fetching** | Compare SELECT columns vs. fields actually used | Add `.Select()` projection |
| **Individual Saves** | `SaveChangesAsync` inside loop | `AddRange` + single save |
| **Premature Materialization** | `.ToList()` before filtering | Keep as `IQueryable` |
| **Dead Code** | Obsolete attributes never removed | Delete + migration |
| **Duplicated Static Methods** | Name cross-reference scan | Extract to shared utility |
| **God Class** | CA1506 coupling > 50 | Decompose into focused services |
| **Inline Business Logic in Endpoints** | CC > 15 in endpoint handler | Extract to service |

## References

- [Microsoft: Generate Code Metrics](https://learn.microsoft.com/visualstudio/code-quality/how-to-generate-code-metrics-data)
- [Microsoft: Code Metrics Values](https://learn.microsoft.com/visualstudio/code-quality/code-metrics-values)
- [Microsoft: EF Core Performance](https://learn.microsoft.com/ef/core/performance/)
- [Microsoft: EF Core Efficient Updating](https://learn.microsoft.com/ef/core/performance/efficient-updating)
- [Microsoft: .NET Source Code Analysis](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview)
- [Microsoft: System.Diagnostics.Metrics](https://learn.microsoft.com/dotnet/core/diagnostics/metrics)
- [Roslynator GitHub](https://github.com/dotnet/roslynator)
- [SonarAnalyzer.CSharp](https://www.nuget.org/packages/SonarAnalyzer.CSharp)
