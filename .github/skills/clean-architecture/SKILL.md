---
name: clean-architecture
description: >-
  Clean Architecture layer model, DDD patterns, bounded contexts, anti-patterns for BullMonitor
---

# Clean Architecture & DDD — BullMonitor Reference

## Layer model

```
┌──────────────────────────────────────────────┐
│  Presentation / API                          │  BullMonitor.Api
│  Thin endpoints — dispatch only, no logic    │
├──────────────────────────────────────────────┤
│  Application                                 │  BullMonitor.Application  (to be created)
│  Use cases: Commands, Queries, Handlers      │
│  Orchestrates domain + infrastructure        │
├──────────────────────────────────────────────┤
│  Domain                                      │  BullMonitor.Data.Abstractions
│  Entities, Value Objects, Domain Services    │
│  Zero dependency on infrastructure or EF    │
├──────────────────────────────────────────────┤
│  Infrastructure                              │  BullMonitor.Data.EF, Mine.*, Services.*
│  EF Core, HTTP providers, repositories      │
└──────────────────────────────────────────────┘
```

Dependencies always point **inward** — Infrastructure depends on Application/Domain, never the reverse.

---

## Rules

### Domain layer (`BullMonitor.Data.Abstractions`)
- Entities are plain C# classes; no EF attributes, no infrastructure imports.
- Business rules live here as domain services or entity methods — not in endpoints or import services.
- Interfaces for repositories and queries live here (`IEntityQuery<T>`, `IEntityRepositoryService<T>`).
- No `using Microsoft.EntityFrameworkCore` or any infrastructure namespace.

### Application layer (`BullMonitor.Application` — to create)
- One file per use case: `GetRankedStocksQuery.cs`, `SyncZacksCommand.cs`, etc.
- Handlers receive a request, call domain/infrastructure, return a response — nothing else.
- Validation lives in pipeline behaviours (`IPipelineBehavior<TRequest, TResponse>`), not in handlers.
- Handlers are the **only** place that coordinates across multiple services/repositories.
- No HTTP, no EF DbContext directly — only interfaces from the Domain layer.

### API layer (`BullMonitor.Api`)
- Endpoints dispatch to MediatR: `return await mediator.Send(new GetRankedStocksQuery(...));`
- Endpoints own: route definition, parameter binding, HTTP status code mapping.
- Endpoints do NOT own: business logic, validation logic, cross-service coordination.
- `Program.cs` contains ONLY: DI registration calls and `app.MapXxx()` invocations.

### Infrastructure layer
- EF configurations, migrations, HTTP providers, import services.
- Implements interfaces from Domain/Application; never the other way.

---

## Bounded contexts in BullMonitor

| Context | Responsibility | Projects |
|---|---|---|
| **Analysis** | Scoring, ranking, diamonds, risers | `BullMonitor.Data.Analysis`, `BullMonitor.Data.Abstractions` |
| **Mining** | External data fetching (TipRanks, Zacks, FMP, Yahoo, FRED) | `BullMonitor.Mine.*` |
| **Portfolio** | Transaction recording, position queries | Part of `BullMonitor.Api` → future `BullMonitor.Portfolio` |
| **Reference** | Stocks, Sectors, Industries, Currencies (read-only) | `BullMonitor.Data.Abstractions` entities |
| **Sync** | Orchestrated import pipelines | `BullMonitor.Services.Stock` |

---

## DDD tactical patterns — when to apply them

| Pattern | Use when | BullMonitor example |
|---|---|---|
| **Entity** | Has identity, mutable over time | `Stock`, `StockPrice`, `StockTransaction` |
| **Value Object** | Defined by its values, immutable | `ScoreResult`, `StockImportResult` |
| **Domain Service** | Logic spans multiple entities, stateless | `StockScoringEngine` (currently static → should be injectable) |
| **Repository** | Persistence abstraction for an aggregate root | `IEntityRepositoryService<T>` |
| **Factory** | Complex object construction | `ProviderResultFactory` |
| **Domain Event** | Something happened that other parts care about | `RatingImportedEvent` → triggers score invalidation |

---

## Placement rules (extended from copilot-instructions.md)

- **Queries** (read, no side-effects): `BullMonitor.Application/Queries/`
- **Commands** (write, state change): `BullMonitor.Application/Commands/`
- **Behaviours** (cross-cutting): `BullMonitor.Application/Behaviours/` — logging, validation, caching
- **Domain events + handlers**: `BullMonitor.Application/Events/`
- **Response DTOs** (what the API returns): `BullMonitor.Application/Responses/` or keep in `BullMonitor.Api/Contracts/`

---

## Anti-patterns to avoid

- ❌ Business logic in `Program.cs` or endpoint methods
- ❌ EF DbContext injected into endpoint handlers or domain services
- ❌ Static classes with business logic that cannot be injected (e.g. `StockScoringEngine` currently)
- ❌ Returning EF entities directly from API endpoints (causes lazy-loading and cycle issues)
- ❌ Cross-context direct service calls — prefer domain events or a shared query model
- ❌ Fat services doing orchestration + logic + persistence in one class

---

## References
- [Microsoft: Clean Architecture](https://learn.microsoft.com/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures#clean-architecture)
- [Microsoft: DDD-oriented microservice](https://learn.microsoft.com/dotnet/architecture/microservices/microservice-ddd-cqrs-patterns/ddd-oriented-microservice)
- [ardalis/CleanArchitecture template](https://github.com/ardalis/cleanarchitecture)

