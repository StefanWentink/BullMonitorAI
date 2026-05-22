# Architecture Target — "If I Built BullMonitor Today"

> **Purpose**: This document describes the ideal architecture for BullMonitor as a north star.
> It is NOT a rewrite plan — it's a refactoring target. Each section describes what "done" looks like.
> Use this to guide incremental decisions: when touching a file, move it toward this vision.

---

## Core Philosophy

```
Score stocks honestly. Show the user what to buy, what to sell, and prove it works.
Every line of code serves one of those three goals or it doesn't belong.
```

---

## Project Structure (Target)

```
src/
├── BullMonitor.AppHost/                 # Aspire orchestrator (unchanged)
├── BullMonitor.ServiceDefaults/         # OTel, health, resilience (unchanged)
│
├── BullMonitor.Domain/                  # NEW: replaces Data.Abstractions
│   ├── Entities/                        # EF entities (anaemic — no business logic)
│   ├── ValueObjects/                    # DateRange, Score, Ticker, Money
│   ├── Enums/
│   ├── Interfaces/                      # Repository + Query contracts
│   └── Models/                          # Domain models (rich, not DTOs)
│
├── BullMonitor.Application/             # CQRS orchestration
│   ├── Commands/                        # Write operations (sync, portfolio, scoring)
│   ├── Queries/                         # Read operations (analysis, leaderboards)
│   ├── Behaviours/                      # MediatR pipeline (logging, validation, caching)
│   └── Interfaces/                      # Application-level contracts
│
├── BullMonitor.Scoring/                 # NEW: extracted from Data.Analysis
│   ├── Engine/                          # ScoringEngine (pure, no I/O, <80 LOC per method)
│   │   ├── Pillars/                     # One file per pillar (Foundation, CurrentSignal, SignalMomentum, RelativePositioning)
│   │   ├── Leaves/                      # One file per leaf or leaf-group
│   │   ├── Gates/                       # ConvictionGate, GemBoost
│   │   └── Curves/                      # ScoringCurves (static math)
│   ├── Narratives/                      # StockNarrativeEngine
│   ├── Sell/                            # SellAnalysis (pure evaluation)
│   └── Configuration/                   # StockAnalysisOptions, weight constants
│
├── BullMonitor.Portfolio/               # NEW: extracted from Data.Analysis
│   ├── Intelligence/                    # PortfolioIntelligenceService
│   ├── ThesisEvaluation/               # Thesis-broken detection
│   └── Replacement/                     # Switch opportunity scoring
│
├── BullMonitor.Infrastructure/          # NEW: replaces Data.EF + Services.Stock
│   ├── Persistence/                     # DbContext, configurations, migrations
│   ├── Queries/                         # Query implementations (read-optimised)
│   ├── Repositories/                    # Write implementations
│   └── Caching/                         # IDistributedCache implementations
│
├── BullMonitor.Providers/               # Replaces Mine.* (all providers in one project)
│   ├── TipRanks/
│   ├── Zacks/
│   ├── Finviz/
│   ├── Edgar/
│   ├── Fred/
│   ├── Finra/
│   ├── Polygon/
│   └── Shared/                          # IExternalDataProvider, ProviderResult<T>, retry policies
│
├── BullMonitor.ML/                      # ML pipeline (unchanged, disabled until F1 > 0.10)
│
├── BullMonitor.Api/                     # Read-only portal API
│   ├── Endpoints/                       # Static handler methods (grouped by domain)
│   ├── Contracts/                       # Request/Response records
│   └── Program.cs                       # DI + MapXxx only
│
└── BullMonitor.Worker/                  # Sync + ML training host
    ├── Endpoints/                       # Sync triggers, ML triggers
    ├── Jobs/                            # Background jobs (compaction, snapshots)
    └── Program.cs

ui/                                      # Angular 19 (unchanged structure)

tst/
├── BullMonitor.Scoring.Tests/           # Pure unit tests (no DB, no DI)
├── BullMonitor.Application.Tests/       # Integration tests (in-memory DB)
├── BullMonitor.Infrastructure.Tests/    # Query tests (real DB or SQLite)
└── BullMonitor.Backtest/                # Backtesting scenarios
```

### Key Differences from Current

| Current | Target | Why |
|---|---|---|
| `Data.Abstractions` (entities + interfaces + models mixed) | `Domain` (clear entity/VO/model separation) | Entities are persistence concerns; models are domain concepts |
| `Data.Analysis` (1 project, 5 god-classes) | `Scoring` + `Portfolio` (separated, decomposed) | Scoring is pure math; portfolio is business logic — different change frequencies |
| 8 `Mine.*` projects | 1 `Providers` project with folders | They share identical patterns; separate projects add build overhead with zero benefit |
| `Services.Stock` (import orchestration) | Commands in `Application` | Import is a command, not a "service layer" |
| `Application.Mediator` (handlers) | Merged into `Application` | No reason for two application projects |

---

## Scoring Engine (Target Architecture)

```csharp
// Each pillar is its own file with methods ≤80 LOC
internal static class FoundationPillar
{
    internal static ScoreDimension? Compute(StockAnalysisData data) { ... }
}

// The engine is a thin orchestrator
internal sealed class ScoringEngine
{
    internal FourPillarResult Score(StockAnalysisData data)
    {
        var foundation = FoundationPillar.Compute(data);
        var currentSignal = CurrentSignalPillar.Compute(data);
        var signalMomentum = SignalMomentumPillar.Compute(data);
        var relativePositioning = RelativePositioningPillar.Compute(data);

        var raw = AggregateSubpillars([...]);
        var (final, gates) = ConvictionGate.Apply(raw, foundation, currentSignal, signalMomentum, relativePositioning, data);

        return new FourPillarResult(foundation, currentSignal, signalMomentum, relativePositioning, final, gates);
    }
}
```

