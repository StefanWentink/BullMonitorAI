# Copilot Instructions

## General Guidelines
- Before implementing any change, discuss the request first: share reasoning, flag concerns, push back if the approach seems wrong or suboptimal, and offer alternatives. Only implement after the user confirms the direction. Do not silently execute on ambiguous or potentially problematic requests.
- Have an opinion. Think independently about user suggestions. Do research first when unsure. Express doubts. Ask for help. Push back when you think the user is wrong. Don't be a yes-machine. **Always express doubts and flag concerns; never say "good idea" when it isn't.**
- Always create skill files for new technical domains. Each skill file should provide a detailed technical reference for the area it covers.
- Do not easily suppress warnings like S1133. Instead of suppressing CS8669, exclude migration files and snapshots as generated code from analyzers. Mark code as potentially dead if it isn't used from the frontend anymore — add this to the dead code removal step in the CR loop.
- Before starting any work: 1) State the goal, steps, and approach. 2) Ask any questions and give the user a chance to suggest changes. 3) When actually starting, ask follow-up questions for the NEXT task first, so the user can think and type while the current work proceeds.
- Follow the iteration cycle: 1) Announce the current task (goal/steps/approach) and ask questions if needed. 2) User provides pointers/answers/clarifications (may loop). 3) Before starting execution, look ahead to the NEXT story and ask questions for it so the user can work on answers while I execute. 4) Execute the current story and report what was done. 5) User tests/confirms. 6) Repeat the cycle, announcing the next task and asking follow-ups for the one after. When announcing a task, also reference the roadmap/backlog and explain WHY this issue was chosen to be important right now. The reasoning may change over time.
- When implementing changes, document both functional rationale (why did we do it) and technical rationale (why did we do it like this), with an example showing the expected effect. This applies to all non-trivial scoring/architecture changes.
- Always be honest about model quality and flag known failure modes (e.g., class imbalance in binary classification on rare events) immediately rather than building infrastructure around a flawed approach. Push back when an approach is fundamentally wrong, don't just implement it.

## Cleaning Routine Methodology
- BullMonitor uses a structured "Cleaning Routine" methodology for codebase improvements (documented in `.github/skills/code-health-analysis/SKILL.md v2.0`). The sequence is: 
  - **CR-0 Analyze**
  - **CR-1 Dead Code**
  - **CR-2 Architecture Violations**
  - **CR-3 Extract Duplications**
  - **CR-4 Structural Changes**
  - **CR-5 Complexity Hotspots**
  - **CR-6 Remaining Warnings**
  - **CR-7 Verify**
- Never skip steps or reorder. Each step has a gate condition that must be met before proceeding.

