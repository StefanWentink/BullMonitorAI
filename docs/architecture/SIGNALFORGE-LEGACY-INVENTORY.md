# Signal Forge — BullMonitor legacy data inventory

**Status:** Source-code inventory updated with an authorized, aggregate-only inspection of the live local BullMonitor database on 23 December 2026. No database writes were made, and no individual portfolio records or TipRanks tables were queried. The configured credential was used locally and was not disclosed. A backup or restore was not attempted. The audit used the configured administrator login for SELECT-only queries because no separate reader principal was found; this is not least-privilege and must not become the integration design. Actual deployment history, gaps, rights and job schedules remain unverified.

## Live aggregate coverage audit, 23 December 2026

The user approved a read-only audit of the existing database. Table counts below come from SQL Server partition metadata and may be approximate while the database is active. Date ranges and distinct-stock counts are aggregate SELECTs with command timeouts and limited parallelism. No user transaction details or source payloads were exported. Distinct `StockId` values are model IDs, not proof of distinct historical securities. TipRanks was excluded as a candidate and its tables were not queried. Date extremes do not prove continuous coverage, data correctness or point-in-time availability.

| Dataset | Observed rows | Dates and breadth | Important caveat |
|---|---:|---|---|
| `StockPrices` | 7,325,489 | 6,699 stock IDs; 2018-12-20 to 2026-12-21. Only one 2018 row and three 2020 rows; substantial history starts in 2021. AAPL and META each had 1,362 rows, ending 2026-10-26. | Provider and adjustment provenance are not stored. The global latest date does not imply each ticker is current. Full nonpositive-price/volume quality query timed out; gaps and delistings remain unmeasured. |
| `EdgarFundamentals` | 4,469,453 | 4,394 stock IDs; period ends 1967-05-25 to 2034-03-05; 79 period ends were after the audit date. | Future dates require investigation, not automatic deletion. Period end is not publication; accession and amendment provenance are absent. |
| `FinraShortInterest` | 688,920 | 6,667 stock IDs; settlement dates 2017-12-29 to 2026-11-30. | Publication timestamps, completeness and source terms unverified. |
| `FinraShortVolumeDaily` | 2,483,786 | 6,679 stock IDs; trade dates 2025-04-23 to 2026-12-21. | Short-sale volume is not short interest; venue treatment and gaps need reconciliation. |
| `FinraThresholdList` | 230 | 13 stock IDs; trade dates 2016-02-02 to 2021-05-11. | The legacy FINRA provider is OTC-only, not a complete listed-security threshold source. |
| `ZacksSnapshots` | 201,669 | 7,514 stock IDs; sync dates 2026-03-30 to 2026-12-21; rank present in 132,057 rows, current-year EPS estimate in 140,038. | Snapshot history is much shorter than price history; terms and point-in-time reliability remain unverified. |
| `FinvizSnapshots` | 176,504 | 5,767 stock IDs; sync dates 2026-04-27 to 2026-12-21; forward P/E present in 95,494 rows, analyst target in 23,298. | Nulls represent unavailable fields, not negative observations; source rights and timing remain open. |
| `MacroIndicators` | 1,198 | FEDFUNDS: 32 rows, 2024-04-01 to 2026-11-01; T10Y2Y: 576 rows, 2024-04-16 to 2026-12-18; VIXCLS: 590 rows, 2024-04-16 to 2026-12-18. | Legacy observations do not retain FRED vintages. |
| `ExchangeRateHistory` | 7,080 | 1999-01-04 to 2026-12-21. | Historical provider and rate convention must be verified; the current import's date is an ingestion-day label. |
| `Stocks` | 7,906 | All 7,906 marked active; no ISIN populated. | The active flag and missing identifiers do not establish historic universe or share-class identity. |

Yearly stock-price rows / distinct stock IDs: 2021: 914,244 / 4,959; 2022: 1,268,277 / 5,143; 2023: 1,302,538 / 5,309; 2024: 1,369,744 / 5,609; 2025: 1,461,562 / 6,123; 2026 through audit: 1,009,120 / 6,661. These counts do not measure market-calendar gaps. In a selected-symbol check, no FB or SIVB rows were returned; that is not proof of full delisting coverage or absence under other identifiers.

## Storage and write boundaries

