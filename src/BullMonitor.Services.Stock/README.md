# BullMonitor.Services.Stock

Orchestration layer between the Mine providers and the Data layer. Handles duplicate detection, entity mapping, and persistence.

See [Components](../../docs/02-components.md) for context within the full solution.

## Registration

```csharp
builder.Services.AddStockServices();
```

## Interfaces

| Interface | Description |
|---|---|
| `IStockImportService` | Facade — delegates to price and rating services |
| `IPriceImportService` | Fetch prices from provider, deduplicate, persist |
| `IRatingImportService` | Fetch ratings from all registered providers, normalize, persist |

## Not Yet Implemented

- `ImportStockMetadata` — company description, market cap, country, listed date
