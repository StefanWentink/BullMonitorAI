# TipRanks API Catalog — BullMonitor Reference

> **Generated from:** live payload.json files captured for **BMY** and **GME** (Apr 2026).
> **Auth note:** All `payload.json` endpoints are public Next.js static files — **no cookie required**.
> Cookie is required only for the legacy `getData`, `GetQuotes`, and `GetoptionsQuotes` endpoints.

---

## URL Pattern

```
https://www.tipranks.com/stocks/{SYMBOL_UPPERCASE}/{TAB}/payload.json
```

Symbol **must be UPPERCASE** — lowercase returns 404.

---

## Endpoint Catalog

### 1 · stock-forecast

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.ratings[]` | array | Individual analyst rating events | ✅ TipRanksAnalystRating — PT, action, date |
| `models.ratings[].priceTarget.value` | decimal | New analyst price target | ✅ |
| `models.ratings[].oldPriceTarget.value` | decimal? | Previous PT (for revision delta) | ✅ ComputePtRevisionScore |
| `models.ratings[].action` | string | `reiterated`, `upgraded`, `downgraded`, `initiated` | ✅ |
| `models.ratings[].expert.success` | double | Analyst success rate 0–1 | ✅ AnalystSuccessRate |
| `models.stocks[].analystRatings.all.consensus` | object | Buy/Hold/Sell counts + label | ✅ TipRanksRating |
| `models.stocks[].analystRatings.all.priceTarget.upside` | double fraction | Upside (0.589 = 58.9 %) | ✅ AnalystUpsidePercent |
| `models.stocks_extra[0].analysts.consensus.month.all[]` | array (173 entries) | Monthly B/H/S counts — all analysts, back to 2009 | ✅ TipRanksConsensusSnapshot (IsTopAnalysts=false) |
| `models.stocks_extra[0].analysts.consensus.month.best[]` | array (53 entries) | Same — top-analyst-only view | ✅ TipRanksConsensusSnapshot (IsTopAnalysts=true) |
| `models.stocks_extra[0].analysts.priceTarget.all[]` | array | Monthly consensus PT history | ⬜ Not yet stored |
| `models.stocks_extra[0].analysts.priceTarget.best[]` | array | Monthly PT history — top analysts | ⬜ Not yet stored |

---

### 2 · stock-news

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[].newsSentiment.score` | double 0–1 | News sentiment score | ✅ NewsSentimentScore |
| `models.stocks[].newsSentiment.label` | string | `bullish`, `neutral`, `bearish` | ✅ NewsSentimentLabel |
| `models.stocks[].newsSentiment.buzz` | double | Relative news volume/buzz | ✅ NewsBuzzRatio |
| `models.stocks[].newsSentiment.positiveRatio` | double fraction | Fraction of positive articles | ⬜ Not stored |
| `models.stocks[].newsSentiment.negativeRatio` | double fraction | Fraction of negative articles | ⬜ Not stored |
| `models.stocks[].bloggerSentiment.rating` | string | `bullish`, `neutral`, `bearish` | ✅ BloggerSignal |
| `models.stocks[].bloggerSentiment.bullishCount` | int | Positive blogger opinions | ✅ BloggerPositiveCount |
| `models.stocks[].bloggerSentiment.bearishCount` | int | Negative blogger opinions | ✅ BloggerNegativeCount |
| `models.stocks[].bloggerSentiment.ratio` | double fraction | Positive ratio 0–1 | ✅ BloggerRatioPositive |

---

