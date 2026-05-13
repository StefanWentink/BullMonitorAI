# TipRanks API Probe Assessment — What You Have vs. What's Available

> **Generated:** 2026-06 | **Probes:** 81 files (27 tabs x 3 symbols: MSFT, GME, BMY)

---

## Executive Summary

You fetch **10 tabs** per stock but only actually **store data from 1** (`stock-aianalyst` → `TipRanksRating` flat snapshot). Eight other entities (`TipRanksAnalystRating`, `TipRanksInsiderTransaction`, `TipRanksHedgeFundActivity`, `TipRanksConsensusSnapshot`, `TipRanksDividend`, `TipRanksEarningsRecord`, `TipRanksOptionsActivity`, `TipRanksDrugPipelineEntry`) have full entity + migration + EF config but **zero import logic** — they are all stubs waiting to be wired.

Meanwhile, the API returns massive time-series datasets you're completely ignoring:
- **83 quarterly financial ratios going back 9.5 years** (stock-financials — not fetched)
- **49 quarterly buyback amounts going back 12+ years** (stock-buybacks — not fetched)
- **101 individual blogger posts with quality metrics** (stock-bloggers — not fetched)
- **23 weeks of media coverage sentiment** (stock-news — not fetched)
- **13 months of monthly consensus B/H/S** (stock-forecast — not fetched)

---

## Current State: What You Fetch and Store

### Actually fetched (10 tabs per stock):

| Tab | Fetched | Stored as | Import wired? |
|---|---|---|---|
| `stock-aianalyst` | ✅ | `TipRanksRating` (flat snapshot) | ✅ **YES** — the only fully wired one |
| `stock-insider-trading` | ✅ | `TipRanksInsiderTransaction` (entity exists) | ❌ **STUB** |
| `stock-statistics` | ✅ | Supplements `TipRanksRating` fields | ✅ Merged into snapshot |
| `stock-technical-analysis` | ✅ | Supplements `TipRanksRating` fields | ✅ Merged into snapshot |
| `stock-earnings-calendar` | ✅ | `TipRanksEarningsRecord` (entity exists) | ❌ **STUB** |
| `stock-hedge-funds` | ✅ | `TipRanksHedgeFundActivity` (entity exists) | ❌ **STUB** |
| `stock-dividends` | ✅ | `TipRanksDividend` (entity exists) | ❌ **STUB** |
| `stock-options-activity` | ✅ | `TipRanksOptionsActivity` (entity exists) | ❌ **STUB** |
| `stock-drug-pipeline` | ✅ | `TipRanksDrugPipelineEntry` (entity exists) | ❌ **STUB** |
| `stock-historical-prices` | ✅ (separate provider) | `StockPrice` | ✅ But Polygon is primary |

### Stub entities (migration + config exists, no import):

| Entity | Source tab | Data available | Rows per stock | Depth |
|---|---|---|---|---|
| `TipRanksAnalystRating` | stock-aianalyst `models.ratings[]` | Individual analyst rating events with PT, action, firm, rank | 7–52 | ~12 months |
| `TipRanksInsiderTransaction` | stock-insider-trading `models.ratings[]` | Individual insider txns with action type, shares, SEC link | 25–84 | ~12 months |
| `TipRanksHedgeFundActivity` | stock-hedge-funds `stocks_extra.hedgeFunds.holding[]` | Quarterly aggregate share counts | 9 | 2+ years |
| `TipRanksConsensusSnapshot` | stock-forecast `stocks_extra.analysts.consensus.month` | Monthly B/H/S/strongBuy/strongSell (all + best) | 26 (13×2) | 13 months |
| `TipRanksDividend` | stock-dividends `stocks_dividends.list[]` | Individual payments with dates, amounts, yield | 29–70 | 17+ years |
| `TipRanksEarningsRecord` | stock-earnings-calendar `stocks_earnings.list[]` | Quarterly EPS actual/estimate, revenue, surprise% | 32–33 | 8 years |
| `TipRanksOptionsActivity` | stock-options-activity `stocks_extra.options.activities` | Daily put/call flow, unusual trades | 50 activities | Rolling |
| `TipRanksDrugPipelineEntry` | stock-drug-pipeline | Drug compounds, phases, status | Varies | Current |

