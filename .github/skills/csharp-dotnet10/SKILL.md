---
name: csharp-dotnet10
description: >-
  C# 14 / .NET 10 idioms, naming conventions, complexity limits, forbidden patterns
---

# C# 14 / .NET 10 — BullMonitor Coding Standards

## Language features in use

### Primary constructors (mandatory for services)
```csharp
// ✅ All services, providers, handlers use primary constructors
public sealed class StockAnalysisService(
    IStockAnalysisQuery query,
    IOptionsSnapshot<StockAnalysisOptions> options,
    ILogger<StockAnalysisService> logger) : IStockAnalysisService
{
    // Primary constructor parameters are PascalCase — they are implicitly fields
    public async Task<...> GetRankedStocks(...) =>
        await query.GetRankedStocks(options.Value, ...);
}

// ❌ Never use field-per-property pattern in services
private readonly IStockAnalysisQuery _query;
public StockAnalysisService(IStockAnalysisQuery query) { _query = query; }
```

### Parameter naming
- **Primary constructor parameters**: `PascalCase` (C# 14 convention — they are captured fields)
- **Regular method parameters**: `camelCase`
- **Local variables**: `camelCase`

### Records for DTOs and Value Objects
```csharp
// Immutable response / value object
public sealed record StockSummaryResponse(
    int StockId,
    string Symbol,
    string Name,
    decimal? CurrentPrice,
    StockScores Scores);

// Mutable data class (use when EF or serialization requires it)
public sealed class StockAnalysisOptions { ... }
```

### Collection expressions
```csharp
// ✅ C# 12+ collection expressions
ScoreDimension[] leaves = [leaf1, leaf2, leaf3];
List<string> empty = [];
return [.. items.Where(condition)];   // spread operator for materialising

// ❌ Avoid
var leaves = new ScoreDimension[] { leaf1, leaf2, leaf3 };
```

### Pattern matching over null checks
```csharp
// ✅
if (stock is not null) { ... }
if (data.LatestTipRanks is TipRanksRating tr) { ... }
var score = value switch { > 80 => "Strong Buy", > 60 => "Buy", _ => "Hold" };

// ❌
if (stock != null) { ... }
if (data.LatestTipRanks != null) { var tr = data.LatestTipRanks; ... }
```

### DateOnly / TimeOnly
```csharp
// ✅ Always for date-only concepts
DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
DateOnly target = today.AddDays(-7);

// ❌ Never DateTime for a date-only concept
DateTime today = DateTime.UtcNow.Date;
```

### Async / CancellationToken
```csharp
// ✅ Every async method propagates CancellationToken
public async Task<List<T>> GetAll(CancellationToken cancellationToken)
    => await query.Get(null, cancellationToken);

// ✅ WaitAsync for attaching a token to an already-running Task
await existingTask.WaitAsync(cancellationToken);

// ❌ Never fire-and-forget from a service method
_ = Task.Run(() => importService.SyncAll(...));  // use Aspire worker or IHostedService
```

### Expression-bodied members
```csharp
// ✅ Single-expression methods and properties
public string Symbol => _stock.Symbol;
public async Task<int> Count(CancellationToken ct) => await query.Count(null, ct);

// Use block body when there is conditional logic or multiple statements
```

### Null-coalescing and null-conditional
```csharp
// ✅
var name = stock?.Name ?? symbol;
var score = dimensions.FirstOrDefault(d => d.Name == "Momentum")?.Score;

// ✅ Throw helpers
ArgumentNullException.ThrowIfNull(stockId);
ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
```

---

## .NET 10 specific

### Lock type (C# 13+)
```csharp
// ✅ Use System.Threading.Lock (not object) for lock statements
private readonly Lock _lock = new();
lock (_lock) { ... }

// ❌ Old pattern
private readonly object _lock = new();
```

### IHostedService / BackgroundService for workers
```csharp
// Sync workers belong here, NOT triggered from HTTP endpoints
public sealed class SyncWorkerService(IServiceScopeFactory scopeFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            using var scope = scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IZacksSnapshotImportService>();
            await svc.SyncAll(stoppingToken);
        }
    }
}
```

---

## Code complexity guidelines

### File / class size limits
| Artefact | Soft limit | Hard limit |
|---|---|---|
| Service class | 150 lines | 250 lines |
| Static utility/engine class | 200 lines | 400 lines |
| Endpoint class (all handlers) | 100 lines | 200 lines |
| Method body | 20 lines | 40 lines |

When a class exceeds the soft limit, look for an extraction opportunity before adding more code.

### Cyclomatic complexity
- Max 10 per method. Decompose with private helpers.
- `StockScoringEngine` dimension computers are currently at the boundary — each should become its own class.

### Static classes
- ✅ Acceptable for: pure utility functions (`TickerSymbolUtilities`), extension methods, factory helpers.
- ❌ Not acceptable for: classes with injectable dependencies, classes containing business rules that need isolated testing, classes that will grow.
- `StockScoringEngine` must become an injectable class to support ML signal injection later.

---

## Naming conventions

| Concept | Convention | Example |
|---|---|---|
| Interfaces | `I` prefix | `IStockAnalysisService` |
| Abstract base | `Base` suffix | `RatingImportServiceBase<T,E>` |
| Generic type params | Single capital, or descriptive | `T`, `TEntity`, `TData` |
| Async methods | `Async` suffix | `SyncTodayAsync` |
| Constants | `PascalCase` | `const string SectionName = "StockAnalysis"` |
| Private fields (if any) | `_camelCase` | `_cacheTask` |
| Primary ctor params | `PascalCase` | `IStockAnalysisService Analysis` |

---

## Forbidden patterns

- ❌ `Thread.Sleep` — use `await Task.Delay`
- ❌ `Task.Run` from service methods — use `BackgroundService`
- ❌ `.Result` or `.Wait()` on Tasks — use `await`
- ❌ `DateTime.Now` — use `DateTime.UtcNow` or `DateOnly.FromDateTime(DateTime.UtcNow)`
- ❌ Catching `Exception` without re-throwing or structured logging
- ❌ `public` visibility for implementation classes in infrastructure projects (use `internal`)
- ❌ Mutable static state (no static fields that change at runtime)

