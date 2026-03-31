# Functional Overview

## Purpose

BullMonitor aggregates stock market data from external financial data providers into a single persistent store, enabling downstream analysis and reporting. It is designed to support multiple simultaneous providers, deduplication, and provider-agnostic storage.

## Data Flow

```
External Providers          Application Layers              Storage
──────────────────     ────────────────────────────     ──────────────
FMP API            →
                        Mine layer (fetch + map)
Yahoo Finance      →                                →   SQL Database
                        Services.Stock (import)
                        Data.Seeding (bootstrap)    →
```

## Implemented Functionality

### Reference Data — seeded once on startup

| Entity | Source |
|---|---|
| Currencies | Static factory (USD, EUR, GBP, etc.) |
| Stock exchanges | Static factory (NASDAQ, NYSE, AEX, etc.) |
| Sectors | Static factory (GICS classification) |
| Industries | Static factory (GICS classification) |
| Stock list per exchange | FMP API via `IStockListProvider` |

### Market Data — imported on demand

| Operation | Interface | Providers |
|---|---|---|
| Historical OHLCV prices | `IPriceImportService.ImportHistoricalPrices` | FMP, Yahoo Finance |
| Latest price | `IPriceImportService.UpdateLatestPrice` | FMP, Yahoo Finance |
| Analyst upgrade/downgrade history | `IRatingImportService.ImportRatings` | FMP, Yahoo Finance |
| Analyst consensus | calculated from 6-month rating window | FMP |

### REST API — current endpoints

| Method | Path | Description |
|---|---|---|
| GET | `/api/stocks` | First 50 stocks |
| GET | `/api/stocks/{symbol}` | Stock detail |
| GET | `/api/stocks/by-sector/{sector}` | Stocks filtered by sector |

## Not Yet Implemented

- `ImportStockMetadata` — company description, market cap, country, listed date
- Scheduled background import jobs (prices and ratings on a timer)
- Multiple provider result merging strategy
- Portfolio and watchlist tracking
- Price alerts
- Frontend / dashboard
