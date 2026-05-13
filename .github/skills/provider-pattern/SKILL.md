---
name: provider-pattern
description: >-
  IExternalDataProvider contract, ProviderResult<T>, ProviderResultFactory, RatingImportServiceBase skeleton, availability guard, error handling rules
---

# Provider Pattern — BullMonitor Reference

## When to read this file
Read before any work in:
- `BullMonitor.Mine.*` projects (new or modified providers)
- `BullMonitor.Services.Stock` (new import services or overrides)
- Any code that calls `GetSnapshot`, handles `ProviderResult`, or touches `IProviderAvailabilityService`

---

## Core contracts

### `IExternalDataProvider<T>`
```csharp
// BullMonitor.Mine.Abstractions/Interfaces/IExternalDataProvider.cs
public interface IExternalDataProvider<T> : IExternalDataProvider
{
    Task<T?> GetSnapshot(ExternalApiRequest request, CancellationToken cancellationToken);

    // Default implementation — delegates to above
    Task<T?> GetSnapshot(string symbol, CancellationToken cancellationToken)
        => GetSnapshot(ExternalApiRequest.For(symbol), cancellationToken);
}

public interface IExternalDataProvider
{
    ProviderName ProviderName { get; }
}
```

Every `Mine.*` provider implements `IExternalDataProvider<ProviderResult<TData>>`.

### `ProviderResult<TData>`
Wraps the data payload with an outcome envelope:

| Property | Meaning |
|---|---|
| `IsSuccess` | `true` when the HTTP call succeeded and data was parsed |
| `IsNotFound` | `true` for 404 / unknown symbol — not a transient failure |
| `ErrorMessage` | Human-readable error, null on success |
| `Symbol` | Ticker string, propagated for logging |
| `ProviderName` | `ProviderName` enum value |
| `Result` | Typed data payload, null when `IsSuccess` is false |

---

## Provider implementation rules

1. **Never throw from `GetSnapshot`** — wrap all exceptions and return `ProviderResultFactory.CreateFailure<T>(...)`.
2. **Non-fatal failures** (unknown symbol, 404) must set `IsNotFound = true` and return a failure result — do not rethrow or log as error.
3. Providers are **stateless** — no instance fields beyond injected options and `IHttpClientFactory`.
4. Register providers as `AddSingleton` — they hold no per-request state.
5. Respect rate limits in the provider itself (via `EnforceRateLimit`) — never in the import service.

### Minimal provider skeleton
```csharp
internal sealed class MyProvider(
    IHttpClientFactory HttpClientFactory,
    ILogger<MyProvider> Logger,
    IOptions<MyProviderOptions> Options)
    : IExternalDataProvider<ProviderResult<MyData>>
{
    public ProviderName ProviderName => ProviderName.My;

    public async Task<ProviderResult<MyData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // fetch ...
            return new ProviderResult<MyData> { IsSuccess = true, Result = data, Symbol = request.Symbol };
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "MyProvider failed for {Symbol}", request.Symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<MyData>>(
                request.Symbol, ProviderName, ex.Message);
        }
    }
}
```

---

## `ProviderResultFactory`

```csharp
// Propagate failure from another result (use in merge / relay scenarios)
ProviderResultFactory.CreateFailure<ProviderResult<MyData>>(sourceResult);

// Merge two sub-call failures into one
ProviderResultFactory.MergeFailure<ProviderResult<MyData>>(resultA, resultB);

// Create failure from raw values (use in catch blocks)
ProviderResultFactory.CreateFailure<ProviderResult<MyData>>(
    symbol, ProviderName.My, ex.Message, isNotFound: false);
```

---

## `ExternalApiRequest`

Controls which datasets the provider fetches and from what date:

```csharp
ExternalApiRequest.For(symbol)                        // simple — all defaults
ExternalApiRequest.For(symbol, since: DateOnly.MinValue) // historical full fetch
```

Providers inspect `request.Datasets` to skip tabs that are already fresh. Return `null` from `BuildRequestAsync` in the import service when no fetch is needed.

---

## `RatingImportServiceBase<TData, TEntity>` skeleton

Every import service inherits this. The base handles `SyncAll` / `SyncOne` loops, availability tracking, progress reporting, and parallelism.

### Required overrides

| Member | Purpose |
|---|---|
| `ToEntity(TData, int stockId, DateOnly date)` | Map provider DTO to EF entity |
| `BuildRequestAsync(stockId, symbol, ct)` | Return the request or `null` to skip |

### Optional overrides

| Member | Default | When to override |
|---|---|---|
| `MinFreshDate` | `MostRecentTradingDay` | Providers that sync less often (e.g. `Today.AddDays(-14)` for FINRA) |
| `GetAlreadySyncedAsync(ct)` | Bulk query via `IRatingQueryService` | When freshness is per-dataset inside `BuildRequestAsync` — return `[]` |
| `MaxDegreeOfParallelism` | `1` | Only when repository and availability service are concurrency-safe |
| `AlsoSyncOne(stock, data, ct)` | no-op | Post-insert side effects (e.g. insert prices from the same payload) |

### Minimal import service
```csharp
public sealed class MyImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<MyData>> Provider,
    IRatingQueryService<MyRating> RatingQuery,
    IEntityRepositoryService<MyRating> Repository,
    IDateTimeProvider DateTimeProvider,
    ILogger<MyImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<MyData, MyRating>(
        StockQuery, AvailabilityService, Provider, RatingQuery,
        Repository, DateTimeProvider, Logger, SyncProgress)
{
    protected override async Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken ct)
    {
        if (await IsFresh(stockId, ct)) return null;
        return ExternalApiRequest.For(symbol);
    }

    protected override MyRating? ToEntity(MyData data, int stockId, DateOnly date) =>
        data.Snapshot is null ? null : new MyRating { StockId = stockId, Date = date, /* ... */ };
}
```

---

## Availability guard

`IProviderAvailabilityService` tracks which stocks are available / unavailable per provider.

- If a stock returns `IsNotFound = true`, it is marked **unavailable** — future `SyncAll` runs skip it.
- The base class handles this automatically. Do not duplicate the check in `ToEntity`.
- Call `AvailabilityService.MarkAvailable` / `MarkUnavailable` only in explicit edge-cases outside the base loop.

---

## Known provider quirks

| Provider | Key constraint |
|---|---|
| **TipRanks** | Cookie-based auth; `FetchPayloadModels(tabName)` can fetch any tab without code changes |
| **FMP free tier** | 100 requests/day — use only for non-bulk supplemental data (not bulk price sync) |
| **Zacks** | No official API — scraping; rate limit via `EnforceRateLimit` with a 1-2 s delay |
| **Yahoo** | Deprecated in scoring; still used for price history gap-fill |
| **FINRA** | Bi-weekly publication schedule; override `MinFreshDate` to `Today.AddDays(-14)` |
| **EDGAR** | CIK lookup required first; incremental insert only — never delete historical rows |

---

## Import services and the read/write boundary

Import services live in `Services.Stock` and depend on mining providers. Because the API host does not register providers, **import service interfaces must not expose read methods**.

- Read methods (e.g. `GetRegimeAsync`, `GetLatestAsync`) belong on `I…QueryService` in `Data.Abstractions`.
- Import services that need read logic (e.g. existence checks before insert) inject the `I…QueryService` — never duplicate the query with raw `IEntityQuery<T>`.
- See `query-architecture/SKILL.md` § "Read/Write separation across hosts" for the full pattern.
