# BullMonitor

Stock market data aggregation platform built on .NET 10. Fetches historical prices and analyst ratings from multiple external providers, persists them in a relational database, and exposes the data via a minimal REST API.

Licensed under the [MIT License](LICENSE). Data from external providers remains subject to their own terms.

## Documentation

| | |
|---|---|
| [Functional overview](docs/01-functional.md) | What the application does and its data flow |
| [Components](docs/02-components.md) | Projects, responsibilities, and dependency graph |
| [Architecture](docs/03-architecture.md) | Data access patterns, DI structure, key design decisions |
| [Conventions](docs/04-conventions.md) | Coding standards for human and AI developers |

## Quick Start

**Requirements:** .NET 10 SDK, SQL Server or PostgreSQL, FMP API key (free tier at [financialmodelingprep.com](https://financialmodelingprep.com/developer/docs/)).

```json
// appsettings.json
{
  "ConnectionStrings": {
    "BullMonitor": "Server=...;Database=BullMonitor;..."
  },
  "FinancialModelingPrep": {
    "ApiKey": "YOUR_KEY_HERE"
  },
  "YahooFinance": {},
  "DatabaseSeed": {
    "SeedOnStartup": true,
    "SeedExchanges": true,
    "SeedSectorsAndIndustries": true,
    "SeedStocks": true,
    "ExchangesToSeed": [ "NASDAQ", "NYSE" ]
  }
}
```

```bash
dotnet run --project src/BullMonitor.Api
```

## Solution Structure

```
src/
  BullMonitor.Api                          # Entry point, composition root
  BullMonitor.Common                       # IFactory<T> abstraction
  BullMonitor.Data.Abstractions            # Entities + data interfaces
  BullMonitor.Data.EF                      # EF Core implementation + migrations
  BullMonitor.Data.Seeding                 # Startup reference data seeding
  BullMonitor.Mine.Abstractions            # Provider interfaces + models
  BullMonitor.Mine.FinancialModelingPrep   # FMP provider implementation
  BullMonitor.Mine.YahooFinance            # Yahoo Finance provider implementation
  BullMonitor.Services.Stock               # Import orchestration services
```