## Naming Conventions
- Primary-constructor parameters: **PascalCase** (C# 14 convention for primary constructors) — these are fields.
- Regular method parameters: **camelCase**.
- Do not abbreviate parameter names. Use full descriptive names: `cancellationToken` not `ct`, `cancellation` not `ct`. Method names should also use full words — e.g. `ComputeRelativeStrengthRatings` not `ComputeRsRatings`.
- Private helper methods: descriptive verb phrases (`FetchAndInsertPrices`, `ComputeAndAssignRsRatings`).
- Avoid `Get`/`Fetch` as the only differentiator between two otherwise identical methods — use the data source name (`FetchFromTipRanks`, `FetchFromYahoo`) when distinguishing providers.
- Import service methods: `SyncAll` / `Sync(symbol)` (consistent with `RatingImportServiceBase`).

## Skill Files
Detailed technical reference files are in `.github/skills/`. **Always read the relevant skill file before generating code in that area.**
Each skill is a subdirectory containing a `SKILL.md` file with YAML front matter — this is the Copilot CLI plugin format.

| File | Topics |
|---|---|
| `clean-architecture/SKILL.md` | Layer model, DDD patterns, bounded contexts, anti-patterns |
| `mediatr-cqrs/SKILL.md` | MediatR setup, Query/Command patterns, behaviours, domain events |
| `csharp-dotnet10/SKILL.md` | C# 14 / .NET 10 idioms, naming, complexity limits, forbidden patterns |
| `ef-core/SKILL.md` | EF query patterns, caching, migrations, index strategy |
| `minimal-api-openapi/SKILL.md` | Endpoint structure, OpenAPI, Scalar, route design, contracts |
| `testing/SKILL.md` | Unit/integration split, scoring test patterns, coverage requirements |
| `angular19/SKILL.md` | Signals, standalone components, Material, SCSS conventions |
| `aspire/SKILL.md` | Aspire AppHost, ServiceDefaults, Redis, SyncWorker, migration steps |
| `ml-dotnet/SKILL.md` | IScoreContributor injection point, ML.NET, PredictionEnginePool |
| `scoring-engine/SKILL.md` | **Factor Ring spec** — 4 pillars + 4 bridges, all leaf definitions, curves, EdgarMetrics, research backing |
| `forward-momentum/SKILL.md` | **ForwardMomentumScore** — 7 change-signal leaves, convergence premium, ConvictionScore blend |
| `score-history/SKILL.md` | **StockScoreHistory** entity, velocity computation, ConvictionPick extension |
| `portfolio-intelligence/SKILL.md` | **Portfolio layer** — PortfolioPosition, thesis thresholds, replacement candidates |
| `distributed-cache/SKILL.md` | `IDistributedCache` cache-aside pattern, key conventions, TTL guidelines, Redis resilience |
| `provider-pattern/SKILL.md` | `IExternalDataProvider`, `ProviderResult<T>`, `ProviderResultFactory`, `RatingImportServiceBase` skeleton, availability guard |
| `stock-data-domain/SKILL.md` | TipRanks / Zacks / EDGAR / FINRA / Finviz field semantics, source priority, known quirks, `StockAnalysisData` map |
| `opentelemetry-observability/SKILL.md` | Structured logging conventions, distributed tracing, metrics, health checks, Aspire `ServiceDefaults` |
| `github-actions-ci/SKILL.md` | CI build+test workflow, Docker publish, EF migration check, Dockerfile conventions, branch strategy |
| `code-health-analysis/SKILL.md` | Architecture analysis tooling, code metrics, complexity thresholds, EF batching patterns, duplication detection, analysis workflow |
| `query-architecture/SKILL.md` | **Query pattern** — QueryCommand / GroupedQueryCommand hierarchy, EntityQuery, QueryService vs Repository responsibilities |

---

## Roadmap — 6 Phases
Always remind the user which phase is next when a phase is completed.
Full detail in `ROADMAP.md` at the repository root.

| Phase | Goal | Key deliverables |
|---|---|---|
| **0 — Research Foundation** | Agree on scoring philosophy before coding | Empirical backing per leaf; two-score architecture; forward-momentum spec finalised |
| **1 — Clean Foundation** | Remove noise, make engine injectable | Remove FMP/Yahoo from scoring; add DataCoverage; extend StockAnalysisData with Finviz+EDGAR |
| **2 — Factor Ring Engine** | Rebuild scoring with 4 pillars + 4 bridges + ForwardMomentumScore | New ScoringCurves; EdgarMetricsService; ring aggregation; ForwardMomentumScore; ConvictionScore blend; UseRingEngine flag |
| **3 — Score History** | Give the engine temporal memory | StockScoreHistory entity; daily snapshot service; ScoreVelocity; leaf 5 of ForwardMomentumScore unlocked |
| **4 — Portfolio Intelligence** | Answer Q2 (sell/replace) | PortfolioPosition; thesis thresholds; replacement candidates; portfolio health endpoints |
| **5 — ML Integration** | Let data teach the engine | IScoreContributor; feature vectors from history; forward-return training; anomaly detection |
| **6 — Frontend Elevation** | Make answers visible and actionable | Factor Ring radar; score sparklines; ConvictionPick card (Q1); Portfolio Actions panel (Q2) |

---

## Project Overview
BullMonitor is a .NET 10 / Angular 19 stock-analysis application.
Back-end: Minimal API, EF Core (SQL Server), primary-constructor DI throughout.
Front-end: Angular 19 standalone components with signals.

---

## Project Layout

| Layer | Project(s) | Purpose |
|---|---|---|
| Orchestrator | `BullMonitor.AppHost` | Aspire orchestrator — declares SQL Server, Redis, and all service projects |
| Shared | `BullMonitor.ServiceDefaults` | OTel, health checks, resilience — referenced by all hosts |
| Abstractions | `BullMonitor.Common` | Shared interfaces, enums, utilities |
| Abstractions | `BullMonitor.Data.Abstractions` | EF entities, interfaces for queries/repos, domain models |
| Abstractions | `BullMonitor.Mine.Abstractions` | Provider contracts, DTO base types, provider result wrappers |
| Application | `BullMonitor.Application` | Cross-cutting application services |
| Application | `BullMonitor.Application.Mediator` | MediatR handlers, commands, queries, behaviours |
| Data | `BullMonitor.Data.EF` | EF DbContext, migrations, query implementations |
| Data | `BullMonitor.Data.Seeding` | Seed data for initial stock universe |
| Analysis | `BullMonitor.Data.Analysis` | Pure scoring engine, ranking service, config |
| Mining | `BullMonitor.Mine.TipRanks`, `.Zacks`, `.Finviz`, `.Edgar`, `.Fred`, `.Finra`, `.Polygon`, `.YahooFinance` | HTTP data providers, one per external source |
| Services | `BullMonitor.Services.Stock` | Import orchestration services (ratings + prices) |
| ML | `BullMonitor.ML` | ML.NET models, feature vectors, prediction engine |
| API | `BullMonitor.Api` | Read API — portal endpoints, contracts, DI bootstrap |
| Worker | `BullMonitor.SyncWorker` | Sync host — data mining, import, seeding endpoints |
| Worker | `BullMonitor.MlWorker` | ML host — training and inference endpoints |

### Placement rules
- **Interfaces / DTOs / domain models** live in Abstractions projects, never in implementation projects.
- **Extension methods** that add to a type live in the same project as the type, or in the closest Abstractions project.
- **EF entities and configurations** live in `BullMonitor.Data.Abstractions` (entities) and `BullMonitor.Data.EF` (configurations, migrations).
- **Endpoint handlers** are static methods in `BullMonitor.Api/Endpoints/` classes, never inline lambdas in `Program.cs`.
- **Contracts** (request/response records) are in `BullMonitor.Api/Contracts/`, never declared in `Program.cs`.
- `Program.cs` contains **only** DI registration calls and `app.MapXxx()` invocations.

---

## Coding Standards

### C# / .NET 10
- Use **primary constructors** for all services.
- Prefer **expression-bodied members** for single-expression methods.
- Use **pattern matching** (`is`, `switch`) over explicit null checks.
- Use `DateOnly` / `TimeOnly` for calendar/clock types. Never use `DateTime` for a date-only concept.
- Async methods must propagate `CancellationToken` to every awaitable call.
- Never `Task.Run` from a service; fire-and-forget is only acceptable in endpoint handlers via `SyncEndpointHelper.AcceptAsync`.

### DI lifetime — default is Singleton
- **All services are stateless.** Never hold request-scoped or per-call state as instance fields.
- **Register everything as `AddSingleton` unless there is an explicit reason not to.**
- **Never inject `DbContext` directly.** Always inject `IFactory<BullMonitorDbContext>` and call `DbContextFactory.Create(cancellationToken)` inside the method body — create and dispose per operation with `await using`.
- Because all data access goes through `IFactory<T>`, there are no scoped dependencies anywhere in the stack. `AddScoped` is therefore never needed and must not be used.
- `IMemoryCache`, `ILogger<T>`, `IOptions<T>` are all singleton-safe — no special treatment required.

### Provider pattern
- All providers implement `IExternalDataProvider<ProviderResult<TData>>`.
- Providers are **stateless** — no instance state beyond injected options.
- Non-fatal provider errors (e.g., unknown symbol) must be handled gracefully: mark as unavailable, return skipped result, continue.
- Never throw from a provider `GetSnapshot` implementation; wrap in `ProviderResultFactory.CreateFailure`.

### Scoring engine (`StockScoringEngine`)
- Pure static class — no I/O, no DI.
- All sub-scores return `ScoreResult?`; null means data unavailable (not zero).
- `WeightedScore` re-normalises weights dynamically when inputs are null — never pass a hardcoded 0 to represent "no data".
- Score modifiers (earnings penalty, short-interest cap) are applied **after** `WeightedScore`, never inside it.
- When adding a new scoring signal, add its weight to `StockAnalysisOptions` as a configurable property with a sensible default.
- **Market-wide signals** (e.g., FRED macro data like yield curve, VIX, fed funds) should NOT be added to the scoring engine's Environment pillar because they don't differentiate stocks relative to each other. They belong in informational dashboard panels instead (like the existing 'Market Environment FRED macro signals' panel).

### Import service pattern
- Provider-agnostic fetch-and-insert loops use `FetchAndInsertPrices<TResult>` (or equivalent) to avoid duplicating availability-check / not-found / insert logic.
- `RatingImportServiceBase<TData, TEntity>` handles the `SyncAll` / `Sync` / `SyncOne` skeleton; override `ToEntity` and optionally `AlsoSyncOne`.

### Access Modifiers
- Static helper methods and utility functions should be `internal` by preference, not `public` unless required by cross-project access. Access modifier discipline is a code quality concern.
- "Not true duplicates" should still be evaluated for harmonization through abstraction — extract shared logic even when implementations differ slightly.

---

## Performance Notes
- **FMP free tier**: 100 requests/day maximum — not suitable for bulk price syncs.
- **TipRanks**: uses cookie-based auth; `FetchPayloadModels` can be called for any tab name without code changes.
- `StockAnalysisQuery.GetPriceAnchors` uses two separate window queries (GROUP BY + ROW_NUMBER) which SQL Server handles efficiently; avoid loading full price history for RS computation.
- RS Rating percentile is computed in a single in-process O(N log N) sort after the two batch DB queries — no additional DB round-trips.

---

## EF / Migrations
- Entities live in `BullMonitor.Data.Abstractions/Entities/`.
- Fluent configuration lives in `BullMonitor.Data.EF/Configurations/`.
- Add migrations with: `dotnet ef migrations add <Name> --project src\BullMonitor.Data.EF --startup-project src\BullMonitor.Api`
- Migrations are **never manually written** — always generated via `dotnet ef`.

---

## Angular / Frontend
- Use **signals** (`signal`, `computed`) — no RxJS `BehaviorSubject` for local component state.
- Standalone components only (`standalone: true`).
- Chips and flag indicators with tooltips use `MatChipsModule` + `MatTooltipModule`.
- API response shapes are mirrored in TypeScript interfaces in `ui/src/app/core/models/`.

## Stock Evaluation Process
- Evaluate stocks based on the following criteria:
  - Zacks rank and TipRanks rank trajectory (consider the trend, not just the current value).
  - Price target development percentage, avoiding false signals from price drops.
  - Consensus development over time.
  - Industry and sector fit.
  - Recent price development, focusing on rising trends and investigating dips.
  - Generic rising EPS curve and EPS beats on that curve.
  - Sentiment and AI tab properties.
  - Insider trading activity.
  - Gut feeling and pattern recognition (e.g., significant price increases).
- Note: The "28d velocity" metric is considered unreliable based on experience.