### Other data providers (non-TipRanks):

| Entity | Source | Import wired? | Daily snapshots since |
|---|---|---|---|
| `ZacksRating` | Zacks | ✅ | Apr 2026 |
| `FinvizSnapshot` | Finviz | ✅ | May 2026 |
| `EdgarFundamental` | SEC EDGAR XBRL | ✅ | Historical (per filing) |
| `FinraShortInterest` | FINRA | ✅ | ? |
| `FinraThresholdList` | FINRA | ✅ | ? |
| `FinraShortVolumeDaily` | FINRA | ❌ STUB | - |
| `StockPrice` | Polygon | ✅ | Historical (years) |

---

## What's Available But NOT Stored (by tab)

### Tabs you already fetch — data you throw away:

#### 1. `stock-insider-trading` (FETCHED, entity is STUB)

**`insiders.transactions[]`** — Monthly buy/sell/informative aggregates:
```json
{
  "date": "2026-04-01T00:00:00.000Z",
  "buy": 0, "sell": 1, "buyAmount": 0, "sellAmount": 1363,
  "informative": { "buyAmount": 0, "sellAmount": 0, "sell": 0, "buy": 0 }
}
```
- MSFT: 12 months, GME: 7 months, BMY: 10 months
- **This is the informative/uninformative breakdown — not in the individual txn entity design!**
- The individual `models.ratings[]` entries (84 for MSFT) map to `TipRanksInsiderTransaction` — but nobody writes them.

#### 2. `stock-earnings-calendar` (FETCHED, entity is STUB)

**`stocks_earnings[0].list[]`** — 32–33 quarters of EPS/revenue:
```json
{
  "reportedEPS": 1.13, "lastYearValue": 0.98,
  "yOyChange": { "percent": 0.153 },
  "revenue": { "totalIncome": 8873000000, "totalRevenue": 30038000000 },
  "fiscalPeriod": 4, "fiscalYear": 2018
}
```
- 8 years of quarterly data. **`TipRanksEarningsRecord` entity matches this perfectly but nobody writes to it.**

Also has **`transScript`** (latest quarter only):
- `guidance`: text string
- `sentiment`: object
- `keyPoints`: object
- **Not captured by any entity.**

#### 3. `stock-hedge-funds` (FETCHED, entity is STUB)

**`hedgeFunds.holding[]`** — 9 quarterly share counts:
```json
{ "amount": 125941225, "date": "2025-12-31T00:00:00.000Z" }
```
- `TipRanksHedgeFundActivity` entity stores `TotalHolders`/`HoldersChange`/`TotalShares`/`SharesChange` but the API only gives raw `amount` per quarter — **entity fields don't match the API shape!** The API has no holder count or change fields; those would need to be computed.

Also **172 individual HF ratings** (via `models.ratings[]`) — these are NOT represented by any entity. Each has fund name, position (buy/hold/sell), holding change, shares.

#### 4. `stock-dividends` (FETCHED, entity is STUB)

**`stocks_dividends[0].list[]`** — 29–70 individual payments:
```json
{
  "amount": 0.91, "declarationDate": "2026-03-10",
  "payDate": "2026-06-11", "recordDate": "2026-05-21",
  "annualizedPayout": 3.56, "yield": 0.0089,
  "isSpecialDividend": false, "payoutInterval": "quarterly"
}
```
- MSFT: 70 payments (17+ years). **`TipRanksDividend` entity matches but nobody writes.**

Also `yearly[]` — 12 annual yield summaries.

#### 5. `stock-options-activity` (FETCHED, entity is STUB)

**`options.activities.data[]`** — 50 unusual option trades:
```json
{
  "ticker": "MSFT260522C00515000",
  "name": "MSFT May 22 '26 515.00 Call",
  "volume": 125, "strike": 515, "type": "call",
  "sentiment": "negative", "closePrice": 0.16
}
```
- `TipRanksOptionsActivity` has `PutCallRatio`/`CallVolume`/`PutVolume`/`ImpliedVolatility` — **these aggregate fields aren't directly in the API response.** The API gives individual unusual trades, not aggregates.

Also **`options.list.data[]`** — 116 full chain entries (low value).

