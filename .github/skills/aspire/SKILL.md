---
name: aspire
description: >-
  Aspire AppHost, ServiceDefaults, Redis, SyncWorker, migration steps
---

# .NET Aspire — BullMonitor Reference

## When to introduce Aspire

Aspire is most valuable AFTER:
1. Application layer (MediatR) separates business logic from transport
2. Sync workers are `BackgroundService`, not HTTP-triggered fire-and-forget
3. Health checks exist on all services

Aspire on a monolith = distributed complexity without distributed benefits.

---

## Target service split ✅ (implemented)

```
BullMonitor.AppHost           ← Aspire orchestrator
BullMonitor.ServiceDefaults   ← Shared OTel, health checks, resilience
BullMonitor.Api               ← Read API (portal reads + ML inference)
BullMonitor.SyncWorker        ← Sync host (data mining, import, seeding)
BullMonitor.MlWorker          ← ML host (training endpoints)
```

Resources (declared in AppHost):
- SQL Server (existing connection string)
- Redis (container, distributed cache)

Angular dev server runs via `AddNpmApp` with proxy routing:
- `/api/sync` → SyncWorker
- `/api/ml/train*` → MlWorker
- all other `/api/*` → Api

---

## AppHost structure ✅ (implemented)

```csharp
// BullMonitor.AppHost/Program.cs
var builder = DistributedApplication.CreateBuilder(args);

var sqlServer = builder.AddConnectionString("BullMonitor");
var redis     = builder.AddRedis("redis");

var api = builder.AddProject<Projects.BullMonitor_Api>("api")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints();

var syncWorker = builder.AddProject<Projects.BullMonitor_SyncWorker>("sync-worker")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints()
    .WithHttpEndpoint(port: 5001)
    .ExcludeFromManifest();

var mlWorker = builder.AddProject<Projects.BullMonitor_MlWorker>("ml-worker")
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithExternalHttpEndpoints()
    .WithHttpEndpoint(port: 5002)
    .ExcludeFromManifest();

builder.AddNpmApp("ui", "../../ui")
    .WithReference(api)
    .WithReference(syncWorker)
    .WithReference(mlWorker)
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WithExternalHttpEndpoints();

builder.Build().Run();
```

---

## ServiceDefaults project

```bash
dotnet new aspire-servicedefaults --output src\BullMonitor.ServiceDefaults
```

Reference from both `BullMonitor.Api` and `BullMonitor.SyncWorker`:
```csharp
// In each service's Program.cs
builder.AddServiceDefaults();
// ...
app.MapDefaultEndpoints();  // /health and /alive
```

Provides automatically:
- OpenTelemetry (traces, metrics, logs) → Aspire Dashboard
- `/health` and `/alive` health check endpoints
- HttpClient resilience (retry + circuit breaker)
- Service discovery

---

## Redis integration (scored results)

```csharp
// In BullMonitor.Api / BullMonitor.SyncWorker
builder.AddRedisDistributedCache("redis");

// Usage in a caching behaviour or service
public sealed class ScoredResultsCache(IDistributedCache cache)
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(8);

    public async Task<List<StockSummaryResponse>?> GetAsync(string key, CancellationToken ct)
    {
        var bytes = await cache.GetAsync(key, ct);
        return bytes is null ? null : JsonSerializer.Deserialize<List<StockSummaryResponse>>(bytes);
    }

    public async Task SetAsync(string key, List<StockSummaryResponse> value, CancellationToken ct)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        await cache.SetAsync(key, bytes, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Ttl }, ct);
    }
}
```

Cache keys:
- `ranked:page:{page}:size:{pageSize}` — ranked stock pages
- `stats:universe` — stat card data
- `risers:days:{days}:top:{topN}` — risers tab
- `diamonds` — diamond qualifier results

Invalidated by `RatingImportedEvent` (domain event via MediatR).

---

## SyncWorker service (replaces HTTP fire-and-forget)

```csharp
// BullMonitor.SyncWorker/Workers/DailySyncWorker.cs
public sealed class DailySyncWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DailySyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = TimeOnly.FromDateTime(DateTime.UtcNow);
            if (now < new TimeOnly(1, 0) || now > new TimeOnly(7, 0))
                continue; // Only sync in the 01:00–07:00 UTC window

            await RunSyncAsync(stoppingToken);
        }
    }

    private async Task RunSyncAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        logger.LogInformation("Daily sync started");
        await mediator.Send(new SyncAllCommand(), ct);
        logger.LogInformation("Daily sync completed");
    }
}
```

---

## Observability — what Aspire gives for free

Once `AddServiceDefaults()` is called in each service:

| Signal | What you see in dashboard |
|---|---|
| Traces | End-to-end request flow: HTTP → Handler → EF query → DB |
| Metrics | Request rate, error rate, DB query duration |
| Logs | Structured logs from all services in one view |
| Health | Live status of API, SyncWorker, and MlWorker |

No code changes needed beyond `AddServiceDefaults()`.

---

## Local development with Aspire

```bash
# Start all services + Aspire Dashboard
dotnet run --project src\BullMonitor.AppHost

# Dashboard available at: https://localhost:15888
# API available at: https://localhost:{assigned-port}/scalar/v1
# Angular dev server still runs separately: npm start (port 4200)
```

SQL Server and Redis are started as containers automatically.
No local SQL Server installation required.

---

## Migration steps ✅ (completed)

1. ~~`dotnet new aspire-apphost --output src\BullMonitor.AppHost`~~ ✅
2. ~~`dotnet new aspire-servicedefaults --output src\BullMonitor.ServiceDefaults`~~ ✅
3. ~~Add `ServiceDefaults` reference to `Api`, `SyncWorker`, and `MlWorker`~~ ✅
4. ~~Create `BullMonitor.SyncWorker` project — sync/import/seeding endpoints~~ ✅
5. ~~Create `BullMonitor.MlWorker` project — ML training endpoints~~ ✅
6. ~~Declare SQL Server + Redis resources in `AppHost/Program.cs`~~ ✅
7. ~~Angular UI wired via `AddNpmApp` with proxy routing~~ ✅
8. Replace in-memory `MemoryCache` for scored results with Redis `IDistributedCache` (pending)

---

## References
- [.NET Aspire overview](https://learn.microsoft.com/dotnet/aspire/get-started/aspire-overview)
- [Aspire service defaults](https://learn.microsoft.com/dotnet/aspire/fundamentals/service-defaults)
- [Aspire Redis component](https://learn.microsoft.com/dotnet/aspire/caching/stackexchange-redis-component)
- [Aspire SQL Server component](https://learn.microsoft.com/dotnet/aspire/database/sql-server-component)
- [OpenTelemetry in Aspire](https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel#opentelemetry-in-aspire)

