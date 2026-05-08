---
name: code-health-analysis
description: Codebase architecture analysis — tooling, metrics, patterns, and remediation strategies
version: 1.0.0
---

# Code Health & Architecture Analysis

## Philosophy

**Measure before changing.** Never refactor speculatively. Every structural change must be justified by a metric (complexity, duplication ratio, coupling score, I/O round-trip count, or profiling data).

## Tooling Stack

### Built-in (.NET SDK / Visual Studio)

| Tool | What it measures | How to run |
|---|---|---|
| **Roslyn Code Quality Analyzers** (CA1501–CA1506) | Cyclomatic complexity, class coupling, depth of inheritance, maintainability index | Enable in `.editorconfig`; build warns on violations |
| **`Microsoft.CodeAnalysis.Metrics`** NuGet | Full metrics XML report per method/class/namespace | `msbuild /t:Metrics /p:MetricsOutputFile=metrics.xml` |
| **Visual Studio Code Metrics** | Same as above, visual UI | Analyze → Calculate Code Metrics for Solution |
| **VS Dependency Diagrams / Code Maps** | Assembly/namespace/class dependency graphs | Architecture → Code Map |
| **dotnet-counters** | Runtime GC, threadpool, HTTP metrics | `dotnet-counters monitor --process-id <pid>` |
| **dotnet-trace** | CPU/allocation traces (cross-platform) | `dotnet-trace collect --process-id <pid>` |

### Recommended Third-Party (Free / OSS)

| Tool | Purpose | Notes |
|---|---|---|
| **Roslynator** (`Roslynator.Analyzers` NuGet) | 500+ analyzers including duplication and simplification | Drop-in, zero config |
| **SonarAnalyzer.CSharp** NuGet | Duplication detection, cognitive complexity, security hotspots | Can run in CI without SonarQube server via `dotnet build` |
| **JetBrains dupFinder** (CLI, free) | Structural code duplication | `dupfinder.exe BullMonitor.sln --output=duplication-report.xml` |
| **JetBrains dotTrace / dotMemory** | Deep CPU/memory profiling | Integrated with VS; `.dtt`/`.dmm` trace files |
| **NDepend** (commercial) | Dependency matrix, code rules, technical debt estimation | Best for large codebases; CQLinq queries |
| **Benchmark.NET** | Micro-benchmarks with statistical rigor | Already in solution for scoring engine |

### EF Core Specific

| Tool | Purpose |
|---|---|
| **EF Core Query Tags** | Tag queries with caller info for SQL Profiler correlation |
| **`ToQueryString()`** | Inspect generated SQL without executing |
| **MiniProfiler** or **Glimpse** | Per-request SQL query count and duration |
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

## Roslyn Analyzer Configuration

Enable these rules in `.editorconfig` for automated enforcement:

```ini
# Code Metrics
dotnet_diagnostic.CA1501.severity = warning   # Avoid excessive inheritance (depth > 5)
dotnet_diagnostic.CA1502.severity = warning   # Avoid excessive complexity (CC > 25)
dotnet_diagnostic.CA1505.severity = warning   # Avoid unmaintainable code (MI < 20)
dotnet_diagnostic.CA1506.severity = warning   # Avoid excessive class coupling (> 95)

# Performance
dotnet_diagnostic.CA1860.severity = warning   # Prefer Length/Count over Any()
dotnet_diagnostic.CA1861.severity = warning   # Avoid constant arrays as arguments
dotnet_diagnostic.CA1869.severity = warning   # Cache JsonSerializerOptions

# Roslynator extras (if installed)
dotnet_diagnostic.RCS1163.severity = suggestion  # Unused parameter
dotnet_diagnostic.RCS1036.severity = suggestion  # Remove redundant empty line
```

## EF Core Performance Patterns

### Batch Reads (eliminate N+1)