#### 6. `stock-drug-pipeline` (FETCHED, entity is STUB)

- Only has `prices` in `stocks_extra`. Drug data is in the page itself, not the payload.json.
- `TipRanksDrugPipelineEntry` entity exists but **the data may not be in the JSON payload we fetch.**

#### 7. `stock-aianalyst` (FETCHED — individual ratings NOT extracted)

**`models.ratings[]`** — 7–52 individual analyst ratings with price targets:
```json
{
  "date": "2025-06-04", "action": "reiterated", "position": "buy",
  "priceTarget": { "value": 520 },
  "expert": { "type": "analyst", "id": "analyst|4864" }
}
```
- **`TipRanksAnalystRating` entity matches perfectly but nobody writes to it.** Only aggregates go to `TipRanksRating`.

---

### Tabs you DO NOT fetch — new data available:

#### 8. `stock-forecast` (NOT FETCHED)

**NEW — Monthly consensus B/H/S history (best + all analysts):**
```json
{
  "date": "2026-05-01T00:00:00.000Z",
  "hold": 4, "buy": 53, "sell": 0, "strongSell": 0, "strongBuy": 21,
  "id": "strongBuy"
}
```
- 13 months × 2 series (all + best) = 26 rows per stock
- **`TipRanksConsensusSnapshot` entity matches! But tab isn't fetched and entity is a stub.**
- Also: individual analyst ratings (same as stock-aianalyst) — 52 for MSFT

#### 9. `stock-buybacks` (NOT FETCHED)

**NEW — Quarterly buyback dollar amounts:**
```json
{ "date": "2026-03-31T00:00:00.000Z", "value": 3400004011 }
```
- MSFT: 49 entries (12+ years back to 2014)
- GME: 16 entries, BMY: 49 entries
- **No entity exists. Needs new `TipRanksBuyback` entity.**

#### 10. `stock-bloggers` (NOT FETCHED)

**NEW — Individual blogger posts with quality metrics:**
```json
{
  "date": "2025-05-23", "position": "sell",
  "expert": { "type": "blogger", "rank": { "value": 852 }, "avgReturn": 0.158,
              "distribution": { "good": 152, "ratioGood": 0.57, "total": 265 } },
  "article": { "link": "https://seekingalpha.com/...", "site": "seekingalpha.com" }
}
```
- MSFT: 101 posts, GME: 12, BMY: 29
- **No entity exists. Needs new `TipRanksBloggerPost` entity.**
- The aggregate (BloggerPositiveCount etc.) is already on `TipRanksRating` — this gives the individual events.

#### 11. `stock-news` (NOT FETCHED)

**NEW — Weekly media coverage B/H/S:**
```json
{ "buy": 4, "sell": 2, "neutral": 7, "date": "2026-04-19T00:00:00.000Z" }
```
- MSFT: 23 weeks (~5 months), GME: 21, BMY: 22
- **No entity exists. Needs new `TipRanksMediaCoverage` entity.**

Also: 147–150 individual articles with per-article sentiment, 6 AI keyPoints, 10 weighted keywords, bull/bear summary narratives.

#### 12. `stock-financials` (NOT FETCHED)

**NEW — Full quarterly financial statements + 83 ratios:**
- `quarter[]`: 36–39 entries going back 9.5 years
- Each has: `balanceSheet` (45 fields), `cashFlow` (30 fields), `incomeStatement` (28 fields), `ratios` (83 fields)
- Key ratios: ROIC, ROE, ROA, FCF yield, operating/net/gross margins, debt/equity, current ratio, interest coverage, cash conversion cycle, P/E, P/S, P/B, EV/EBITDA, income quality, and 60+ more
- **No entity exists. This is BY FAR the richest dataset — dwarfs EDGAR.**
- EDGAR stores individual XBRL facts (one concept per row) — this gives 83 pre-computed ratios per quarter.

#### 13. `stock-risk-factors` (NOT FETCHED)

**NEW — SEC filing risk change counts:**
```json
{
  "periodDate": "2016-06-30", "type": "10K",
  "risks": { "total": 21, "added": 0, "change": 0, "removed": 0 },
  "year": 2016
}
```
- 34–38 filings, 10 years. Plus 10 weighted risk keywords.
- **No entity exists. Lower value — quarterly frequency.**

