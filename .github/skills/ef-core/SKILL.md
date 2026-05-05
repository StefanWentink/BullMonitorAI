---
name: ef-core
description: >-
  EF Core query patterns, caching, migrations, index strategy
---

# EF Core — BullMonitor Reference

## Configuration pattern
All EF configuration lives in `BullMonitor.Data.EF/Configurations/` as `IEntityTypeConfiguration<T>`.
Entities live in `BullMonitor.Data.Abstractions/Entities/`. Entities never reference EF namespaces.

```csharp
// ✅ Fluent configuration — no data annotations on entities
internal sealed class StockConfiguration : IEntityTypeConfiguration<Stock>
{
    public void Configure(EntityTypeBuilder<Stock> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Symbol).HasMaxLength(16).IsRequired();
        builder.HasIndex(s => s.Symbol).IsUnique();
        // Always index columns used in WHERE / JOIN / ORDER BY
    }
}
```

---

## Query patterns

### AsNoTracking for read-only queries
```csharp
// ✅ All IEntityQuery<T> reads use AsNoTracking
public async Task<List<T>> Get(Expression<Func<T, bool>>? condition, CancellationToken ct)
    => await _context.Set<T>()
        .AsNoTracking()
        .Where(condition ?? (_ => true))
        .ToListAsync(ct);

// ❌ Tracking queries for data that is never modified in the same scope
```

### Avoid N+1 — use Include or projection
```csharp
// ✅ Eager load related data in one query
var stock = await _context.Stocks
    .AsNoTracking()
    .Include(s => s.LatestPrice)
    .FirstOrDefaultAsync(s => s.Id == stockId, ct);

// ✅ Projection — only fetch what you need
var results = await _context.Stocks
    .AsNoTracking()
    .Select(s => new StockSummaryResponse(s.Id, s.Symbol, s.Name, s.LatestPrice!.Close))
    .ToListAsync(ct);

// ❌ Lazy loading — disabled in this project (causes silent N+1)
```

### Filter on the database, not in memory
```csharp
// ✅ Database-side filter
var recent = await _context.StockPrices
    .Where(p => p.StockId == stockId && p.Date >= cutoff)
    .AsNoTracking()
    .ToListAsync(ct);

// ❌ Load all then filter — avoid for large tables
var all = await _context.StockPrices.ToListAsync(ct);
var recent = all.Where(p => p.StockId == stockId).ToList();
```

### DateOnly in queries
```csharp
// ✅ EF Core 6+ natively supports DateOnly
.Where(r => r.Date == DateOnly.FromDateTime(DateTime.UtcNow))

// For SQL Server, DateOnly maps to DATE column — use HasColumnType("date") in Fluent API
builder.Property(r => r.Date).HasColumnType("date");
```

---

## EntityQueryCacheService — when to use

The `EntityQueryCacheService<T>` wraps `IEntityQuery<T>` with in-memory caching.

| ✅ Register with cache | ❌ Never use cache |
|---|---|
| `Stock` (reference, ~500 rows) | `StockPrice` (grows daily) |
| `Sector`, `Industry`, `Currency` | `StockRating` (updates daily) |
| `ExchangeRateHistory` (< 1000 rows) | `StockTransaction` (user-mutated) |

Registration pattern:
```csharp
services.AddScoped<IEntityQuery<Stock>, StockQuery>();
services.AddScoped<IEntityQueryService<Stock>>(sp =>
    new EntityQueryCacheService<Stock>(sp.GetRequiredService<IEntityQuery<Stock>>()));
```

---

## Migrations

Always generated via `dotnet ef`, never manually written.

```bash
dotnet ef migrations add <Name> \
  --project src\BullMonitor.Data.EF \
  --startup-project src\BullMonitor.Api

dotnet ef database update \
  --project src\BullMonitor.Data.EF \
  --startup-project src\BullMonitor.Api
```

Migration naming: `PascalCase`, descriptive, no date prefix.
`AddStockTransactionTable`, `AddTipRanksShortInterest`, `AddMacroHistoryIndex`

---

## DbContext pooling (for Aspire/high-load)

```csharp
// In Program.cs / ServiceCollectionExtensions
builder.Services.AddDbContextPool<BullMonitorDbContext>(options =>
    options.UseSqlServer(connectionString));
```

Use when request throughput matters. Avoid when DbContext holds long-lived state.

---

## Common pitfalls

### Inline constants in LINQ → query plan cache pollution
```csharp
// ❌ Each different stockId produces a separate query plan
.Where(p => p.StockId == 42)

// ✅ Use a captured variable — EF parameterises it
.Where(p => p.StockId == stockId)
```

### Returning EF entities from API responses
```csharp
// ❌ Causes lazy-loading triggers and JSON cycle issues
return Results.Ok(stock);   // where stock is an EF entity

// ✅ Map to response DTO before returning
return Results.Ok(new StockDetailResponse(stock.Id, stock.Symbol, ...));
```

### Transactions
```csharp
// Use explicit transactions only for multi-step writes
await using var transaction = await _context.Database.BeginTransactionAsync(ct);
try {
    await _context.SaveChangesAsync(ct);
    await transaction.CommitAsync(ct);
} catch {
    await transaction.RollbackAsync(ct);
    throw;
}
```

---

## Index strategy for BullMonitor

| Table | Recommended indexes |
|---|---|
| `StockPrices` | `(StockId, Date)` composite — primary query pattern |
| `TipRanksRatings` | `(StockId, CreatedAt DESC)` — latest-per-stock |
| `ZacksRatings` | `(StockId, CreatedAt DESC)` |
| `MacroHistory` | `(Series, Date DESC)` |
| `ExchangeRateHistory` | `(Date DESC)` |

---

## References
- [EF Core performance](https://learn.microsoft.com/ef/core/performance/)
- [EF Core efficient querying](https://learn.microsoft.com/ef/core/performance/efficient-querying)
- [ASP.NET Core best practices — data access](https://learn.microsoft.com/aspnet/core/fundamentals/best-practices#optimize-data-access-and-io)

