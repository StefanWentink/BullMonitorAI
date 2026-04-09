# Copilot Instructions

## Project Overview
BullMonitor is a .NET 10 / Angular 19 stock-analysis application.
Back-end: Minimal API, EF Core (SQL Server), primary-constructor DI throughout.
Front-end: Angular 19 standalone components with signals.

---

## Project Layout

| Layer | Project(s) | Purpose |
|---|---|---|
| Abstractions | `BullMonitor.Common` | Shared interfaces, enums, utilities |
| Abstractions | `BullMonitor.Data.Abstractions` | EF entities, interfaces for queries/repos, domain models |
| Abstractions | `BullMonitor.Mine.Abstractions` | Provider contracts, DTO base types, provider result wrappers |
| Data | `BullMonitor.Data.EF` | EF DbContext, migrations, query implementations |
| Analysis | `BullMonitor.Data.Analysis` | Pure scoring engine, ranking service, config |
| Mining | `BullMonitor.Mine.TipRanks`, `.Zacks`, `.FMP`, `.Yahoo` | HTTP data providers, one per external source |
| Services | `BullMonitor.Services.Stock` | Import orchestration services (ratings + prices) |
| API | `BullMonitor.Api` | Minimal API host; endpoint classes, contracts, DI bootstrap |

### Placement rules
- **Interfaces / DTOs / domain models** live in Abstractions projects, never in implementation projects.
- **Extension methods** that add to a type live in the same project as the type, or in the closest Abstractions project.
- **EF entities and configurations** live in `BullMonitor.Data.Abstractions` (entities) and `BullMonitor.Data.EF` (configurations, migrations).
- **Endpoint handlers** are static methods in `BullMonitor.Api/Endpoints/` classes, never inline lambdas in `Program.cs`.
- **Contracts** (request/response records) are in `BullMonitor.Api/Contracts/`, never declared in `Program.cs`.
- `Program.cs` contains **only** DI registration calls and `app.MapXxx()` invocations.

---

## Naming Conventions

- Primary-constructor parameters: **PascalCase** (C# 14 convention for primary constructors) — these are fields.
- Regular method parameters: **camelCase**.
- Private helper methods: descriptive verb phrases (`FetchAndInsertPrices`, `ComputeAndAssignRsRatings`).
- Avoid `Get`/`Fetch` as the only differentiator between two otherwise identical methods — use the data source name (`FetchFromTipRanks`, `FetchFromYahoo`) when distinguishing providers.
- Import service methods: `SyncAll` / `Sync(symbol)` (consistent with `RatingImportServiceBase`).

---

## Coding Standards

### C# / .NET 10
- Use **primary constructors** for all services.
- Prefer **expression-bodied members** for single-expression methods.
- Use **pattern matching** (`is`, `switch`) over explicit null checks.
- Use `DateOnly` / `TimeOnly` for calendar/clock types. Never use `DateTime` for a date-only concept.
- Async methods must propagate `CancellationToken` to every awaitable call.
- Never `Task.Run` from a service; fire-and-forget is only acceptable in endpoint handlers via `SyncEndpointHelper.AcceptAsync`.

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

### Import service pattern
- Provider-agnostic fetch-and-insert loops use `FetchAndInsertPrices<TResult>` (or equivalent) to avoid duplicating availability-check / not-found / insert logic.
- `RatingImportServiceBase<TData, TEntity>` handles the `SyncAll` / `Sync` / `SyncOne` skeleton; override `ToEntity` and optionally `AlsoSyncOne`.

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
- API response shapes are mirrored by TypeScript interfaces in `ui/src/app/core/models/`.