---

## Overlap Analysis: TipRanks Quarterly Ratios vs. What You Already Have

### vs. `FinvizSnapshot` (daily snapshots since May 2026):

| Metric | Finviz | TipRanks Quarterly | Overlap? |
|---|---|---|---|
| P/E, Forward P/E, PEG | ✅ | ✅ (PeRatio only, no forward) | Partial |
| P/B, P/S | ✅ | ✅ | Yes |
| Market cap | ✅ | No (different location) | N/A |
| EPS growth rates (this Y, next Y, 5Y) | ✅ | Not directly | Finviz unique |
| Revenue growth (YoY, QoQ) | ✅ | Available from IS deltas | Partial |
| Gross/Operating/Net margin | ✅ | ✅ (83 ratios, more granular) | **TipRanks wins** |
| ROA, ROE, ROIC | ✅ | ✅ + ROC employed, ROC tangible | **TipRanks wins** |
| D/E, Current ratio, Quick ratio | ✅ | ✅ + interest coverage, cash cycle | **TipRanks wins** |
| Dividend yield, Payout ratio | ✅ | ✅ | Yes |
| Short float/ratio/interest | ✅ | No | Finviz unique |
| Beta, ATR, RSI | ✅ | No | Finviz unique |
| SMA distances, 52w range | ✅ | No | Finviz unique |
| Performance (1w–5y) | ✅ | No | Finviz unique |
| Analyst recommendation/target | ✅ | No (different location) | N/A |
| **FCF yield, EV multiple, income quality** | ❌ | ✅ | **TipRanks unique** |
| **Cash conversion cycle** | ❌ | ✅ | **TipRanks unique** |
| **Receivables/inventory turnover** | ❌ | ✅ | **TipRanks unique** |
| **CapEx/share, OpCF/share** | ❌ | ✅ | **TipRanks unique** |
| **R&D to revenue** | ❌ | ✅ | **TipRanks unique** |

**Verdict:** Finviz is better for daily technical + short interest + forward estimates. TipRanks quarterly ratios are **massively richer** for fundamental quality analysis with 9.5 years of history vs. Finviz's 2 months of snapshots.

### vs. `EdgarFundamental` (XBRL facts):

| Aspect | EDGAR | TipRanks Quarterly |
|---|---|---|
| Data model | Individual XBRL concepts (1 row per fact) | Pre-computed quarterly statements + 83 ratios |
| Requires ratio computation? | **YES** — must compute ROIC, margins etc. yourself | **NO** — all 83 ratios pre-computed |
| Coverage | Every SEC filing ever | 36–39 quarters (~9.5 years) |
| Update latency | Depends on EDGAR sync | Same-day as TipRanks |
| Normalization | Raw GAAP concepts (vary per company) | Standardized fields |

**Verdict:** TipRanks quarterly ratios **replaces the need for EDGAR-derived ratio computation**. EDGAR remains useful for raw XBRL facts and longer history, but for scoring, TipRanks is strictly superior (pre-normalized, 83 fields, consistent schema).

### vs. `TipRanksRating` snapshot fields:

The daily snapshot stores a handful of fundamentals: P/E, PEG, P/B, P/S, ROE, revenue growth, EPS growth, yield, market cap, margins (3), D/E, current ratio, ROA.

TipRanks quarterly ratios provides **ALL of these plus 60+ more**, with **39 quarters of history** vs. daily snapshots that only exist since April 2026.

---

## What's Truly UNIQUE Per Source

### Only in TipRanks (not available elsewhere):
- SmartScore, AI scores, AI analysis reports
- Individual analyst ratings with TipRanks rank/successRate/avgReturn
- Individual blogger posts with blogger quality metrics
- Weekly media coverage B/H/S
- Monthly consensus B/H/S with strongBuy/strongSell breakdown
- Quarterly buyback dollar amounts (12+ years)
- Insider informative/uninformative classification
- Drug pipeline
- Quarterly financial ratios (83 pre-computed, normalized)
- Risk factor change counts per SEC filing

### Only in Finviz:
- Short float/ratio/interest (daily)
- Forward P/E, EPS growth estimates (this Y, next Y, 5Y)
- SMA distances, 52w range distances
- Performance buckets (1w through 5y)
- Relative volume
- Analyst recommendation (1–5 scale)

