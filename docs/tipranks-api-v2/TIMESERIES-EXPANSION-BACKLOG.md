# TipRanks Time-Series Data Expansion — Backlog

> **Status:** ✅ Complete (all scoring-relevant items implemented)  
> **Created:** 2026-06  
> **Last Updated:** 2026-06  
> **Assessment:** See [PROBE-ASSESSMENT.md](PROBE-ASSESSMENT.md) for raw probe data inventory.  
> **Goal:** Maximize time-series depth from TipRanks API; fix data gaps in existing pipeline; add high-value new tabs.

### Implementation Progress

| Story | ID | Item | Status |
|---|---|---|---|
| 1 | A-01 | StrongBuy/StrongSell consensus fix | ✅ Done — code + migration (truncate + 2 columns) |
| 2 | A-02 | Insider monthly aggregates (informative breakdown) | ✅ Done — new entity + code + migration |
| 3 | A-04 | KPIs (company-specific segment metrics, 9Y) | ✅ Done — new entity + code + migration |
| 4 | B-01 | `stock-buybacks` → TipRanksBuyback | ✅ Done — new tab + entity + code + migration |
| 5 | B-02 | `stock-bloggers` → TipRanksBloggerPost | ✅ Done — new tab + entity + code + migration |
| 6 | B-03a | `stock-news` → TipRanksMediaCoverage (weekly B/H/S) | ✅ Done — new tab + entity + code + migration |
| 7 | B-04 | `stock-financials` → TipRanksQuarterlyRatio (30+ ratios) | ✅ Done — new tab + entity (30 ratio columns) + code + migration |
| — | A-03 | Earnings transcript sentiment + guidance | ⛔ Deferred — latest quarter only, no history, not scoring-relevant |
| — | A-05 | Risk factor change counts | ⛔ Deferred — low signal-to-noise, quarterly counts not actionable |
| — | A-06 | Verify options activity aggregation | ✅ Done — documented limitation in entity/model/extension XML docs |
| — | B-03b | TipRanksNewsArticle (individual articles) | ⛔ Deferred — 5-day rolling window, gaps without daily sync, MediaCoverage already captures sentiment |

---

## Current State

### Pipeline is fully wired
The entire fetch→map→persist pipeline works: `TipRanksRatingProvider` fetches 13 tabs concurrently → extension classes map to DTOs → `TipRanksData` aggregates all → `TipRanksRatingImportService` calls `TipRanksTimeSeriesService.SyncAsync()` → 15 entities get bulk-inserted with deduplication.

### Currently fetched tabs (13):
1. `stock-aianalyst` — **primary tab** (SmartScore, AI, fundamentals, analyst consensus, blog/investor/news aggregates, KPIs, risk factors, technical, 52 analyst ratings, 13-month consensus history)
2. `stock-insider-trading` — 84 individual insider txns + 12 monthly aggregates
3. `stock-statistics` — supplementary fundamentals (Beta, EpsGrowth, EpsTtm etc.)
4. `stock-technical-analysis` — RSI, MACD, moving averages, pivot points
5. `stock-earnings-calendar` — 32-33 quarterly EPS/revenue records (8 years)
6. `stock-hedge-funds` — 9 quarterly HF share counts + 172 individual HF ratings
7. `stock-dividends` — 29-70 dividend payments (17+ years)
8. `stock-options-activity` — unusual options trades, aggregated to put/call ratio
9. `stock-drug-pipeline` — drug pipeline entries (pharma stocks)
10. `stock-buybacks` — 16-49 quarterly buyback amounts (12+ years)
11. `stock-bloggers` — 12-101 individual blogger posts with quality metrics
12. `stock-news` — 21-23 weekly media coverage B/H/S sentiment
13. `stock-financials` — 39 quarterly financial ratios (30+ pre-computed, 9.5 years)

### Currently stored entities:

