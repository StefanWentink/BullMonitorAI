---
name: query-architecture
description: Data access pattern — QueryCommand / EntityQuery / QueryService / Repository responsibilities
version: 1.0.0
---

# Query Architecture

## Overview

BullMonitor separates **reads** and **mutations** into distinct abstractions:

| Concern | Abstraction | Implementation | Responsibility |
|---|---|---|---|
| **Reads** | `IEntityQuery<T>` | `EntityQuery<T>` (EF Core) | Execute `QueryCommand` / `GroupedQueryCommand` against the database |
| **Reads (cached)** | `IEntityQueryCacheService<T>` | `EntityQueryCacheService<T>` | Cache-aside wrapper over `IEntityQuery<T>` |
| **Reads (domain)** | `I…QueryService` | `…QueryService` | Domain-specific read methods that build `QueryCommand`s internally |
| **Mutations** | `I…Repository` | `…Repository` | Insert / Upsert / Delete — no query logic |

### Key rule

> **Repositories do NOT have query methods.** All reads go through QueryServices → EntityQuery.

---

## Type Hierarchy

### Interfaces (`BullMonitor.Data.Abstractions/Interfaces/IQueryCommand.cs`)

```
IQueryCommandBase<T>                    ← Conditions, Skip, Take
├── IQueryCommand<T, TProjection>       ← + Projection(T→TProjection), Orders(T), Includes
│   └── IQueryCommand<T>               ← shorthand where TProjection = T
└── IGroupedQueryCommand<T,TKey,TProj>  ← + GroupBy(T→TKey), Projection(IGrouping→TProjection), Orders(TProjection)
```

### Records (`BullMonitor.Data.Abstractions/Commands/QueryCommand.cs`)

```
QueryCommandBase<T>  (abstract record)   ← Conditions[], Skip, Take
├── QueryCommand<T, TProjection>          ← + Projection, Orders, Includes, AddCondition, AddOrder, AddIncludes
│   └── QueryCommand<T>                  ← identity projection shorthand
└── GroupedQueryCommand<T, TKey, TProj>   ← + GroupBy, Projection, Orders, AddCondition, AddOrder
```

`QueryCommandBase<T>` holds the shared WHERE conditions, paging, and `AddCondition` (void). Both row-query and grouped-query records inherit it so there is zero duplication. `AddOrder` and `AddIncludes` remain on the derived types (different signatures) and also return void.

---

## EntityQuery (`BullMonitor.Data.EF/Queries/EntityQuery.cs`)

Internal EF Core implementation. Three key private methods:

| Method | Scope | What it does |
|---|---|---|
| `ApplyConditions` | Shared | `db.Set<T>().AsNoTracking()` + applies all `Conditions` as `.Where()` |
| `BuildQuery` | Row queries only | Calls `ApplyConditions`, then adds Includes, SplitQuery, Orders, Skip, Take |
| (inline in `GetGrouped`) | Grouped queries | Calls `ApplyConditions`, then `.GroupBy().Select()`, materializes, then in-memory ordering/paging |

### Why grouped ordering is in-memory

EF Core cannot translate `OrderBy` after `GroupBy().Select()` when the order expression boxes to `object`. Since GROUP BY dramatically reduces row count, in-memory ordering is negligible and reliable.

---

## How to add a new query

### Simple row query (in a QueryService)

```csharp
public async Task<List<MyEntity>> GetActiveAsync(CancellationToken cancellationToken)
{
    var command = new QueryCommand<MyEntity>();
    command.AddCondition(e => e.IsActive);
    command.AddOrder(descending: true, e => (object)e.CreatedDate);

    return await EntityQuery.Get(command, cancellationToken);
}
```

### Grouped query (e.g. MAX date per stock)

```csharp
public async Task<List<StockDateResult>> GetLatestDatesAsync(CancellationToken cancellationToken)
{
    var command = new GroupedQueryCommand<MyEntity, int, StockDateResult>
    {
        GroupBy = e => e.StockId,
        Projection = g => new StockDateResult(g.Key, g.Max(e => e.ScoredDate)),
    };
    command.AddCondition(e => e.ScoredDate >= cutoff);

    return await EntityQuery.GetGrouped(command, cancellationToken);
}
```

### Adding a mutation (in a Repository)

Repositories only have Insert/Upsert/Delete. They inject `IFactory<BullMonitorDbContext>` and create/dispose per operation.

---

## QueryService vs Repository — decision table

| Need | Use |
|---|---|
| Read rows with filtering/projection/paging | `QueryService` → `IEntityQuery.Get` |
| Read with GROUP BY aggregation | `QueryService` → `IEntityQuery.GetGrouped` |
| Count rows | `QueryService` → `IEntityQuery.Count` |
| Insert / Upsert / Delete | `Repository` |
| Cached reads | `IEntityQueryCacheService<T>` (wraps `IEntityQuery`) |

---

## Anti-patterns

1. **Never put query methods on a Repository** — that's the QueryService's job.
2. **Never duplicate Conditions/Skip/Take** across command types — use `QueryCommandBase<T>`.
3. **Never manually apply `.Where()` loops in EntityQuery** — call `ApplyConditions`.
4. **Never use `AddScoped`** — all services are singletons; DbContext is created per-operation via `IFactory<T>`.
5. **Never pass hardcoded 0 for "no data"** in scoring — return `null` instead.

---

## Read/Write separation across hosts

When the system is split into multiple hosts (API, SyncWorker, MlWorker), **read concerns must be separated from write/import concerns** at the interface level.

### Why

Import services (e.g. `IMacroImportService`, `IExchangeRateImportService`) typically mix reads and writes on one interface. Their constructors depend on mining providers (`IMacroDataProvider`, `IHttpClientFactory` for external APIs). If the read API registers these services, it must also register all their provider dependencies — defeating the purpose of the split.

### Rule

> **Import service interfaces contain only write methods** (`SyncAsync`, `SyncHistoryAsync`, `SyncTodayAsync`).
> **All read methods go on a QueryService** (`I…QueryService` in `Data.Abstractions`).
> **Import services that need read logic** (e.g. existence checks before insert) **inject the QueryService** — never duplicate the query.

### Pattern

```
┌──────────────────────────┐     ┌──────────────────────────────┐
│  IMacroRegimeQueryService│     │  IMacroImportService         │
│  (Data.Abstractions)     │     │  (Services.Stock)            │
│                          │     │                              │
│  GetRegimeAsync()        │◄────│  SyncAsync()                 │
│                          │     │  SyncHistoryAsync()           │
└──────────────────────────┘     └──────────────────────────────┘
         ▲                                    │
         │                                    │ injects for
    API reads                            existence checks
```

### Concrete examples

| Old (mixed) | New (separated) |
|---|---|
| `IMacroImportService.GetRegimeAsync()` | `IMacroRegimeQueryService.GetRegimeAsync()` |
| `IExchangeRateImportService.GetLatestAsync()` | `IExchangeRateQueryService.GetLatestAsync()` |
| `IExchangeRateImportService.GetHistoricalAnchorsAsync()` | `IExchangeRateQueryService.GetHistoricalAnchorsAsync()` |
| `ExchangeRateImportService` injecting `IEntityQuery<T>` for existence check | `ExchangeRateImportService` injecting `IExchangeRateQueryService.GetTodayAsync()` |

### Result

- **API** registers only QueryServices (from `Data.Abstractions`) — zero provider dependencies.
- **SyncWorker** registers both QueryServices and ImportServices + providers.
- **API works standalone** — SyncWorker doesn't need to be running for reads.
- **No duplicated query logic** — import services delegate to QueryServices.