### 3 · stock-aianalyst

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[0].report.score` | int 0–100 | TipRanks AI composite score | ✅ AiScore |
| `models.stocks[0].report.rating.position` | string | `buy`, `hold`, `sell` | ✅ AiRating |
| `models.stocks[0].report.scoreBreakdown.financialPerformance` | {weight, score} | AI financial sub-score (wt=0.45) | ✅ AiFinancialScore |
| `models.stocks[0].report.scoreBreakdown.technicalAnalysis` | {weight, score} | AI technical sub-score (wt=0.25) | ✅ AiTechnicalScore |
| `models.stocks[0].report.scoreBreakdown.valuation` | {weight, score} | AI valuation sub-score (wt=0.15) | ✅ AiValuationScore |
| `models.stocks[0].report.scoreBreakdown.earningsCall` | {weight, score} | AI earnings call sub-score (wt=0.15) | ✅ AiEarningsCallScore |
| `models.stocks[0].report.summary` | string | AI narrative text | ⬜ Not stored |
| `models.stocks[0].fundamentals.beta` | double | Beta vs S&P 500 | ✅ Entity field Beta — **unused in scoring** |
| `models.stocks[0].fundamentals.pe` | double | P/E ratio | ✅ Pe |
| `models.stocks[0].fundamentals.pegRatio` | double | PEG ratio | ✅ PegRatio |
| `models.stocks[0].fundamentals.priceToBook` | double | P/B ratio | ✅ PriceToBook |
| `models.stocks[0].fundamentals.priceToSales` | double | P/S ratio | ✅ PriceToSales |
| `models.stocks[0].fundamentals.returnOnEquity` | double fraction | ROE (0.967 = 96.7 %) | ✅ ReturnOnEquity |
| `models.stocks[0].fundamentals.epsGrowth` | double fraction | Forward EPS growth YoY | ✅ Entity field EpsGrowth — **unused in scoring** |
| `models.stocks[0].fundamentals.epsTtm` | double | Trailing 12M EPS ($) | ✅ EpsTtm |
| `models.stocks[0].fundamentals.payoutRatio` | double fraction | Dividend payout ratio (0.679 = 67.9 %) | ✅ Entity field PayoutRatio — **unused in scoring** |
| `models.stocks[0].fundamentals.yieldForward` | double fraction | Forward dividend yield (0.0288 = 2.88 %) | ✅ Entity field YieldForward — **unused in scoring** |
| `models.stocks[0].fundamentals.priceFreeCashFlowRatio` | double | Price / FCF ratio | ✅ Entity field PriceFreeCashFlowRatio — **unused in scoring** |
| `models.stocks[0].fundamentals.enterpriseValue` | long | Enterprise value ($) | ✅ Entity field EnterpriseValue — not used |
| `models.stocks[0].fundamentals.revenueGrowth` | double fraction | Revenue growth YoY | ✅ RevenueGrowth |

---

### 4 · stock-statistics

Primary source for financial ratios and the AI report (same model as stock-aianalyst).

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[0].financial.ttm.ratios.grossProfitMargin` | double fraction | Gross margin (0.705 = 70.5 %) | ✅ Entity field StatGrossMargin — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.operatingProfitMargin` | double fraction | Operating margin (0.280 = 28.0 %) | ✅ Entity field StatOperatingMargin — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.ebitMargin` | double fraction | EBIT margin (0.368 = 36.8 %) | ⬜ Not stored |
| `models.stocks[0].financial.ttm.ratios.ebitdaMargin` | double fraction | EBITDA margin (0.508 = 50.8 %) | ⬜ Not stored |
| `models.stocks[0].financial.ttm.ratios.netProfitMargin` | double fraction | Net margin (0.210 = 21.0 %) | ✅ Entity field StatNetMargin — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.returnOnAssets` | double fraction | ROA (0.085 = 8.5 %) | ✅ Entity field StatReturnOnAssets — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.returnOnEquity` | double fraction | ROE TTM | ✅ ReturnOnEquity (redundant with aianalyst path) |
| `models.stocks[0].financial.ttm.ratios.returnOnInvestedCapital` | double fraction | ROIC (0.127 = 12.7 %) | ⬜ Not stored — **high-value signal** |
| `models.stocks[0].financial.ttm.ratios.debtToEquityRatio` | double | D/E ratio | ✅ Entity field StatDebtToEquity — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.currentRatio` | double | Current ratio | ✅ Entity field StatCurrentRatio — **unused in scoring** |
| `models.stocks[0].financial.ttm.ratios.receivablesTurnover` | double | Receivables turnover | ⬜ Not stored |
| `models.stocks[0].financial.ttm.ratios.inventoryTurnover` | double | Inventory turnover | ⬜ Not stored |
| `models.stocks[0].financial.ttm.ratios.cashConversionCycle` | double | Cash conversion cycle (days) | ⬜ Not stored |
| `models.stocks[0].technical.momentum.twelveMonths` | double fraction | 12M momentum (0.275 = +27.5 %) | ✅ TechnicalMomentum12M |
| `models.stocks[0].technical.sma.21 / .50 / .200` | double | Simple moving averages ($) | ✅ TechnicalSma21/50/200 |
| `models.stocks[0].technical.signals.sma` | string | `positive` / `negative` | ⬜ Not stored |
| `models.stocks[0].shortSelling` | object? | Short interest data | ⚠️ Always null — TipRanks does not publish short interest |

---

### 5 · stock-technical-analysis

Richest technical endpoint: 11 oscillators + 12 moving averages each with Buy/Sell/Neutral signals.

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `.day.indicators.rsI_14` | {indicator, score} | RSI 14-day (BMY=51.3, neutral) | ✅ Entity field TechnicalRsi14 — **unused in scoring** |
| `.day.indicators.macD_12_26` | {indicator, score} | MACD line value | ✅ Entity field TechnicalMacdLine — **unused in scoring** |
| `.day.indicators.adX_14` | {indicator, score} | ADX trend strength | ⬜ Not stored |
| `.day.indicators.bullBearPower_13` | {indicator, score} | Bull/Bear power oscillator | ⬜ Not stored |
| `.day.indicators.ccI_14` | {indicator, score} | Commodity Channel Index | ⬜ Not stored |
| `.day.indicators.stocH_9_6` | {indicator, score} | Stochastic oscillator | ⬜ Not stored |
| `.day.indicators.stochrsI_14` | {indicator, score} | Stochastic RSI | ⬜ Not stored |
| `.day.indicators.ultimateOscillator` | {indicator, score} | Ultimate Oscillator | ⬜ Not stored |
| `.day.indicators.williamsR` | {indicator, score} | Williams %R | ⬜ Not stored |
| `.day.indicators.roc` | {indicator, score} | Rate of Change | ⬜ Not stored |
| `.day.indicators.atR_14` | {score} | ATR — volatility magnitude, no direction | ⬜ Not stored — useful for position sizing |
| `.day.movingAverages.mA5/10/20/50/100/200` | {exponential:{indicator,score}, simple:{indicator,score}} | EMA + SMA for 6 periods | ⬜ Only SMA-21/50/200 used; EMAs not stored |
| `.day.scores.summary` | {buy, neutral, sell, scoreScale} | Aggregate vote across all 22 indicators — BMY: buy=16, neutral=4, sell=2 | ⬜ **Not stored — high-value replacement for TechnicalScore** |
| `.day.scores.movingAverages` | {buy, neutral, sell} | MA-only vote (BMY: buy=11, sell=1) | ⬜ Not stored |
| `.day.scores.oscillators` | {buy, neutral, sell} | Oscillator-only vote (BMY: buy=5, sell=1) | ⬜ Not stored |

Path prefix for all rows above: `models.stocks_extra[0].technical.day`

---

### 6 · stock-insider-trading

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.ratings[]` | array (42 BMY) | Individual insider transaction events | ✅ TipRanksInsiderTransaction |
| `models.ratings[].action` | string | `informativeBuy`, `uninformativeSell`, `uninformativeBuy`, `informativeSell` | ✅ stored — **filtering by informative not applied in scoring** |
| `models.ratings[].holding.shares` | int | Share count transacted | ✅ SharesAmount |
| `models.ratings[].holding.estimatedSharesValue` | double | Dollar value | ✅ TransactionValueUsd |
| `models.ratings[].holding.description` | string | `buy`, `autoSell`, `disposal`, `gift` | ⬜ Not stored |
| `models.ratings[].date` | ISO string | Transaction date | ✅ TransactionDate |
| `models.stocks_extra[0].insiders.transactions` | array | Aggregated insider flow totals | ⬜ Not stored |
| `models.stocks[0].insiderActivity` (forecast/stats tabs) | object | Aggregate buy/sell counts last 3M | ✅ InsiderBuyCount3M, InsiderSellCount3M |