### Only in EDGAR:
- Raw XBRL facts (infinite historical depth)
- Non-standard GAAP concepts unique to specific companies
- Filing metadata (form type, filing date)

### Only in Zacks:
- Zacks Rank (1–5)
- Zacks-specific consensus/surprise data

### Only in FINRA:
- Regulatory short interest (bi-monthly settlement)
- Threshold list (failure-to-deliver)
- Daily short volume

### Only in Polygon:
- Intraday/daily OHLCV prices (authoritative)
- Splits, dividends (corporate actions)

---

## Priority Recommendation

### Tier 0: Wire the stubs you already fetch (ZERO new HTTP requests)

| Task | Entity | Data already in response | Effort |
|---|---|---|---|
| Wire `TipRanksAnalystRating` import | `TipRanksAnalystRating` | `models.ratings[]` from stock-aianalyst (7–52 per stock) | S |
| Wire `TipRanksInsiderTransaction` import | `TipRanksInsiderTransaction` | `models.ratings[]` from stock-insider-trading (25–84 per stock) | S |
| Wire `TipRanksEarningsRecord` import | `TipRanksEarningsRecord` | `stocks_earnings[0].list[]` from stock-earnings-calendar (32–33 per stock, 8 years) | S |
| Wire `TipRanksDividend` import | `TipRanksDividend` | `stocks_dividends[0].list[]` from stock-dividends (29–70 per stock, 17+ years) | S |
| Wire `TipRanksHedgeFundActivity` import | `TipRanksHedgeFundActivity` | `stocks_extra.hedgeFunds.holding[]` from stock-hedge-funds (9 quarters) | S — **but entity fields don't match API; needs fixing** |
| Wire `TipRanksOptionsActivity` import | `TipRanksOptionsActivity` | `stocks_extra.options.activities.data[]` from stock-options-activity | S — **entity fields don't match API; needs redesign** |

### Tier 1: Add stock-forecast tab (+1 HTTP request, entity exists)

| Task | Entity | Data | Effort |
|---|---|---|---|
| Fetch `stock-forecast` + wire `TipRanksConsensusSnapshot` | `TipRanksConsensusSnapshot` | 13 months × 2 series monthly B/H/S | S |

### Tier 2: Add new tabs with new entities (+3 HTTP requests)

| Task | New entity needed | Data | Effort |
|---|---|---|---|
| Fetch `stock-buybacks` + new entity | `TipRanksBuyback` | 16–49 quarterly amounts, 12+ years | S |
| Fetch `stock-bloggers` + new entity | `TipRanksBloggerPost` | 12–101 posts with quality metrics | S |
| Fetch `stock-news` + new entity | `TipRanksMediaCoverage` | 21–23 weekly B/H/S, ~5 months | S |

### Tier 3: The big one (+1 HTTP request, large entity)

| Task | New entity needed | Data | Effort |
|---|---|---|---|
| Fetch `stock-financials` + new entity | `TipRanksQuarterlyFinancials` | 83 ratios × 39 quarters, 9.5 years | M |

### Tier 4: Also capture from already-fetched tabs

| Task | Source | Data | Effort |
|---|---|---|---|
| Monthly insider aggregates (informative breakdown) | stock-insider-trading `insiders.transactions[]` | 7–12 monthly summaries | XS |
| Earnings transcript sentiment + guidance | stock-earnings-calendar `transScript` | Latest quarter only | XS |

---

## Entity/API Mismatches Found

| Entity | Issue |
|---|---|
| `TipRanksHedgeFundActivity` | Has `TotalHolders`/`HoldersChange`/`TotalShares`/`SharesChange` — API only gives `{amount, date}` per quarter. Holder counts/changes not in API. |
| `TipRanksOptionsActivity` | Has `PutCallRatio`/`CallVolume`/`PutVolume`/`ImpliedVolatility` — API gives individual unusual trades, not these aggregates. |
| `TipRanksConsensusSnapshot` | Has no `StrongBuyCount`/`StrongSellCount` — API provides these (`strongBuy`, `strongSell` fields). Entity needs 2 new columns. |
