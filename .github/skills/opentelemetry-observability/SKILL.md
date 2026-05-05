---
name: opentelemetry-observability
description: >-
  OpenTelemetry tracing, structured logging, metrics, and health checks for BullMonitor (.NET 10 / Aspire ServiceDefaults)
---

# OpenTelemetry & Observability — BullMonitor Reference

## When to read this file
Read before any work involving:
- Adding or modifying structured logging in services or providers
- Setting up tracing for new HTTP providers or import services
- Configuring `ServiceDefaults` in Aspire
- Adding health checks to the API or SyncWorker
- Debugging performance issues across service boundaries

---

## Observability pillars in BullMonitor

| Pillar | Technology | Registration |
|---|---|---|
| **Structured logging** | `Microsoft.Extensions.Logging` + Serilog (or OTLP exporter) | `ServiceDefaults.AddLogging()` |
| **Distributed tracing** | `System.Diagnostics.ActivitySource` + OTLP exporter | `ServiceDefaults.AddOpenTelemetry()` |
| **Metrics** | `System.Diagnostics.Metrics` + OTLP exporter | `ServiceDefaults.AddOpenTelemetry()` |
| **Health checks** | `Microsoft.Extensions.Diagnostics.HealthChecks` | `ServiceDefaults.AddHealthChecks()` |

---

## ServiceDefaults pattern (Aspire)

All services reference `BullMonitor.ServiceDefaults`. Do not configure OTel directly in `Program.cs`.

```csharp
// BullMonitor.ServiceDefaults/Extensions.cs
public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
{
    builder.ConfigureOpenTelemetry();
    builder.AddDefaultHealthChecks();
    builder.Services.AddServiceDiscovery();
    builder.Services.ConfigureHttpClientDefaults(http =>
    {
        http.AddStandardResilienceHandler();
        http.AddServiceDiscovery();
    });
    return builder;
}

public static IHostApplicationBuilder ConfigureOpenTelemetry(this IHostApplicationBuilder builder)
{
    builder.Logging.AddOpenTelemetry(logging =>
    {
        logging.IncludeFormattedMessage = true;
        logging.IncludeScopes = true;
    });

    builder.Services.AddOpenTelemetry()
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation())
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddEntityFrameworkCoreInstrumentation());

    builder.AddOpenTelemetryExporters();
    return builder;
}
```

---

## Structured logging conventions

### Log levels
| Level | When to use |
|---|---|
| `LogTrace` | Per-field scoring internals — only in local debug builds |
| `LogDebug` | Per-stock processing within a sync loop |
| `LogInformation` | Start/end of a sync run, cache hits/misses, import counts |
| `LogWarning` | Recoverable failures: provider 404, cache read error, stale data |
| `LogError` | Unrecoverable failures that affect a whole sync run or endpoint |
| `LogCritical` | Application start failure or data corruption |

### Message template rules
Always use **structured message templates** — never string interpolation:

```csharp
// ✅ Correct — structured, queryable in Seq/Grafana
Logger.LogInformation("Syncing {Provider} for {Count} stocks", provider, stocks.Count);
Logger.LogWarning("Provider {Provider} returned not-found for {Symbol}", provider, symbol);

// ❌ Wrong — loses structure
Logger.LogInformation($"Syncing {provider} for {stocks.Count} stocks");
```

### Standard properties to include

| Property | Source | Example value |
|---|---|---|
| `Provider` | `ProviderName` enum | `"TipRanks"` |
| `Symbol` | `request.Symbol` | `"AAPL"` |
| `StockId` | `stock.Id` | `42` |
| `Count` | collection size | `523` |
| `Duration` | `Stopwatch.ElapsedMilliseconds` | `1840` |

---

## Tracing custom activities

For long-running service operations, create a named `ActivitySource`:

```csharp
private static readonly ActivitySource _activitySource =
    new("BullMonitor.Data.Analysis");

public async Task<List<StockSummaryResult>> GetRankedStocks(...)
{
    using var activity = _activitySource.StartActivity("GetRankedStocks");
    activity?.SetTag("referenceDate", date.ToString("yyyy-MM-dd"));
    activity?.SetTag("stockCount", rawData.Count);
    // ...
}
```

Register the source in `ServiceDefaults`:
```csharp
.WithTracing(tracing => tracing
    .AddSource("BullMonitor.Data.Analysis")
    .AddSource("BullMonitor.Services.Stock"))
```

---

## Metrics

Use `System.Diagnostics.Metrics` — never third-party counters:

```csharp
private static readonly Meter _meter = new("BullMonitor.Services.Stock");
private static readonly Counter<int> _importedCounter =
    _meter.CreateCounter<int>("stocks_imported_total", description: "Stocks successfully imported per provider");
private static readonly Histogram<double> _syncDuration =
    _meter.CreateHistogram<double>("sync_duration_ms", unit: "ms");

// Usage in SyncAll:
_importedCounter.Add(imported, new TagList { { "provider", provider.ToString() } });
_syncDuration.Record(stopwatch.ElapsedMilliseconds, new TagList { { "provider", provider.ToString() } });
```

Register the meter in `ServiceDefaults`:
```csharp
.WithMetrics(metrics => metrics
    .AddMeter("BullMonitor.Services.Stock")
    .AddMeter("BullMonitor.Data.Analysis"))
```

---

## Health checks

### Registration
```csharp
// In ServiceDefaults
public static IHostApplicationBuilder AddDefaultHealthChecks(this IHostApplicationBuilder builder)
{
    builder.Services.AddHealthChecks()
        .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"])
        .AddSqlServer(connectionString, tags: ["ready"])
        .AddRedis(redisConnectionString, tags: ["ready"]);
    return builder;
}
```

### Endpoints (in `Program.cs`)
```csharp
app.MapHealthChecks("/health/live",  new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") });
```

- `/health/live` → Kubernetes liveness probe (process alive)
- `/health/ready` → Kubernetes readiness probe (DB + Redis reachable)

---

## Import service observability pattern

Every `RatingImportServiceBase` subclass should follow this pattern:

```csharp
public override async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
{
    var sw = Stopwatch.StartNew();
    Logger.LogInformation("Starting {Provider} sync for {Count} stocks", ProviderName, stocks.Count);

    var result = await base.SyncAll(cancellationToken);

    Logger.LogInformation(
        "{Provider} sync completed in {Duration}ms — imported {Imported}, skipped {Skipped}, failed {Failed}",
        ProviderName, sw.ElapsedMilliseconds, result.Imported, result.Skipped, result.Failed);

    return result;
}
```

---

## Redis cache observability

When a cache read fails, log at `Warning` and fall through — never suppress silently:

```csharp
try
{
    var cached = await Cache.GetAsync(cacheKey, cancellationToken);
    if (cached is not null) { /* ... */ }
}
catch (Exception ex)
{
    Logger.LogWarning(ex, "Cache read failed for key {Key}; falling back to live compute", cacheKey);
    // fall through — live compute proceeds normally
}
```
