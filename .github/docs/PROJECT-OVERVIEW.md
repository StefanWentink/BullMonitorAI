# Project Overview

BullMonitor is a .NET 10 / Angular 19 stock-analysis application.

- **Back-end**: Minimal API, EF Core (SQL Server), primary-constructor DI throughout.
- **Front-end**: Angular 19 standalone components with signals.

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

---

## Placement Rules

- **Interfaces / DTOs / domain models** → Abstractions projects, never implementation projects.
- **Extension methods** → same project as the type, or closest Abstractions project.
- **EF entities** → `BullMonitor.Data.Abstractions`. **Configurations/migrations** → `BullMonitor.Data.EF`.
- **Endpoint handlers** → static methods in `BullMonitor.Api/Endpoints/` classes, never inline lambdas.
- **Contracts** (request/response records) → `BullMonitor.Api/Contracts/`.
- **`Program.cs`** → only DI registration + `app.MapXxx()` invocations.

---

## Performance Notes

- **TipRanks**: cookie-based auth; `FetchPayloadModels` works for any tab name without code changes.
- **`StockAnalysisQuery.GetPriceAnchors`**: two separate window queries (GROUP BY + ROW_NUMBER) — avoid loading full price history.
- **RS Rating percentile**: single in-process O(N log N) sort after two batch DB queries.
