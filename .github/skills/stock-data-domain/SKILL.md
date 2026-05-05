---
name: stock-data-domain
description: >-
  Stock data domain reference — TipRanks, Zacks, EDGAR, FINRA, Finviz field semantics, known quirks, scoring relevance
---

# Stock Data Domain — BullMonitor Field Reference

## When to read this file
Read before any work involving:
- Interpreting or scoring provider fields (`SmartScore`, `ZacksRank`, `AnalystUpsidePercent`, etc.)
- Adding new scoring leaves that consume provider data
- Mapping provider DTOs to scoring inputs
- Deciding which source is authoritative for a given concept

---

## Data source overview

| Source | Project | Update frequency | Primary use |
|---|---|---|---|
| **TipRanks** | `Mine.TipRanks` | Daily (cookie-auth scrape) | Analyst ratings, Smart Score, insider activity, short interest, news sentiment, EPS history |
| **Zacks** | `Mine.Zacks` | Daily (scrape) | Zacks Rank, EPS estimates/surprises, dividend yield, last price |
| **EDGAR** | `Mine.Edgar` (XBRL) | Quarterly (10-K/10-Q filing) | Revenue, net income, EPS diluted, free cash flow, debt — authoritative fundamentals |
| **FINRA** | `Mine.Finra` | Bi-weekly | Short interest (SI%), days-to-cover — more authoritative than TipRanks SI |
| **Finviz** | `Mine.Finviz` | Daily | Forward P/E, P/S, RSI, beta, market cap — valuation supplement |
| **FMP** | `Mine.FinancialModelingPrep` | On-demand | Upgrade/downgrade events; 100 req/day — not suitable for bulk sync |
| **Yahoo** | `Mine.Yahoo` | Deprecated in scoring | Price history gap-fill only |
| **Price** | Aggregated from Zacks/TipRanks | Daily | RS Rating computation, sell-signal detection, relative return |

---

## TipRanks fields

### `SmartScore` (1–10)
TipRanks proprietary composite. 8 = "Outperform" threshold. Combines: analyst ratings, insider activity, hedge-fund activity, blogger sentiment, news sentiment, fundamentals, technicals.
- **Scoring use**: raw signal for `ConvictionPillar`; 8+ is a strong positive modifier.
- **Quirk**: scale is 1–10, not 0–100. Normalize to 0–100 via `(score - 1) / 9 * 100` before weighting.

### `AllBuyCount` / `AllHoldCount` / `AllSellCount`
All analyst consensus counts (covering 0–6 months window).

### `BestBuyCount` / `BestHoldCount` / `BestSellCount`
Top-analyst-only consensus (higher quality, lower count). Prefer `Best*` for `AnalystConviction` scoring.

### `AllPriceTarget` / `BestPriceTarget`
Consensus price target in USD. `BestPriceTarget` is used as `RawPriceTarget` in the scoring engine when available.

### `AllUpsidePercent` / `BestUpsidePercent`
Upside as a **fraction** (0.063 = 6.3%). Multiply by 100 for display. Used for `AnalystUpsidePercent` on `StockSummaryResult`.

### `AiScore` (0–100)
TipRanks AI analysis score. Composite of `AiFinancialScore`, `AiTechnicalScore`, `AiValuationScore`, `AiEarningsCallScore`.
- **Scoring use**: supplemental signal in `ConvictionPillar`; lower weight than analyst consensus.

### `SentimentScore` (0–1), `SentimentLabel`
News sentiment. `SentimentScore` 0.6+ = positive. Used in `MomentumPillar`.

### `BuzzRatio`
Last-week article count / weekly average. > 1.5 = elevated buzz. Used as a momentum signal.

### `ShortInterestPercent`
Short interest as a **fraction** of float (0.12 = 12%). Use `(double)siPct` before scoring — stored as `decimal` in entity.
- **Authoritative source**: prefer `LatestFinraShortInterest.DaysToCoverQuantity` over TipRanks for days-to-cover.

### `ShortRatioDays`
Days-to-cover (short float ÷ avg daily volume). > 5 = elevated; > 10 = squeeze candidate.

### `InsiderBuyCount3M` / `InsiderSellCount3M`
Net insider activity over 3 months. Positive net buy is a conviction signal.

### `AnalystUpsidePercent`
Fallback field on the TipRanks rating entity — mirrors `AllUpsidePercent` when no computed upside is available.

---

## Zacks fields

### `ZacksRank` (1–5)
1 = Strong Buy, 2 = Buy, 3 = Hold, 4 = Sell, 5 = Strong Sell.
- **Scoring use**: momentum / confirmation signal. Rank 1–2 = positive; 4–5 = negative modifier.
- **Quirk**: direction is inverted relative to most scores — lower is better.

### `DividendYield`
Annual dividend yield as a fraction. Preferred source over TipRanks `Yield` (more reliable coverage).

### `Last`
Latest close price from Zacks. Used as `currentPrice` fallback when `LatestPrice` is null.

