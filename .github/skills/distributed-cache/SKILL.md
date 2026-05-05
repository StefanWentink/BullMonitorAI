---
name: distributed-cache
description: >-
  IDistributedCache patterns, cache-aside, key conventions, invalidation, Redis resilience in BullMonitor
---

# Distributed Cache — BullMonitor Reference

## When to read this file
Read before any work involving:
- `IDistributedCache` usage in `StockAnalysisService`
- Adding or modifying cached query results
- Cache key design
- Redis connection resilience in Aspire

---

## Implementation stack

| Layer | Technology |
|---|---|
| Interface | `Microsoft.Extensions.Caching.Distributed.IDistributedCache` |
| Production backing | Redis (via Aspire `AddRedis`) |
| Development backing | `AddDistributedMemoryCache()` — registered in `ServiceCollectionExtensions` |

**Never inject `IMemoryCache` in services that will cache cross-request ranked results** — it is per-process only and produces split-brain between API replicas.

---

## Pattern: cache-aside

All cache reads follow the same shape:

```csharp
var cached = await Cache.GetAsync(cacheKey, cancellationToken);
if (cached is not null)
{
    var deserialized = JsonSerializer.Deserialize<T>(cached);
    if (deserialized is not null) return deserialized;
}

// compute ...

var bytes = JsonSerializer.SerializeToUtf8Bytes(result);
await Cache.SetAsync(cacheKey, bytes, new DistributedCacheEntryOptions
{
    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(Options.Value.XxxCacheDurationMinutes)
}, cancellationToken);

return result;
```

Rules:
- Always pass `cancellationToken` to `GetAsync` / `SetAsync`.
- Use `JsonSerializer.SerializeToUtf8Bytes` — avoids intermediate string allocation.
- Null-check the deserialized result — a corrupt cache entry must not crash the caller.
- Always fall through to a live compute on any deserialization failure; never re-throw.

---

## Key conventions

All cache keys in BullMonitor are `kebab-case` prefixed by domain, suffixed by the disambiguating value.

| Cache | Key pattern | TTL option |
|---|---|---|
| Ranked stocks list | `ranked-stocks:{date:yyyy-MM-dd}` | `RankedStocksCacheDurationMinutes` |
| RS ratings universe | `rs-ratings:{date:yyyy-MM-dd}` | `RsCacheDurationMinutes` |

Rules:
- Always include a date suffix when the result is date-keyed — today's cache must not bleed into tomorrow.
- Never embed user identity or request-level state in cache keys (all results are public/shared).
- New caches must add a corresponding `XxxCacheDurationMinutes` property to `StockAnalysisOptions` with a sensible default.

---

## TTL guidelines

| Data freshness | Recommended TTL |
|---|---|
| Full universe rank (static within a day) | 30–60 min |
| RS ratings (static within a day) | 60–120 min |
| Single stock detail | Do **not** cache — too many variants, too stale |
| Signal/momentum watch | 15–30 min |

**Never cache `StockDetailResult`** — it includes live velocity, sell analysis, and insider data that varies per request.

---

## Invalidation

BullMonitor uses TTL-only expiry — there is no active invalidation.

If a sync job updates provider data and you need fresh scores immediately:
1. Let the TTL expire naturally (preferred — simple and correct).
2. Or call `Cache.RemoveAsync(cacheKey, ct)` in the post-sync step of the import service (acceptable for ranked-stocks key only).

Never invalidate on every write — the sync loop processes hundreds of stocks and would thrash Redis.

---

## Redis resilience (Aspire)

When Redis is unavailable, `IDistributedCache` throws. Wrap cache reads defensively:

```csharp
try
{
    var cached = await Cache.GetAsync(cacheKey, cancellationToken);
    // ...
}
catch (Exception ex)
{
    Logger.LogWarning(ex, "Cache read failed for {Key}; falling back to live compute", cacheKey);
}
// always fall through to live compute
```

In `ServiceDefaults`, configure `AddResiliencePipeline` for Redis with a short timeout + 1 retry so transient blips do not propagate to the API layer.

---

## DI registration

```csharp
// Development / test
services.AddDistributedMemoryCache();

// Production (via Aspire ServiceDefaults)
builder.AddRedisDistributedCache("cache");
```

Register as part of `AddAnalysisServices()` extension — never in `Program.cs` directly.