### Rules
- **Every leaf** is a pure function: `(StockAnalysisData) → double?`
- **No I/O** inside the scoring engine — ever
- **Null = no data**, not zero. Coverage penalty handles missing leaves automatically.
- **Weights are constants** in the pillar file, not scattered across config
- **GemBoost registry** lives next to the engine, not in options

---

## Data Flow (Target)

```
[Provider] → raw HTTP → [ProviderResult<T>]
    ↓
[ImportCommand] → validates, maps → [Entity] → [Repository.Save()]
    ↓
[ScoringCommand] → loads via [QueryService] → builds [StockAnalysisData] → [ScoringEngine.Score()] → [StockScoreHistory]
    ↓
[API Query] → reads [StockScoreHistory] + [StockAnalysisData] → maps to [Contract] → JSON
```

### Principles
- **Commands** write. **Queries** read. Never mix.
- **StockAnalysisData** is the single read-model for scoring — fully hydrated, no lazy loading
- **No service** should need more than 3 constructor dependencies (if it does, it has too many responsibilities)
- **CancellationToken** propagates everywhere. No exceptions.

---

## Patterns & Conventions

### DI
- **Everything singleton** (stateless services, IFactory<DbContext> for DB access)
- **Primary constructors** with PascalCase parameters
- **No** `AddScoped` / `AddTransient` unless justified in a comment

### Naming
- `I{Thing}Query` — reads (returns data, no side effects)
- `I{Thing}Repository` — writes (mutates state)
- `{Thing}Command` / `{Thing}Query` — MediatR CQRS messages
- No abbreviations. `cancellationToken` not `ct`. `stockId` not `sId`.

### Error Handling
- Providers: never throw from public methods. Return `ProviderResult<T>` with success/failure.
- Services: throw on programming errors. Return null/empty on "no data" conditions.
- API: let exceptions bubble to global handler. Return typed error responses from validation.

### Testing
- **Scoring tests** are pure unit tests — no mocking, no DI container, no DB
- **Application tests** use in-memory DB + real MediatR pipeline
- **Provider tests** use recorded HTTP responses (Verify snapshots)
- **Backtest** is its own test project with real DB access

---

## What "Done" Looks Like (Metrics)

| Metric | Current | Target |
|---|---|---|
| Projects | 34 | ~14 (consolidate Mine.*, merge Application projects) |
| Warnings | 0 | 0 (maintain) |
| Max method LOC | 156 | ≤80 |
| Max file LOC | 1,905 | ≤600 (god-class decomposed) |
| Scoring engine files | 2 (1,905 + 1,208 LOC) | ~20 files (1 per pillar + leaves) |
| Migration files | 1 | 1 (maintain, flatten on major versions) |
| Test coverage (scoring) | ~60% | ≥90% (pure functions are trivially testable) |
| Constructor dependencies max | 8+ | ≤4 |

---

## Migration Path (How to Get There Incrementally)

**Do NOT do these all at once.** Each is a standalone PR:

| Order | Change | Effort | Risk |
|---|---|---|---|
| 1 | Extract `ScoringEngine` pillar methods into separate files (same project) | S | None |
| 2 | Extract `PortfolioIntelligenceService` into `BullMonitor.Portfolio` project | M | Low |
| 3 | Consolidate `Mine.*` into `BullMonitor.Providers` (folder per provider) | M | Low |
| 4 | Merge `Application.Mediator` into `Application` | S | None |
| 5 | Rename `Data.Abstractions` → `Domain`, reorganise into entities/VOs/models | M | Low |
| 6 | Rename `Data.EF` → `Infrastructure`, add Queries/Repositories folders | S | None |
| 7 | Extract `SellAnalysis` + `StockNarrativeEngine` into `Scoring` project | M | Low |
| 8 | E-18: Create `BullMonitor.Worker` (already designed) | L | Med |
| 9 | Decompose `StockAnalysisService` into focused query handlers | L | Med |
| 10 | Add value objects (`Score`, `Ticker`, `Money`) where primitives are overloaded | M | Low |

**Rule**: Never do step N+1 until step N builds green and tests pass.

---

## Anti-Patterns to Avoid

| Don't | Do Instead |
|---|---|
| God-class "Service" with 20 methods | Focused handlers (1 query = 1 handler) |
| `DateTime.UtcNow` scattered in logic | Inject `TimeProvider`, use in tests |
| Magic numbers in scoring | Named constants with `// source: [paper/backtest]` comments |
| Returning tuples from queries | Define named records (even small ones) |
| `Task.Run` for fire-and-forget | `IHostedService` or `Channel<T>` for background work |
| Catching exceptions to return null | Let it fail loudly; handle at boundary |
| Comments explaining *what* | Code that reads naturally; comments explain *why* |

---

## When to Reference This Document

- **Starting a new file**: Check if it belongs in the target structure
- **Refactoring**: Move toward target, not away from it
- **PR review**: Does this change increase or decrease alignment with target?
- **New feature**: Where does it live in the target structure?

This is a living document. Update it when decisions change.
