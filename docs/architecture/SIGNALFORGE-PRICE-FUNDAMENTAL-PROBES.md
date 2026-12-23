# Signal Forge — prices and fundamentals: initial discovery

**Status:** SF-01 in progress, 22 December 2026. Both historical prices and company fundamentals are selected for investigation. These are source-discovery observations, not SignalForge ingestion, validated historical coverage or investment results. No credentials or personal data were used; this investigation did not change a database or project. For broader and more recent research see the [source catalogue](SIGNALFORGE-DATA-SOURCE-CATALOG.md).

## Historical prices

### Massive / Polygon

The official [custom bars](https://massive.com/docs/rest/stocks/aggregates/custom-bars.md) and [daily market summary](https://massive.com/docs/rest/stocks/aggregates/daily-market-summary.md) documentation lists both endpoints as included on Stocks Basic, end-of-day, with two years of history. Custom bars fetch a date range per ticker; the market summary fetches a date across US stocks. They are complementary depending on whether the job is ticker- or date-oriented. Documentation is not verification of the account's entitlements, rate limits, exact coverage, retention, redistribution or AI rights.

The documentation states `adjusted` controls **split** adjustment; do not assume it also adjusts cash dividends. Custom bars use inclusive date bounds, may paginate via `next_url`, and omit intervals without qualifying trades. From 7 December 2026, the documented daily custom-bar timestamp is the preceding evening at 9 PM Eastern; do not derive the trade date by blindly taking its UTC or local calendar date. The daily market summary documents its timestamp differently; validate each endpoint's actual behavior, calendar and timezone independently. A missing bar for one security is not proof of a market holiday.

**Prior test:** synthetic BullMonitor provider/import tests only. No live Massive request with the user's account has been made in this investigation. Existing `StockPrices` does not identify provider or adjustment provenance per row; do not assume all old bars match a new feed.

### Alpha Vantage comparison

Official [documentation](https://www.alphavantage.co/documentation/) says `TIME_SERIES_DAILY` returns raw daily OHLCV; `compact` returns the latest 100 points and is available for free and premium keys, while `full` requires a premium key. Their [support page](https://www.alphavantage.co/support/) advertises 25 free calls/day and unlimited requests for verified open-source/educational projects; verification does not itself establish full-history entitlement or rights for particular endpoints.

**Public demo probe:** the documented IBM `TIME_SERIES_DAILY` demo returned a JSON object with metadata and daily OHLCV on 22 December 2026. The returned metadata identified a compact output and an Eastern timezone. This is a sample response, not a test of a personal key, historical depth, plan, large-scale coverage or permission to retain data.

## Company fundamentals

### SEC EDGAR

The official [EDGAR API description](https://www.sec.gov/search-filings/edgar-application-programming-interfaces) describes company submissions and XBRL company facts, with entity identifiers and financial facts. EDGAR is a strong candidate for source filings; it is not analyst expectations. The SEC also describes frames that select the last-filed fact fitting a period, which is not automatically suitable for a point-in-time backtest.

**Access result:** fetching the SEC company-facts endpoint for Apple (`CIK0000320193`) from the investigation's web environment returned HTTP 403. The SEC documentation page also returned 403 from that fetch environment, though its official indexed description was available. This is not evidence that the endpoint is generally inaccessible. Use an honest identifying User-Agent, obey [SEC fair-access requirements](https://www.sec.gov/search-filings/edgar-search-assistance/accessing-edgar-data), and do not bypass the block.

A period end is not a filing/publication time. The existing BullMonitor `EdgarFundamental` entity stores period end and sync date but not filing/accession provenance; its configured uniqueness can conflate distinct filings or amendments. New research must retain filing identity, publication/availability evidence, revisions, units, context and issuer mapping; if a date cannot be established, classify it as unknown rather than assume it. Compare same-period/amended facts and avoid future restatements in historical runs.

### Alpha Vantage comparison

**Public demo probe:** the documented IBM `INCOME_STATEMENT` demo returned annual financial report objects with fiscal period end, currency and metrics on 22 December 2026. This shows a response shape only. The truncated sample does not establish historical publication/filing timestamps, amendment handling, coverage, free-account entitlement or redistribution/AI-use rights. In particular, do not treat `fiscalDateEnding` as public availability.

## Proposed SignalForge proof-of-concept acceptance criteria

The historical-price and fundamentals probes are parallel discovery tracks, not a commitment to use either vendor in the engine. First complete project/test wiring and data-safety gates; do not write to the legacy database.

- **Price probe:** use an explicitly authorized test account and selected symbols/date intervals; check status and error bodies, returned date bounds, price/volume validity, pagination, missing sessions, split adjustment, and timestamp-to-trading-date mapping including the December 2026 boundary. Record coverage and plan, not secrets or raw payloads prohibited by terms.
- **Fundamentals probe:** obtain permitted SEC access with an honest identifying User-Agent; inspect a small set of issuer facts, record CIK, accession, form, period, unit and demonstrable publication/availability timestamp where present; compare an amendment or repeated-period fact. If access or timing evidence is missing, record a blocker; do not infer availability.
- **Cross-cutting:** new code and tests belong in `SignalForge.*` projects; enforce inward dependencies; preserve provider error distinctions, cancellation and provenance. Store only in an explicitly isolated store after backup/restore and ownership gates are met. Record source terms, reproducible requests without secrets, dates checked, limitations and test outcomes.

This discovery did not create a source integration, durable probe suite, database restore or scoring change. The subsequent SignalForge scaffold is described in the [rebuild plan](SIGNALFORGE-PLAN.md).