### `EarningsEstimate`
Forward EPS estimate and surprise history. Drives `EpsBeatStreak` in `ComputeMeta`.

---

## EDGAR fields (`EdgarFundamental`)

Each row is one XBRL fact for one stock, concept, and period.

### Key concepts used in scoring

| Concept | Meaning | Scoring use |
|---|---|---|
| `Revenues` | Total revenue | Revenue growth (QoQ, YoY) |
| `NetIncomeLoss` | GAAP net income | Profitability signal |
| `EarningsPerShareDiluted` | Diluted EPS | EPS growth, beat streak |
| `OperatingIncomeLoss` | Operating income | Operating leverage |
| `ResearchAndDevelopmentExpense` | R&D spend | Innovation signal (sector-specific) |
| `CashAndCashEquivalentsAtCarryingValue` | Cash on hand | Liquidity |
| `LongTermDebt` | LT debt | Leverage ratio |

### Period types
- `FiscalPeriod = "FY"` → annual 10-K filing.
- `FiscalPeriod = "Q1"–"Q4"` → quarterly 10-Q filing.
- `PeriodStart` is null for balance-sheet point-in-time values.

### Freshness
`EdgarFundamental.Date` = insert date. A stock with any row dated within 7 days is considered up-to-date and skipped on the next sync.

---

## FINRA fields

### `DaysToCoverQuantity` (days-to-cover)
Preferred over `TipRanksRating.ShortRatioDays` — FINRA is the regulatory source.

### `ShortInterestQuantity` / `ShortInterestPercent`
Absolute share count and percent of float. Published bi-weekly (mid-month and end-of-month).

### `ChangePercent`
Change in short interest vs prior period. Positive = shorts increasing (bearish signal).

---

## Finviz fields

| Field | Meaning | Scoring use |
|---|---|---|
| `ForwardPe` | Forward P/E ratio | Valuation leaf in `QualityPillar` |
| `ForwardPs` | Forward P/S ratio | Valuation — especially relevant for growth stocks |
| `Rsi14` | 14-day RSI | Momentum confirmation (overbought/oversold filter) |
| `Beta` | Price volatility vs S&P 500 | Risk modifier |
| `MarketCap` | Market capitalisation (USD) | Size filter for liquidity gate |

---

## `StockAnalysisData` — the combined scoring input

`StockAnalysisData` aggregates the latest snapshot from every source for one stock:

| Property | Source entity | Notes |
|---|---|---|
| `Stock` | `Stock` | Identity, exchange, sector/industry |
| `LatestTipRanks` | `TipRanksRating` | Most recent TipRanks snapshot |
| `LatestZacks` | `ZacksRating` | Most recent Zacks snapshot |
| `LatestPrice` | `StockPrice` | Most recent OHLCV row |
| `LatestFmp` | `FmpRating` | Most recent FMP snapshot (if available) |
| `LatestYahoo` | `YahooRating` | Most recent Yahoo snapshot (deprecated in scoring) |
| `LatestFinviz` | `FinvizRating` | Most recent Finviz snapshot |
| `LatestFinraShortInterest` | `FinraShortInterest` | Most recent FINRA bi-weekly snapshot |
| `EdgarFundamentals` | `EdgarFundamental[]` | All EDGAR facts for this stock |
| `EarningsHistory` | `TipRanksEarningsRecord[]` | Quarterly EPS actuals |
| `InsiderTransactions` | `StockTransaction[]` | Individual insider buy/sell events |
| `AnalystRatings` | `TipRanksAnalystRating[]` | Per-analyst rating events |
| `RsRating` | Computed (in-process) | Percentile rank 0–100 based on 12-month price return |
| `ScoreVelocity` | Computed (in-process) | Score delta over `ScoreVelocityWindowDays` |

### Source priority for `currentPrice`
```csharp
var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
```
`StockPrice` (from Zacks/TipRanks price sync) is preferred; fall back to Zacks last quote.

### Source priority for `RawPriceTarget`
`BestPriceTarget` (top analysts only) → `AllPriceTarget` → null. Computed inside `ComputeMeta`.

---

## Staleness rules

`StalenessDays` (default: 10) in `StockAnalysisOptions` controls how old provider data can be before a stock is excluded from scoring.

- If `LatestTipRanks?.Date < stalenessCutoff` → stock has no usable TipRanks data → `TipRanksDataDate` is null → excluded from ranked list display.
- EDGAR staleness is checked separately per concept — freshness = any row with `Date >= today - 7`.

---

## Common mistakes

- Using `AllUpsidePercent` directly as a percentage — it is a **fraction**. Multiply by 100 for display.
- Forgetting `ZacksRank` is inverted — rank 1 is best, rank 5 is worst.
- Reading `ShortInterestPercent` as a `double` without casting from `decimal` first.
- Scoring `SmartScore` on a 0–100 scale without normalising from 1–10 first.
- Using `LatestYahoo` as a scoring input — it is deprecated; use EDGAR / Zacks / TipRanks instead.