KEY GAP: `action=informativeBuy` means open-market purchase — strongest insider signal.
`uninformativeSell` / `autoSell` are tax-plan sales and option exercises — noise, not signal.
Scoring currently treats all transactions equally.

---

### 7 · stock-hedge-funds

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[0].hedgeFundActivity.signal` | double 0–1 | Composite HF accumulation signal (BMY=0.81, GME=0.70) | ✅ TipRanksHedgeFundActivity.Signal |
| `models.stocks[0].hedgeFundActivity.sentiment` | string | `veryPositive`, `positive`, `neutral`, `negative`, `veryNegative` | ✅ Sentiment |
| `models.stocks[0].hedgeFundActivity.trend` | int | Net shares change last quarter (BMY: +4,025,362) | ✅ SharesChange |
| `models.stocks_extra[0].hedgeFunds.fund` | array | Top HF positions: name, shares, value, holding fraction | ⬜ Not stored |
| `models.stocks_extra[0].hedgeFunds.insider` | array | Combined HF + insider list | ⬜ Not stored |

---

### 8 · stock-investors

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[0].investorActivity.all.score` | double 0–1 | Portfolio-flow composite | ✅ InvestorScore |
| `models.stocks[0].investorActivity.all.sentiment` | string | veryPositive ... veryNegative | ✅ InvestorSentiment |
| `models.stocks[0].investorActivity.all.holding` | int | Number of portfolios holding | ✅ InvestorHolding |
| `models.stocks[0].investorActivity.all.change.days7` | double fraction | 7-day position change | ✅ InvestorChange7Days |
| `models.stocks[0].investorActivity.all.change.days30` | double fraction | 30-day position change | ✅ InvestorChange30Days |