- `src/BullMonitor.AppHost/Program.cs` wires an existing `BullMonitor` connection string, Redis, the API, SyncWorker and MlWorker. The UI is routed to those existing services. SQL is not declared as a new container in that file.
- `src/BullMonitor.Data.EF/BullMonitorDbContext.cs` declares the EF sets; `src/BullMonitor.Data.EF/Configurations/` specifies table mappings and indexes. `src/BullMonitor.Data.EF/Factories/DbContextFactory.cs` configures SQL Server. These are candidate mappings, not proof of database contents.
- The API registers the database context and its portfolio endpoints insert and delete user transactions (`src/BullMonitor.Api/Endpoints/PortfolioEndpoints.cs`). Treat these as user-owned records, not expendable research fixtures. Other endpoint writes must be inventoried before migration.
- SyncWorker registers the database context and maps sync, seed, maintenance and score-history endpoints (`src/BullMonitor.SyncWorker/Program.cs`). `StartupSyncService` attempts macro and exchange-rate sync automatically after startup, and may backfill macro history. Maintenance exposes snapshot compaction; score history exposes snapshot and backfill operations. Do not start a copy against the legacy database merely to inspect it.
- MlWorker registers the same database abstraction and exposes training endpoints; its exact write surfaces and runtime configuration remain to be verified. No claim is made that these three hosts use the same physical database in every deployment.
- Aspire declares the existing connection by name. The configured local audit connection resolved to the BullMonitor database, but the login was sysadmin/db_owner/db_datawriter; no separate suitable reader principal was found. New SignalForge readers require separately provisioned read-only credentials, and new writers require an independently owned isolated store. Do not infer safety from a read-only-looking EF query alone.

## Candidate datasets and time semantics

`Unique` refers to an EF-configured unique index, not a verified index in a live database. `CreatedAt` or `SyncDate` identifies ingestion only where the entity documents that meaning; neither proves the exact public availability of previously backfilled information.

| Dataset / configured table | Key and stored date evidence | Historical-use question / risk |
|---|---|---|
| Securities: `Stocks` | `Id`; unique `(Symbol, StockMarketId)`; optional ISIN; current `IsActive` | Symbol and active status alone do not establish historical identities, delistings or historical universe membership. No dedicated time-varying symbol mapping was identified in the inspected entity. |
| Prices: `StockPrices` | Unique `(StockId, Date)`; OHLC, adjusted close, volume, `CreatedAt` | No provider field in the inspected entity; source and adjustment methodology cannot be inferred per row. Latest-date recovery cannot detect all older interior gaps. Verify history, exchange calendar, delistings and corporate actions. |
| EDGAR: `EdgarFundamentals` | Unique `(StockId, Concept, PeriodEnd, Form)`; `Date` maps to `SyncDate`; CIK, period and form | Period end is not filing/publication. No accession or filing date is present in the inspected entity; the uniqueness key does not distinguish filings/amendments with the same key. Verify what was retained and obtain a trustworthy availability source before point-in-time use. |
| FINRA short interest: `FinraShortInterest` | Unique `(StockId, Date)`; `Date` is settlement date; `SyncDate` is import date | Settlement is not public release. The entity does not identify a publication timestamp; establish it separately or conservatively classify availability as unknown. |
| FINRA short volume: `FinraShortVolumeDaily` | Unique `(StockId, Date)`; `Date` is trade date; `SyncDate` is import date | Aggregated venue-level data, not a short-interest position. Release timing and full venue coverage require verification. |
| Macro: `MacroIndicators` | Unique `(SeriesId, Date)`; `Value`, `CreatedAt` | No release or vintage fields are present in the inspected entity. Revised series can introduce look-ahead; source vintage access and stored values need examination. |
| TipRanks ratings: `TipRanksRatings` | Unique `(StockId, Date)`; snapshot fields and `CreatedAt` | Stored snapshots can be stale; permission to retain/reuse must be verified. A snapshot date alone is not a field-level provenance or availability guarantee. |
| TipRanks estimates: `TipRanksEstimateRevisions` | Unique `(StockId, FiscalYear, FiscalQuarter, SnapshotDate)`; `CreatedAt` | `SnapshotDate` is documented as usually truncated to Monday, so it can precede actual capture. Do not use the week anchor as a proven availability date. |
| TipRanks earnings: `TipRanksEarningsRecords` | Unique `(StockId, FiscalYear, FiscalQuarter)`; nullable reported date; `CreatedAt` | Actuals and estimates share a record. Reported date does not prove when each stored estimate was known. Examine write behavior and history before point-in-time use. |
| TipRanks insider events: `TipRanksInsiderTransactions` | Indexed `ExternalId` (not configured unique) and `(StockId, TransactionDate)`; `CreatedAt` | ExternalId is TipRanks-specific and nullable; transaction date is not filing/publication. No SEC accession or filing date appears in this entity. Preserve separately from any future SEC feed. |
| TipRanks analyst events: `TipRanksAnalystRatings` | Indexed `ExternalId` and `(StockId, Date)`; `CreatedAt` | Provider event date and analyst-quality fields do not by themselves establish when each field was known or whether rankings were retrospective. Verify. |
| Finviz / Zacks: `FinvizSnapshots`, `ZacksSnapshots` | Each has unique `(StockId, Date)`; snapshot data and `CreatedAt` | Daily snapshot capture differs from historical event availability; check actual age, source terms, sync and compaction effects. |
| Score outputs: `StockScoreHistory` | Unique `(StockId, SnapshotDate)`; scores, breakdowns, `CreatedAt` | Snapshot date may be a historical backfill, not the creation date. Old results are reference data, not independently verified point-in-time ground truth. |
| Personal portfolio: `StockTransactions` | `Id`; non-unique `(StockId, TransactionDate)` index; transaction quantity, price, exchange rate, notes and entry score/rank | Preserve values and history; notes and transaction information are private. Avoid exports or logs containing user data without permission. |
| Position thesis: `PositionThesisSnapshots` | `Id`; indexed stock/activity and entry date; stored entry score and JSON | Derived user-position context must be retained and reconciled; do not infer it can be regenerated exactly from a newer model. |
| Provider status: `StockProviderAvailabilities` | Unique `(StockId, ProviderName)`; `IsKnown`, last unavailable and last synced | Operational metadata, not conclusive evidence a stock is invalid. TipRanks incident may have produced false unavailable flags; review selectively. |
| Currency history: `ExchangeRateHistory` | Unique `Date`; USD/EUR values, `CreatedAt` | Confirm provider, rate observation time, historical revisions and valuation convention before reuse. |

