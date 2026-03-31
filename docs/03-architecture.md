# Architecture

## Layer Model

```
┌──────────────────────────────────────────────────┐
│                  BullMonitor.Api                  │  HTTP, DI composition
├──────────────────────────────────────────────────┤
│            BullMonitor.Services.Stock             │  Import orchestration
├─────────────────────────┬────────────────────────┤
│    BullMonitor.Data.EF  │  BullMonitor.Mine.*    │  Persistence / External data
├─────────────────────────┴────────────────────────┤
│  Data.Abstractions  │  Mine.Abstractions         │  Contracts (no logic)
│  Common                                          │
└──────────────────────────────────────────────────┘
```

- Each layer depends only on abstractions from the layer below.
- `Api` is the only project that references multiple layers.
- No upward dependencies.

## DbContext — Factory Pattern

`DbContext` is never injected directly outside of `Data.EF`. All consumers receive `IFactory<BullMonitorDbContext>` and call `Create()` to get a fresh, disposable context:

```csharp
await using var db = await factory.Create(cancellationToken);
var stocks = await db.Stocks.ToListAsync(cancellationToken);
```

`IFactory<BullMonitorDbContext>` is registered as `Singleton`. The `DbContext` it creates is `Transient` (one per `Create()` call). This makes every service that holds the factory safe to register as `Singleton`, regardless of whether it is used in HTTP requests, background services, or batch operations.

`Program.cs` endpoints should prefer `IEntityQueryService<T>` and `IEntityRepositoryService<T>` over the factory directly. Direct factory usage in endpoints is acceptable only for queries that span multiple entity types or require custom EF includes.

## Repository and Query Pattern

Reads and writes are separated at the interface level:

| Interface | Purpose | Implementation |
|---|---|---|
| `IEntityQuery<T>` | Reads (Get, Single, Count) | `EntityQuery<T>` — EF Core, uses factory |
| `IEntityRepository<T>` | Writes (Insert, Update) | `EntityRepository<T>` — EF Core, uses factory |
| `IEntityQueryService<T>` | Query wrapper for consumers | `EntityQueryService<T>` or `EntityQueryCacheService<T>` |
| `IEntityRepositoryService<T>` | Repository wrapper for consumers | `EntityRepositoryService<T>` |

Application code (Services, Seeders) depends on `IEntityQueryService<T>` and `IEntityRepositoryService<T>`. The `IEntityQuery<T>` / `IEntityRepository<T>` types are internal to `Data.EF`.

## Reference Data Cache

`EntityQueryCacheService<T>` wraps `IEntityQuery<T>` and loads all entities into memory on first access. All subsequent queries are served in-process without a database round-trip.

Registered for: `Currency`, `StockMarket`, `Sector`, `Industry`, `Stock`, `RatingSource`

Not registered for: `StockPrice`, `StockRating` — time-series data, too large and too volatile for a full in-memory cache.

The cache uses a `SemaphoreSlim` double-check pattern and tolerates an empty table (returns empty list rather than caching empty, allowing seeders to populate and subsequent calls to succeed).

## HTTP Clients — Named Client Pattern

All external API providers are `Singleton`. Injecting a typed `HttpClient` into a `Singleton` causes a lifecycle conflict: the handler is never rotated, which defeats connection pool management and DNS refresh. The solution is `IHttpClientFactory` with a named client:

```csharp
// Registration: one named client per provider group (ServiceCollectionExtensions)
services.AddHttpClient("FMP", (sp, client) => { /* configure BaseAddress, Timeout, etc. */ })
        .AddPolicyHandler(...); // Polly retry

// Usage in Singleton provider (via FmpProviderBase)
protected HttpClient CreateClient() => _httpClientFactory.CreateClient("FMP");
```

A single named client is shared by all providers within the same project. Each public method creates one `HttpClient` instance for the duration of the operation:

```csharp
using var client = CreateClient();
var response = await client.GetAsync(url, cancellationToken);
```

Polly handles transient HTTP errors and `429 Too Many Requests` with exponential backoff. Providers additionally apply an in-process sliding-window rate limiter (`SemaphoreSlim` + `Queue<DateTime>`) to stay within the provider's documented request limits.

## Seeding Sequence

`DatabaseSeedHostedService` runs once at startup:

```
DatabaseSeedOptions.SeedOnStartup == true?
  └─ Wait 5s (let API and DB settle)
  └─ SeedCurrencies     → CurrencySeeder     → CurrencySeedDataFactory
  └─ SeedExchanges      → StockMarketSeeder  → StockMarketSeedDataFactory
  └─ SeedSectors        → SectorSeeder       → SectorSeedDataFactory
  └─ SeedIndustries     → IndustrySeeder     → IndustrySeedDataFactory
  └─ SeedStocks (per exchange)
        └─ StockSeeder  → IStockListProvider (FMP API)
```

Each seeder checks `Count > 0` before inserting — the entire process is idempotent and safe to run on every startup.

## Provider Base Classes

`FmpProviderBase` and `YahooFinanceProviderBase` consolidate shared infrastructure for all providers within a project:

| Member | Purpose |
|---|---|
| `Options` | Typed options (base URL, API key, rate limits) |
| `Logger` | `ILogger` passed from the derived class |
| `CreateClient()` | Returns `HttpClient` from `IHttpClientFactory` using the named client constant |
| `EnforceRateLimit()` | Sliding-window rate limiter — call before each public API operation |
| `ClientName` | `internal const` used by both the base class and `ServiceCollectionExtensions` |

Private helper methods within a provider receive `HttpClient` as a parameter rather than calling `CreateClient()` again, ensuring one client instance per public method invocation.
