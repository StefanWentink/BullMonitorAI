# Components

## Dependency Graph

```
BullMonitor.Api
├── BullMonitor.Services.Stock
│   ├── BullMonitor.Data.Abstractions
│   └── BullMonitor.Mine.Abstractions
├── BullMonitor.Data.EF
│   ├── BullMonitor.Data.Abstractions
│   └── BullMonitor.Common
├── BullMonitor.Data.Seeding
│   ├── BullMonitor.Data.Abstractions
│   └── BullMonitor.Mine.Abstractions   ← StockSeeder uses IStockListProvider
├── BullMonitor.Mine.FinancialModelingPrep
│   └── BullMonitor.Mine.Abstractions
├── BullMonitor.Mine.YahooFinance
│   └── BullMonitor.Mine.Abstractions
└── BullMonitor.Common
```

The `Api` project is the only project that references multiple layers directly. All other projects depend only on abstractions from the layer below them.

## Projects

### BullMonitor.Api

Composition root and HTTP host. Wires the DI container by calling `Add…` extension methods from downstream projects. Hosts all endpoints as minimal API route groups. Contains no business logic.

### BullMonitor.Common

Single cross-cutting abstraction: `IFactory<T>` for creating and disposing instances on demand. Has no application-specific dependencies.

### BullMonitor.Data.Abstractions

Domain entities and data access interfaces. Has no external dependencies — this is the innermost layer.

**Entities:** `Currency`, `StockMarket`, `Sector`, `Industry`, `Stock`, `StockPrice`, `StockRating`, `RatingSource`

**Interfaces:** `IEntityQuery<T>`, `IEntityRepository<T>`, `IEntityQueryService<T>`, `IEntityRepositoryService<T>`

### BullMonitor.Data.EF

Entity Framework Core implementation. Owns the `DbContext`, all entity configurations, migrations, and the DI registration of data access services.

**Key types:**
| Type | Role |
|---|---|
| `BullMonitorDbContext` | EF DbContext |
| `EntityQuery<T>` | `IEntityQuery<T>` implementation — reads via DbContext |
| `EntityRepository<T>` | `IEntityRepository<T>` implementation — writes via DbContext |
| `EntityQueryService<T>` | `IEntityQueryService<T>` wrapper — pass-through, non-cached |
| `EntityQueryCacheService<T>` | `IEntityQueryService<T>` wrapper — in-memory cache for reference data |
| `EntityRepositoryService<T>` | `IEntityRepositoryService<T>` wrapper |
| `BullMonitorDbContextFactory` | `IFactory<BullMonitorDbContext>` — creates transient DbContext instances |

### BullMonitor.Data.Seeding

Seeds reference data into an empty database on application startup. Runs as a `BackgroundService` (`DatabaseSeedHostedService`) controlled by `DatabaseSeedOptions` in configuration.

**Seeder types:**
| Seeder | Data source |
|---|---|
| `CurrencySeeder` | `CurrencySeedDataFactory` (static) |
| `SectorSeeder` | `SectorSeedDataFactory` (static) |
| `IndustrySeeder` | `IndustrySeedDataFactory` (static) |
| `StockMarketSeeder` | `StockMarketSeedDataFactory` (static) |
| `StockSeeder` | `IStockListProvider` (external API, FMP) |

All seeders are idempotent — they skip seeding if the table already contains rows.

### BullMonitor.Mine.Abstractions

Provider-facing interfaces and result models. Contains no implementation.

**Interfaces:** `IStockPriceProvider`, `IRatingProvider`, `IStockListProvider`

**Models:** `StockPriceData`, `StockPriceResult`, `RatingResult`, `RatingConsensus`, `RatingEvent`, `StockListInfo`

### BullMonitor.Mine.FinancialModelingPrep

FMP implementation of all three provider interfaces. Requires an API key. All implementations are `internal sealed` and registered via `ServiceCollectionExtensions.AddFinancialModelingPrepProviders(...)`.

See [configuration reference](../src/BullMonitor.Mine.FinancialModelingPrep/README.md).

### BullMonitor.Mine.YahooFinance

Yahoo Finance implementation of `IStockPriceProvider` and `IRatingProvider`. No API key required. All implementations are `internal sealed` and registered via `ServiceCollectionExtensions.AddYahooFinanceProviders(...)`.

See [configuration reference](../src/BullMonitor.Mine.YahooFinance/README.md).

### BullMonitor.Services.Stock

Orchestration layer between the Mine providers and the Data layer. Handles duplicate detection, entity mapping, and persistence.

**Services:**
| Interface | Implementation | Responsibility |
|---|---|---|
| `IStockImportService` | `StockImportService` | Facade — delegates to price and rating services |
| `IPriceImportService` | `StockPriceImportService` | Fetch prices → deduplicate → persist |
| `IRatingImportService` | `StockRatingImportService` | Fetch ratings from all providers → normalize → persist |