### Additional modelled datasets and their potential contribution

These names are verified against `BullMonitorDbContext` and entity properties, not against live database contents. No claim is made that every field is populated or point-in-time safe.

| Entity | Potential contribution | Primary caveat |
|---|---|---|
| `TipRanksConsensusSnapshot` | Buy/hold/sell consensus counts, including top-analyst flag. | Snapshot and analyst selection may change retrospectively. |
| `TipRanksInsiderMonthlySummary` | Monthly buy/sell counts, amounts and informative classifications. | Provider-defined classification; month is not filing availability. |
| `TipRanksKpi` | Company-specific KPI group, metric, date and value. | Metric definition and availability vary. |
| `TipRanksBuyback` | Dated buyback values. | Determine whether value represents authorization, execution or another measure. |
| `TipRanksBloggerPost` | Blogger position, action, author performance and article link. | Author ranks and performance may be retrospective; links/rights require review. |
| `TipRanksMediaCoverage` | Counts of buy/neutral/sell media coverage. | Provider-defined classification and coverage. |
| `TipRanksQuarterlyRatio` | Profitability, cash-flow, leverage, efficiency, valuation and per-share ratios. | A period date is not a publication timestamp; methodology and revisions need validation. |
| `TipRanksHedgeFundActivity` | Holder counts and shares held and their changes. | Provider-defined aggregate; not identical to complete real-time ownership or raw 13F. |
| `TipRanksDividend` | Dividend date, payment date, amount, yield and frequency. | Confirm event semantics, historical revisions and total-return usability. |
| `TipRanksOptionsActivity` | Put/call ratio, volume and implied volatility. | Source coverage, observation time and aggregation are unknown. |
| `TipRanksDrugPipelineEntry` | Drug name, condition, stage, status and study name. | Study identity and historic availability are unverified. |
| `FinraThresholdList` | FINRA threshold-list observations. | The legacy Query API provider targets OTC securities only; absence is not evidence that an exchange-listed security is not on its exchange's list. |
| `Currency`, `StockMarket`, `Sector`, `Industry` | Reference classifications used by stocks. | Current classifications do not prove historical membership. |

BullMonitor's exchange-rate service identifies its endpoint as `open.er-api.com`; its stored rate uses the import day's UTC date and does not preserve the provider's update timestamp. FRED's configured macro import covers `T10Y2Y`, `FEDFUNDS` and `VIXCLS` without vintage fields. The [provider catalogue](SIGNALFORGE-DATA-SOURCE-CATALOG.md) includes the complete source-project inventory and candidate sources. Real coverage, rights and field-level timing remain open.

## Known point-in-time hazards

1. `StockAnalysisService.ApplyBaselineFallbackAsync` can insert earliest-known TipRanks, Zacks, price or Finviz baselines without comparing their dates to the requested reference date. A historical computation can therefore receive later data. The extent of affected results is unknown.
2. An offline synthetic scoring probe showed identical results from an old and a fresh TipRanks snapshot with identical values. This demonstrates missing freshness enforcement in that fixture, not the magnitude of real-world impact.
3. An estimate snapshot weekly anchor can precede the capture time, while EDGAR period ends and FINRA settlement/trade dates precede publication. A historical feature cannot equate these dates with public availability.
4. Stored current active status and price history do not establish an unbiased historical universe. Existing adjusted price values are not proven to use a uniform adjustment convention.

See [TipRanks incident and probe outcomes](../TipRanks-Analysis.md#offline-recovery-and-data-quality-probes) for provider-specific limitations.

## Next inventory steps — not yet executed

- Confirm actual deployment instances and schema/migration versions without recording connection strings or credentials in documentation. The local configured database was identified for the aggregate audit only.
- Repeat and deepen the audit using least-privilege credentials against an isolated restored copy: date gaps, duplicate rates, price quality, exchange coverage and representative provenance **without exporting personal records or secrets**. One live price-quality aggregate timed out; avoid invasive scans on a live instance.
- Identify all write endpoints, scheduled jobs and external processes; verify startup configuration and actual job ownership before any parallel run.
- Demonstrate a backup and isolated restore, validate row-count and user-data reconciliation without disclosing data, and document the operator and outcome. This has not been done.
- Establish read-only legacy permissions, SignalForge-owned write and migration boundaries, and source-specific retention/AI-use terms before migration or new ingestion.