| Entity | Natural Key | Rows/stock | Depth | Populated? |
|---|---|---|---|---|
| `TipRanksRating` | StockId + Date | 1/day | Since Apr 2026 | ✅ Daily snapshot |
| `TipRanksAnalystRating` | ExternalId | 7-52 | ~12 months | ✅ Event stream |
| `TipRanksConsensusSnapshot` | StockId + Date + IsTopAnalysts | 26 (13×2) | 13 months | ✅ Monthly B/H/S + StrongBuy/StrongSell |
| `TipRanksEarningsRecord` | StockId + FiscalYear + FiscalQuarter | 32-33 | 8 years | ✅ Quarterly EPS/revenue |
| `TipRanksInsiderTransaction` | ExternalId | 25-84 | ~12 months | ✅ Event stream |
| `TipRanksInsiderMonthlySummary` | StockId + Date | 7-12 | ~12 months | ✅ Monthly w/ informative breakdown |
| `TipRanksHedgeFundActivity` | StockId + Date | 9 | 2+ years | ✅ Quarterly |
| `TipRanksDividend` | StockId + ExDate | 29-70 | 17+ years | ✅ Per-payment |
| `TipRanksOptionsActivity` | StockId + Date | 1/sync | Rolling | ✅ Aggregated |
| `TipRanksDrugPipelineEntry` | StockId + Name + Stage | Varies | Current | ✅ |
| `TipRanksKpi` | StockId + KpiGroup + MetricName + Date | 100-300+ | 9 years | ✅ Quarterly segment metrics |
| `TipRanksBuyback` | StockId + Date | 16-49 | 12+ years | ✅ Quarterly |
| `TipRanksBloggerPost` | ExternalId | 12-101 | ~12 months | ✅ Event stream |
| `TipRanksMediaCoverage` | StockId + Date | 21-23 | ~5 months | ✅ Weekly B/H/S |
| `TipRanksQuarterlyRatio` | StockId + FiscalYear + FiscalPeriod | 39 | 9.5 years | ✅ 30+ pre-computed ratios |

---

## PART A: Fixes on Existing Data

### A-01: Add StrongBuy/StrongSell to consensus pipeline

**Problem:** API returns `strongBuy` and `strongSell` counts per month but they are dropped at every layer:
- `TipRanksConsensusSnapshotDto` — missing `StrongBuy` / `StrongSell` properties
- `ConsensusSnapshot` DTO — missing properties
- `TipRanksConsensusSnapshot` entity — missing `StrongBuyCount` / `StrongSellCount` columns
- Mapping in `TipRanksRatingExtensions.AddSeries()` — doesn't map them

**API data (verified):**
```json
{
  "date": "2026-05-01T00:00:00.000Z",
  "hold": 4, "buy": 53, "sell": 0,
  "strongSell": 0, "strongBuy": 21,
  "id": "strongBuy"
}
```

**Impact:** MSFT has 21 strongBuy vs 53 buy — significant differentiation lost. The strongBuy count is a leading indicator of conviction upgrades.

**Fix steps:**
1. Add `StrongBuy` / `StrongSell` to `TipRanksConsensusSnapshotDto`
2. Add to `ConsensusSnapshot` DTO
3. Add `StrongBuyCount` / `StrongSellCount` columns to `TipRanksConsensusSnapshot` entity
4. EF migration
5. Update `TipRanksRatingExtensions.AddSeries()` mapping
6. Update `TipRanksTimeSeriesService.SyncConsensusSnapshots()` mapping

**Data repair:** After deploying, existing rows will have null for the new columns. Since the API returns the full 13-month window, the next sync cycle will not insert new rows (same Date+IsTopAnalysts keys exist). Options:
- (a) Delete existing consensus rows and let next sync re-populate all 13 months with new fields ← **recommended** (small table, natural re-fill)
- (b) Add an UPDATE pass that fetches and patches existing rows