---

### 9 · stock-options-activity

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks_extra[0].options.activities.data[]` | array | Unusual options flow: OCC ticker, strike, type, lastTrade, change | ✅ OptionsFlow |
| `models.stocks_extra[0].options.list.data[]` | array | All active contracts with call/put breakdown | ✅ read; call/put ratio derivable |
| `models.stocks_extra[0].options.byEarningDate.data[]` | array | Options around next earnings date | ⬜ Not decomposed |
| `models.stocks_extra[0].options.dates[]` | array | Expiry dates with frequency (weekly/monthly) | ⬜ Not stored |

---

### 10 · stock-earnings-calendar

| Path | Type | Description | BullMonitor usage |
|---|---|---|---|
| `models.stocks[0].earning.reportedEPS` | double? | Most recently reported EPS | ✅ TipRanksEarningsRecord |
| `models.stocks[0].earning.highEstimateEps / lowEstimateEps` | double | Analyst EPS estimate range | ✅ stored |
| `models.stocks[0].earning.salesEstimate / salesHighEstimate / salesLowEstimate` | double | Revenue estimate range | ✅ stored |
| `models.stocks[0].earning.revenue.totalRevenue` | double | Actual revenue reported | ✅ stored |
| `models.stocks[0].earning.reported` | ISO date | Report date | ✅ stored |
| `models.stocks[0].earning.reportOnTimeOfDay` | string | `PreMarket`, `AfterHours` | ⬜ Not stored |
| `models.stocks[0].nextEarning.reported` | ISO date | Expected next earnings date | ✅ NextEarningsDate |
| `models.stocks[0].nextEarning.reportOnTimeOfDay` | string | Pre/AfterHours indicator | ⬜ Not stored |

---

### 11 · stock-ownership / stock-financials / stock-historical-prices / stock-dividends

See these endpoints for detail that is not currently stored. The most important missing fields from stock-ownership are the top-holder name/shares/value arrays. stock-financials provides full quarterly P&L when needed. stock-historical-prices can replace Yahoo Finance; field names must be verified from the captured JSON (check `tipranks_stock-historical-prices.json`).

---

### 12 · Legacy Endpoints (cookie required)

| Endpoint | Auth | Description | BullMonitor usage |
|---|---|---|---|
| `marketsv3.tipranks.com/api/quotes/GetQuotes` | Cookie | Real-time quote | ⬜ Not used |
| `marketsv3.tipranks.com/api/quotes/GetoptionsQuotes` | Cookie | Real-time options quotes (OCC format) | ⬜ Not used |
| `www.tipranks.com/api/stocks/getData/` | Cookie | Legacy endpoint — shortSelling object present but null for all stocks tested | ⬜ Not used |

---

## Field Units Reference

All TipRanks fraction fields must be multiplied by 100 before display with a % suffix.

| Field | Raw example | Display |
|---|---|---|
| AnalystUpsidePercent | 0.589 | 58.9 % |
| ReturnOnEquity | 0.967 | 96.7 % |
| RevenueGrowth | 0.106 | 10.6 % |
| EpsGrowth | 0.881 | 88.1 % |
| TechnicalMomentum12M | 0.275 | 27.5 % |
| InvestorChange7Days | -0.0145 | -1.5 % |
| InvestorChange30Days | -0.0185 | -1.9 % |
| BloggerRatioPositive | 0.72 | 72.0 % |
| PayoutRatio | 0.679 | 67.9 % |
| YieldForward | 0.0288 | 2.88 % |
| StatNetMargin / StatGrossMargin / StatOperatingMargin | 0.210 | 21.0 % |
| SmartScore | 1–10 | raw |
| AiScore / TechnicalScore | 0–100 | raw |

---

## Confirmed Not Available from TipRanks

| Signal | Status |
|---|---|
| Short interest % of float | NOT AVAILABLE — shortSelling is null for every stock across every endpoint. Use FINRA FinraShortInterest. |
| Short ratio / days to cover | NOT AVAILABLE — same reason. Use FINRA DaysToCoverQuantity. |
| Options implied volatility rank | Raw IV is in option records but IV Rank requires historical IV baseline not provided. |
| Full EPS history > 8 quarters | Only most recent quarters are returned by stock-earnings-calendar. |