```csharp
// BAD: N+1 — one query per stock
foreach (var stock in stocks)
{
    var data = await query.GetAnalysisData(stock.Id, ct);
    results.Add(engine.Compute(data));
}

// GOOD: Single batch read, then in-memory compute
var allData = await query.GetAnalysisDataBatch(stockIds, ct);
var results = allData.Select(d => engine.Compute(d)).ToList();
```

### Batch Writes (bulk insert snapshots)

```csharp
// BAD: SaveChanges per entity
foreach (var snapshot in snapshots)
{
    context.Add(snapshot);
    await context.SaveChangesAsync(ct);
}

// GOOD: Single SaveChanges for entire batch
context.AddRange(snapshots);
await context.SaveChangesAsync(ct);

// BETTER: ExecuteUpdate for mass mutations (EF Core 7+)
await context.Scores
    .Where(s => s.Date == today)
    .ExecuteDeleteAsync(ct);
```

### Query Projection (avoid over-fetching)

```csharp
// BAD: Load entire entity when only 3 fields needed
var stock = await context.Stocks.FirstAsync(s => s.Id == id);

// GOOD: Project only needed fields
var dto = await context.Stocks
    .Where(s => s.Id == id)
    .Select(s => new { s.Symbol, s.ConvictionScore, s.LastUpdated })
    .FirstAsync(ct);
```

## Architecture Analysis Workflow

### Phase 0: Research & Tooling Setup (this phase)
1. Install `Microsoft.CodeAnalysis.Metrics` in `Directory.Build.props`
2. Configure `.editorconfig` with CA1501–CA1506 thresholds
3. Install Roslynator analyzer package
4. Create a `scripts/` folder with PowerShell scripts for metrics generation
5. Document baseline metrics

### Phase A: Static Analysis
1. Run `msbuild /t:Metrics` → parse XML for CC > 15 methods
2. Run dupFinder → identify structural clones
3. Generate dependency graph → verify no circular references
4. Count lines per method → flag > 80

### Phase B: I/O Audit
1. Enable EF Core query logging in test environment
2. Run recalculation for 10 stocks → count SQL statements
3. Identify N+1 patterns (queries inside loops)
4. Measure total round-trips for full recalc
5. Profile with `dotnet-trace` for wall-clock breakdown

### Phase C: Recommendations
1. Rank hotspots by (complexity × change-frequency)
2. Propose batch-read architecture for recalculation
3. Define measurable targets (recalc < 30s, CC < 20, zero N+1)
4. Create implementation tickets with effort estimates

## Anti-Patterns to Detect

| Pattern | Detection Method | Fix |
|---|---|---|
| **N+1 Queries** | EF logging shows repeated SELECT in loop | Batch read with `WHERE IN` |
| **God Method** | CC > 25 or LOC > 100 | Extract sub-methods |
| **Feature Flag Debt** | Count `UseRingEngine` branches | Remove dead branch (#13) |
| **Over-fetching** | Compare SELECT columns vs. fields actually used | Add `.Select()` projection |
| **Individual Saves** | `SaveChangesAsync` inside loop | `AddRange` + single save |
| **Premature Materialization** | `.ToList()` before filtering | Keep as `IQueryable` |
| **Dead Code** | Obsolete attributes never removed | Delete + migration |

## References

- [Microsoft: Generate Code Metrics](https://learn.microsoft.com/visualstudio/code-quality/how-to-generate-code-metrics-data)
- [Microsoft: Code Metrics Values](https://learn.microsoft.com/visualstudio/code-quality/code-metrics-values)
- [Microsoft: EF Core Performance](https://learn.microsoft.com/ef/core/performance/)
- [Microsoft: EF Core Efficient Updating](https://learn.microsoft.com/ef/core/performance/efficient-updating)
- [Microsoft: .NET Source Code Analysis](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview)
- [Roslynator GitHub](https://github.com/dotnet/roslynator)
- [SonarAnalyzer.CSharp](https://www.nuget.org/packages/SonarAnalyzer.CSharp)
- [JetBrains dupFinder](https://www.jetbrains.com/help/resharper/dupFinder.html)