**Effort:** S | **Priority:** P0 (data quality — we're losing signal right now)

---

### A-02: Capture monthly insider aggregates (informative breakdown)

**Problem:** `stock-insider-trading` returns `insiders.transactions[]` — 12 monthly aggregates with a crucial **informative vs uninformative** breakdown that is NOT stored anywhere.

**API data (verified):**
```json
{
  "date": "2025-05-01T00:00:00.000Z",
  "buy": 0, "sell": 5, "buyAmount": 0, "sellAmount": 131819,
  "informative": { "buyAmount": 0, "sellAmount": 104319, "sell": 3, "buy": 0 }
}
```
- MSFT: 12 months, GME: 7 months, BMY: 10 months

**Current state:** Individual transactions are stored in `TipRanksInsiderTransaction` with `ActionType` (informativeBuy/informativeSell etc.), but the pre-computed monthly aggregates with dollar amounts and informative breakdown are discarded.

**Options:**
- (a) New entity `TipRanksInsiderMonthlySummary` with `{Date, BuyCount, SellCount, BuyAmount, SellAmount, InformativeBuyCount, InformativeSellCount, InformativeBuyAmount, InformativeSellAmount}`
- (b) Compute from existing `TipRanksInsiderTransaction` rows at query time — BUT we don't store dollar amounts on individual txns, only share counts. **The dollar amounts are only in the aggregate.**

**Recommendation:** Option (a) — new entity. The dollar amounts and informative breakdown are pre-computed by TipRanks and not derivable from what we store.

**Effort:** S | **Priority:** P1

---

### A-03: Capture earnings transcript sentiment + guidance

**Problem:** `stock-earnings-calendar` returns `transScript` for the latest quarter:
```json
{
  "fiscalQuarter": 3, "fiscalYear": 2026,
  "guidance": "management guided for...",
  "sentiment": { ... },
  "keyPoints": { ... }
}
```
Currently discarded.

**Fix:** Add `TranscriptGuidance` (string), `TranscriptSentiment` (string/JSON) to `TipRanksEarningsRecord` for the most recent quarter. OR: store as separate `TipRanksEarningsTranscript` entity.

**Effort:** S | **Priority:** P2 (only latest quarter, no deep history)

---

### A-04: Capture KPIs (company-specific segment metrics) — already in stock-aianalyst!

**Problem:** `stock-aianalyst` returns `kpis.list[]` with company-specific quarterly segment metrics that are completely ignored.

**Data (verified for MSFT, 8 KPI groups, 36 quarterly entries each going back to 2017):**
- `cloud_revenue` — 36 quarters of Azure/cloud revenue ($4.5B→$54.5B)
- `cloud_gross_margin` — 36 quarters
- `365_subscribers` — 36 quarters
- `rpo` (remaining performance obligation) — 36 quarters
- `gross_margin` — 3 segments × 36 quarters
- `revenue_by_segment` — 4 segments × 36 quarters
- `operating_expense_breakdown` — 4 categories × 36 quarters
- `operating_income_breakdown` — 4 segments × 36 quarters

GME has 2 groups (revenue_by_segment, opex_breakdown), BMY has 1 (revenue_by_segment).

**Value:** Company-specific quarterly segment data going back **9 years**. This is segment-level growth trend data — perfect for fundamental quality scoring.

**Entity design:**
```csharp
public class TipRanksKpi : IStockIdEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public string KpiSlug { get; set; }      // "cloud_revenue", "revenue_by_segment"
    public string MetricSlug { get; set; }   // "cloud_revenue", "intelligent_cloud" etc.
    public DateOnly Date { get; set; }
    public decimal Value { get; set; }
    public DateTime CreatedAt { get; set; }
    public Stock Stock { get; set; } = null!;
}
// Natural key: StockId + KpiSlug + MetricSlug + Date
```

**Effort:** M (new entity, new DTO, new extension, new sync step — but NO new HTTP request!) | **Priority:** P1

---

### A-05: Capture risk factor change counts — already in stock-aianalyst!

**Problem:** `stock-aianalyst` returns `riskFactors.reportsOverview[]` with 34-38 SEC filing reports and `keywords[]` — both discarded.

**Data (verified):**
```json
{
  "periodDate": "2016-06-30", "reportedAt": "2016-07-28", "type": "10K",
  "risks": { "total": 21, "added": 0, "change": 0, "removed": 0 },
  "quarter": 2, "year": 2016
}
```
- 34-38 filings, going back to **2016**. 10 weighted risk keywords.

**Entity:** `TipRanksRiskFactorReport`
**Effort:** S | **Priority:** P2 (low frequency signal, quarterly)

---

### A-06: Verify TipRanksOptionsActivity aggregation accuracy

**Problem:** `TipRanksOptionsActivity` stores `PutCallRatio`, `CallVolume`, `PutVolume`, `ImpliedVolatility`. The extension computes these from individual unusual option trades. But the API gives 50 **unusual** trades, not all trades — so aggregated volumes may be unrepresentative.

**Action:** Verify whether total call/put volumes represent the full market or only unusual activity. If only unusual, consider:
- Renaming fields to `UnusualCallVolume` etc.
- OR storing individual unusual trades for timing signal detection

**Effort:** XS (investigation only) | **Priority:** P2

---

## PART B: New Tabs to Fetch

### B-01: `stock-buybacks` — Quarterly buyback amounts

**NEW TAB:** +1 HTTP request per stock per sync

**Data (verified):**
```json
{ "date": "2026-03-31T00:00:00.000Z", "value": 3400004011 }
```
- MSFT: 49 entries (**12+ years**, back to 2014-Q1)
- GME: 16 entries, BMY: 49 entries
- Simple `{date, value}` pairs — cleanest possible entity

**Value:**
- Buyback acceleration (4Q trend) = management conviction signal
- Buyback/marketCap ratio = capital allocation quality
- Combined with insider buys = very strong timing signal
- **Deepest unique time-series available** (12+ years)

**Entity:**
```csharp
public class TipRanksBuyback : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public DateOnly Date { get; set; }       // Quarter end date
    public decimal Value { get; set; }       // Buyback amount in USD
    public DateTime CreatedAt { get; set; }
    public Stock Stock { get; set; } = null!;
}
// Natural key: StockId + Date
```

**Effort:** S | **Priority:** P0 (deepest history, simplest structure, highest signal value)

---

### B-02: `stock-bloggers` — Individual blogger posts with quality metrics

**NEW TAB:** +1 HTTP request per stock per sync

**Data (verified):**
- `bloggers.ratings[]` — 12-101 string IDs referencing `models.ratings[]`
- Each `models.ratings[]` entry: `{date, position (buy/sell), action, expert.uid, article.link}`
- Each `models.experts[]` entry: `{name, firm, rank.value, avgReturn, distribution.{good, ratioGood, total}}`

**Population:** MSFT=101, GME=12, BMY=29

**Value:** Quality-weighted blogger sentiment burst detection. Each post has date + position + blogger quality metrics → enables `BloggerBurstPositive14D` leaf.

**Entity:**
```csharp
public class TipRanksBloggerPost : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public string? ExternalId { get; set; }
    public DateOnly Date { get; set; }
    public required string Position { get; set; } // "buy" | "sell"
    public string? Action { get; set; }
    public string? BloggerName { get; set; }
    public string? BloggerFirm { get; set; }
    public int? BloggerRank { get; set; }
    public double? BloggerSuccessRate { get; set; }
    public double? BloggerAvgReturn { get; set; }
    public string? ArticleUrl { get; set; }
    public string? ArticleSite { get; set; }
    public DateTime CreatedAt { get; set; }
    public Stock Stock { get; set; } = null!;
}
// Natural key: StockId + ExternalId
```

**Effort:** S | **Priority:** P0

---

### B-03: `stock-news` — Weekly media coverage + individual articles

**NEW TAB:** +1 HTTP request per stock per sync

**Data (verified):**

**mediaCoverage[] — weekly B/H/S (THE GEM):**
```json
{ "buy": 4, "sell": 2, "neutral": 7, "date": "2026-04-19T00:00:00.000Z" }
```
- MSFT: 23 weeks (~5 months), GME: 21, BMY: 22
- **Weekly sentiment trends — enables `MediaCoverageSentimentShift` leaf**

**news[] — individual articles (shorter window, must be synced repeatedly):**
```json
{
  "date": "2026-04-20T06:27:00.000Z",
  "title": "...", "siteName": "Zacks",
  "sentiment": "positive",
  "link": "https://..."
}
```
- 147-150 articles, ~5 day rolling window

**Also:** `keyPoints[]` (6 AI summaries), `keywords[]` (10 weighted themes), `summary.keypoints` (bull/bear narratives)

**Entities:**
```csharp
public class TipRanksMediaCoverage : IStockDateEntity { ... }  // StockId + Date
public class TipRanksNewsArticle : IStockDateEntity { ... }    // StockId + Url (dedup)
```

**Effort:** S | **Priority:** P0 (mediaCoverage), P1 (individual articles)

---

### B-04: `stock-financials` — Full quarterly financial statements + 83 ratios

**NEW TAB:** +1 HTTP request per stock per sync

**Data (verified):**
- `quarter[]` — 36-39 entries, each with:
  - `balanceSheet` (45 fields)
  - `cashFlow` (30 fields)
  - `incomeStatement` (28 fields)
  - `ratios` (**83 fields** — profitability, returns, leverage, efficiency, valuation, per-share, quality)
- `year[]` — 9 annual entries
- `ttm[]` — 39-40 trailing entries
- **Depth: 9.5 years** (back to FY2017-Q1 / Sep 2016)

**Key ratios NOT available from any other source:**
ROIC, FCF yield, income quality, cash conversion cycle, R&D/revenue, receivables/inventory turnover, interest coverage, operating CF/share, capex/share, tangible book value/share, and 50+ more.

**Comparison with existing sources:**
| Aspect | EdgarFundamental | FinvizSnapshot | TipRanks Quarterly |
|---|---|---|---|
| Ratios | Must compute yourself | ~15 current-day only | **83 pre-computed** |
| History | Full filing history | Since May 2026 | **9.5 years** |
| Updates | EDGAR sync delay | Daily | Same-day as TipRanks |
| Schema | Varies per company (XBRL) | Standardized | **Standardized** |

**Entity:** `TipRanksQuarterlyFinancials` — store the 83 ratios as columns (or top ~30 most useful as columns + rest as JSON blob).

**Effort:** M (large entity, many fields to map) | **Priority:** P1 (extremely high value but requires careful design)

---

## PART C: Data Repair Plan

### C-01: Repair consensus snapshots (strongBuy/strongSell backfill)

After A-01 migration:
1. `DELETE FROM TipRanksConsensusSnapshots` — small table, full 13 months will re-populate on next sync
2. OR: Run a one-time UPDATE from fetched data if we want to keep CreatedAt timestamps

### C-02: Verify HedgeFundActivity TotalHolders accuracy

The mapping sets `TotalHolders` only for the most-recent quarter (from `ratings.Count`). For historical quarters, it's null. This is an API limitation, not a bug — document and accept.

### C-03: Backfill new entities on first sync

All new entities (buybacks, bloggers, media coverage, financials) will auto-fill from the API on first sync:
- Buybacks: 49 quarters auto-inserted (12+ years)
- Blogger posts: 12-101 posts auto-inserted (~12 months)
- Media coverage: 21-23 weeks auto-inserted (~5 months)
- Earnings records: 32-33 quarters (already filling)
- Dividends: 29-70 payments (already filling)

No separate backfill step needed — the API returns full history on every call.

---

## Priority Matrix

### P0 — ✅ All Complete

| ID | Type | Item | New HTTP? | Effort | Status |
|---|---|---|---|---|---|
| A-01 | FIX | Add StrongBuy/StrongSell to consensus pipeline + repair | No | S | ✅ |
| B-01 | NEW TAB | `stock-buybacks` → TipRanksBuyback | +1/stock | S | ✅ |
| B-02 | NEW TAB | `stock-bloggers` → TipRanksBloggerPost | +1/stock | S | ✅ |
| B-03a | NEW TAB | `stock-news` → TipRanksMediaCoverage (weekly B/H/S) | +1/stock | S | ✅ |

### P1 — ✅ All Complete

| ID | Type | Item | New HTTP? | Effort | Status |
|---|---|---|---|---|---|
| A-02 | NEW ENTITY | Monthly insider aggregates (informative breakdown) | No | S | ✅ |
| A-04 | NEW ENTITY | KPIs from stock-aianalyst (segment metrics, 9 years) | No | M | ✅ |
| B-04 | NEW TAB | `stock-financials` → TipRanksQuarterlyRatio (30+ ratios) | +1/stock | M | ✅ |

### Deferred — Not Scoring-Relevant

| ID | Type | Item | Reason |
|---|---|---|---|
| A-03 | ENRICH | Earnings transcript sentiment + guidance | Latest quarter only, no history accumulates, AI sentiment quality questionable |
| A-05 | NEW ENTITY | Risk factor change counts (from stock-aianalyst) | Risk factor count changes are noisy; real value would require NLP on text |
| A-06 | INVESTIGATE | Verify options activity aggregation accuracy | ✅ Done — volumes are from ~50 unusual trades only, not full market. Documented in entity/model/extension XML docs. Column names kept as-is (no data loss), misleading docs corrected. |
| B-03b | ADD TO B-03 | TipRanksNewsArticle (individual articles from stock-news) | 5-day rolling window requires daily sync to accumulate; MediaCoverage weekly B/H/S already captures the sentiment signal with 5 months depth |

---

## Scoring Leaves Enabled

| Leaf | Data Source | Priority | Phase |
|---|---|---|---|
| `ConsensusStrongBuyVelocity` | A-01 (strongBuy counts over 13 months) | P0 | 2 |
| `BuybackAcceleration` | B-01 (4Q buyback trend) | P0 | 2 |
| `BloggerBurstPositive14D` | B-02 (quality-weighted blogger posts) | P0 | 2 |
| `MediaCoverageSentimentShift` | B-03a (weekly B/H/S trend) | P0 | 2 |
| `InsiderInformativeBurst` | A-02 (informative buy clustering) | P1 | 2 |
| `SegmentGrowthAcceleration` | A-04 (KPI segment trends) | P1 | 2-3 |
| `MarginExpansionTrend` | B-04 (quarterly ROIC/margin) | P1 | 2-3 |
| `ValuationReRating` | B-04 (PE compression + earnings growth) | P1 | 2-3 |

---

## HTTP Budget After Changes

| State | Tabs/stock | Notes |
|---|---|---|
| Before this sprint | 9 + 1 (prices) | stock-aianalyst, insider-trading, statistics, technical-analysis, earnings-calendar, hedge-funds, dividends, options-activity, drug-pipeline + historical-prices |
| Current (after P0+P1) | 13 + 1 | Added: stock-buybacks, stock-bloggers, stock-news, stock-financials |

No need for stock-forecast (stock-aianalyst already has identical consensus + ratings data).

---

## Decision Log

| Date | Decision | Rationale |
|---|---|---|
| 2026-06 | Pipeline IS fully wired | Earlier analysis incorrectly concluded entities were stubs. `TipRanksTimeSeriesService` persists all 8 entities via `SyncAsync()` called from `TipRanksRatingImportService`. |
| 2026-06 | stock-forecast NOT needed | stock-aianalyst returns identical consensus month history (13 months × 2 series) and 52 analyst ratings. Verified identical JSON content. |
| 2026-06 | stock-aianalyst has hidden gems | KPIs (company-specific segment metrics, 36Q/9Y), riskFactors (34-38 SEC filings, 10Y), news.keyPoints — all currently discarded from already-fetched tab. |
| 2026-06 | StrongBuy/StrongSell data loss is P0 | API sends these counts but DTO/entity/mapping all lack the fields. MSFT has 21 strongBuy — losing this differentiation degrades consensus quality signal. |
| 2026-06 | stock-ratios is broken | HTTP 400 for all 3 test symbols — skip. |
| 2026-06 | stock-revenue/stock-marketcap have no unique data | stocks_extra[0] = only _id. Skip. |
| 2026-06 | Buybacks are highest-value new tab | Deepest unique history (12+ years), simplest structure, strongest fundamental signal. |
| 2026-06 | MediaCoverage > individual articles | Weekly B/H/S has 5 months depth vs 5 days for articles. Articles need repeated sync to accumulate history. |
| 2026-06 | TipRanks quarterly financials could replace EDGAR ratio computation | 83 pre-computed standardized ratios vs computing from raw XBRL facts. 9.5 years depth. |
| 2026-06 | All 7 stories implemented in single sprint | 9→15 entities, 9→13 tabs, 5 migrations. Pipeline now captures StrongBuy/StrongSell, insider dollar amounts, segment KPIs, buybacks, blogger posts, media coverage, and 30+ quarterly financial ratios. |
| 2026-06 | A-03 deferred — not scoring-relevant | Latest quarter transcript only, no history accumulates, AI-generated sentiment quality questionable vs EPS surprise data already stored. |
| 2026-06 | A-05 deferred — low signal-to-noise | Risk factor count changes (added/removed) from SEC filings are noisy. Real value would require NLP on text content, which TipRanks doesn't expose. |
| 2026-06 | A-06 deferred — document-only | Options activity aggregates 50 unusual trades, not full market. Rename fields to `Unusual*` when touching that entity next; no new infrastructure needed. |
| 2026-06 | B-03b deferred — MediaCoverage sufficient | Individual articles have 5-day rolling window requiring daily sync to accumulate. Weekly MediaCoverage B/H/S captures the same sentiment signal with 5 months depth from a single call. Revisit only if frontend needs a news feed panel. |
