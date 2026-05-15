# Epic: Scoring Engine v2 — Signal Strength × Signal Momentum

## Philosophy

Every piece of data we have tells us two things:
1. **Where does the stock stand right now?** (Current Signal)
2. **How is that signal changing?** (Signal Momentum)

A "Strong Buy" consensus is valuable. A stock that moved from Sell → Hold → Buy in 3 weeks is *also* valuable — and they're different information. A stock at "Strong Buy" for 2 years with no movement is less interesting than one that just arrived there.

The scoring engine separates these into distinct pillars, so the decision matrix falls out directly:

| Current Signal | Signal Momentum | Interpretation |
|---|---|---|
| High | High | Already good AND improving → strong conviction |
| Low | High | Not great yet but rapidly improving → early catch |
| High | Low | Good but stalling/declining → caution, potential exit |
| Low | Low | Bad and getting worse → avoid |

---

## Investment Thesis (Horizon: 2–12 weeks)

> Find stocks that will do **extremely well** in the next 2–12 weeks.

This means we prioritize:
- **Inflection signals** — things that just changed or are accelerating
- **Conviction clustering** — multiple independent signals aligning in the same direction at the same time
- **Institutional confirmation** — smart money acting (not just talking)
- **Sector tailwinds** — great stock in a leading sector > great stock in a lagging sector

Slower data (quarterly fundamentals) still matters — it tells us *what kind of company* this is (profitable, growing, stable revenue) which determines whether fast signals are trustworthy or noise.

---

## Architecture: 4 Pillars + Conviction Gate

| # | Pillar | Question it answers | Time sensitivity |
|---|--------|---|---|
| 1 | **Foundation** | Is this a healthy, real company worth owning? | Quarters |
| 2 | **Current Signal** | Right now, across all signals, how attractive is this stock? | Point-in-time |
| 3 | **Signal Momentum** | Across all signals, is this stock becoming MORE or LESS attractive? | Days–weeks |
| 4 | **Relative Positioning** | Is the context favorable? Is this stock better than peers in a strong sector? | Days–weeks |
| — | **Conviction Gate** | Are signals aligned, and are risks low enough to act? | Derived from all pillars |

### Design principles
- Pillars 2 and 3 share most subpillars (same data, different measurement — static vs trajectory)
- Each pillar answers an independent question with its own data
- The Conviction Gate is NOT a scored pillar — it's the aggregation/gating logic that boosts, dampens, or caps the final score
- Leaves are intentionally redundant where multiple variants exist — backtesting decides what stays

---

## Pillar 1: Foundation

> Is this a healthy, real company worth owning? Would I hold this through a pullback?

This pillar filters out garbage. A stock with explosive momentum signals but terrible fundamentals is a trap. Foundation doesn't need to be *high* for a buy signal, but it needs to be *above minimum threshold*.

### Subpillar 1.1: Earnings Power

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| EPS surprise consistency | % of last 4 quarters where EPS beat estimate | 0–1 |
| EPS surprise magnitude | Average (EpsActual − EpsEstimate) / abs(EpsEstimate) last 4Q | Curve to 0–1 |
| Revenue surprise consistency | % of last 4 quarters where revenue beat estimate | 0–1 |
| Revenue surprise magnitude | Average revenue beat % last 4Q | Curve to 0–1 |
| EPS growth YoY | Latest Q EPS / same Q prior year EPS | Curve to 0–1 |
| Revenue growth YoY | Latest Q revenue / same Q prior year | Curve to 0–1 |
| EPS growth acceleration | This Q YoY growth − prior Q YoY growth | Curve to 0–1 |

**Sources:** `TipRanksEarningsRecords`, `ZacksRating.EpsEstimate`

### Subpillar 1.2: Profitability

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Gross profit margin | Latest quarter GrossProfitMargin | Curve to 0–1 |
| Operating profit margin | Latest quarter OperatingProfitMargin | Curve to 0–1 |
| Net profit margin | Latest quarter NetProfitMargin | Curve to 0–1 |
| EBITDA margin | Latest quarter EbitdaMargin | Curve to 0–1 |
| Return on invested capital | Latest ROIC | Curve to 0–1 |
| Return on equity | Latest ROE | Curve to 0–1 |
| Free cash flow yield | Latest FCF yield | Curve to 0–1 |
| Income quality | Operating cash flow / net income | Curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`

### Subpillar 1.3: Revenue Stability & Diversification

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Revenue per share | Latest RevenuePerShare | Curve to 0–1 |
| Revenue per share growth | RevenuePerShare growth over 4 quarters | Curve to 0–1 |
| Segment count | Number of distinct KPI segments | Curve to 0–1 |
| Segment concentration | 1 − HHI (Herfindahl) of segment revenue shares | 0–1 |
| Top segment dependency | Revenue share of largest segment (inverse) | 0–1 |

**Sources:** `TipRanksQuarterlyRatios`, `TipRanksKpis`

### Subpillar 1.4: Balance Sheet Health

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Current ratio | CurrentRatio (>1.5 is healthy) | Curve to 0–1 |
| Quick ratio | QuickRatio | Curve to 0–1 |
| Debt-to-equity | DebtToEquityRatio (lower = healthier) | Inverse curve to 0–1 |
| Debt-to-assets | DebtToAssetsRatio (inverse) | Inverse curve to 0–1 |
| Interest coverage | InterestCoverageRatio (higher = safer) | Curve to 0–1 |
| Net debt / EBITDA | NetDebtToEbitda (lower = healthier) | Inverse curve to 0–1 |
| Cash conversion cycle | CashConversionCycle (lower = more efficient) | Inverse curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`

### Subpillar 1.5: Capital Efficiency

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Asset turnover | AssetTurnover | Curve to 0–1 |
| Receivables turnover | ReceivablesTurnover | Curve to 0–1 |
| Inventory turnover | InventoryTurnover | Curve to 0–1 |
| FCF / operating cash flow ratio | FreeCashFlowOperatingCashFlowRatio | Curve to 0–1 |
| Operating cash flow per share | OperatingCashFlowPerShare | Curve to 0–1 |
| R&D to revenue | ResearchAndDevelopmentToRevenue (context-dependent) | Curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`

### Subpillar 1.6: Shareholder Returns

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Dividend yield | Latest DividendYield | Curve to 0–1 |
| Dividend consistency | Has paid dividend in last 4+ quarters | 0 or 1 |
| Buyback activity | Has buyback value > 0 in last 4 quarters | 0–1 scaled by amount |
| Shareholder equity per share | ShareholdersEquityPerShare | Curve to 0–1 |
| Tangible book value per share | TangibleBookValuePerShare | Curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`, `TipRanksDividends`, `TipRanksBuybacks`

---

## Pillar 2: Current Signal

> Right now, looking at all available data, how attractive is this stock?

This is a point-in-time snapshot. It uses the LATEST value of every signal. A stock scores high here if analysts like it, insiders are buying, sentiment is positive, and scores are high — regardless of whether these signals are improving or declining.

### Subpillar 2.1: Analyst Consensus

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| All-analyst consensus rating | Latest ConsensusRating (all analysts) | Map to 0–1 |
| Top-analyst consensus rating | Latest ConsensusRating (IsTopAnalysts=true) | Map to 0–1 |
| Weighted consensus | (Buy×SuccessRate sum) / (Total×SuccessRate sum) from individual ratings | 0–1 |
| Strong buy ratio | StrongBuyCount / (Buy+Hold+Sell+StrongBuy+StrongSell) | 0–1 |
| Strong sell ratio (inverse risk) | StrongSellCount / total (inverse — high = bad) | Inverse 0–1 |
| Buy dominance | (Buy+StrongBuy) / total | 0–1 |
| Sell absence | 1 − (Sell+StrongSell) / total | 0–1 |

**Sources:** `TipRanksConsensusSnapshots` (latest row per IsTopAnalysts), `TipRanksAnalystRatings`

### Subpillar 2.2: Price Target

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Average price target upside | (AvgPriceTarget − CurrentPrice) / CurrentPrice | Curve to 0–1 |
| Top-analyst price target upside | Avg PT from top-ranked analysts − price / price | Curve to 0–1 |
| Highest price target upside | MaxPT − price / price | Curve to 0–1 |
| Price target coverage | Number of analysts with active PT / total covering analysts | 0–1 |
| Price target convergence | 1 − (StdDev of PTs / AvgPT). Low spread = high conviction | Curve to 0–1 |

**Sources:** `TipRanksAnalystRatings` (recent PTs), `TipRanksRating` (snapshot PT)

### Subpillar 2.3: Composite Scores

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| TipRanks SmartScore | SmartScore / 10 | 0–1 |
| TipRanks AI Score | AiScore / 10 | 0–1 |
| Zacks Rank | (6 − ZacksRank) / 5 (rank 1=best → 1.0, rank 5=worst → 0.0) | 0–1 |
| Zacks Value style score | Normalize A–F to 0–1 | 0–1 |
| Zacks Growth style score | Normalize A–F to 0–1 | 0–1 |
| Zacks Momentum style score | Normalize A–F to 0–1 | 0–1 |

**Sources:** `TipRanksRating`, `ZacksRating`

### Subpillar 2.4: Insider Position

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Net insider buy/sell ratio (3 months) | BuyCount / (BuyCount + SellCount) over last 3 monthly summaries | 0–1 |
| Informative insider buy ratio | InformativeBuyCount / (InformativeBuy + InformativeSell) | 0–1 |
| Insider buy dollar magnitude | BuyAmount / (BuyAmount + SellAmount) | 0–1 |
| Recent insider action | Any insider buy in last 30 days? (binary boost) | 0 or 1 |
| Insider consensus | % of distinct insiders who bought (vs sold) last 90 days | 0–1 |

**Sources:** `TipRanksInsiderMonthlySummaries`, `TipRanksInsiderTransactions`

### Subpillar 2.5: Institutional Positioning

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Hedge fund holder count | TotalHolders (normalized vs universe) | Curve to 0–1 |
| Hedge fund net accumulation | Latest HoldersChange > 0 ? scaled | Curve to 0–1 |
| Hedge fund shares change | SharesChange / TotalShares | Curve to 0–1 |
| Buyback support | Latest quarterly buyback value > 0 | 0–1 |

**Sources:** `TipRanksHedgeFundActivities`, `TipRanksBuybacks`

### Subpillar 2.6: News & Media Sentiment

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Media bullish ratio | BuyCount / (Buy + Neutral + Sell) latest period | 0–1 |
| Media bearish absence | 1 − SellCount / total | 0–1 |
| Media attention volume | Total articles (Buy+Neutral+Sell) vs 30-day average | Curve to 0–1 |
| Blogger bullish ratio | Bullish posts / total posts last 30 days | 0–1 |
| Blogger quality-weighted sentiment | Bullish posts × BloggerSuccessRate sum / total weighted posts | 0–1 |
| Blogger conviction | Average BloggerAvgReturn of bullish bloggers | Curve to 0–1 |

**Sources:** `TipRanksMediaCoverages`, `TipRanksBloggerPosts`

### Subpillar 2.7: Short Interest (Risk — inverse)

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Short float (inverse) | 1 − (ShortPercentOfFloat / cap). High short = risky | Inverse curve 0–1 |
| Days to cover (inverse) | 1 − DaysToCover / cap | Inverse curve 0–1 |
| Short volume ratio (inverse) | 1 − daily ShortVolumeRatio | Inverse 0–1 |

**Sources:** `FinraShortInterest`, `FinraShortVolumeDaily`, `FinvizSnapshots`

### Subpillar 2.8: Valuation Attractiveness

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| P/E attractiveness | Sector-relative P/E (lower vs peers = more attractive) | Curve to 0–1 |
| Forward P/E attractiveness | Lower forward P/E vs sector | Curve to 0–1 |
| PEG ratio | PEG < 1 = undervalued for growth | Inverse curve to 0–1 |
| Price-to-sales | Sector-relative (lower = cheaper) | Curve to 0–1 |
| Price-to-book | Sector-relative | Curve to 0–1 |
| Price-to-FCF | Sector-relative | Curve to 0–1 |
| EV/EBITDA | Sector-relative | Curve to 0–1 |
| Earnings yield | EarningsYield (higher = cheaper) | Curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`, `FinvizSnapshots`

### Subpillar 2.9: Technical Position

| Leaf | Formula / Source | Range |
|------|-----------------|-------|
| Price vs SMA20 | (Price − SMA20) / SMA20. Above = bullish | Curve to 0–1 |
| Price vs SMA50 | (Price − SMA50) / SMA50 | Curve to 0–1 |
| Price vs SMA200 | (Price − SMA200) / SMA200 | Curve to 0–1 |
| RSI position | RSI normalized (50–70 = healthy momentum) | Curve to 0–1 |
| 52-week range position | (Price − 52wLow) / (52wHigh − 52wLow) | 0–1 |
| Volume vs average | Recent volume / 50-day avg volume | Curve to 0–1 |

**Sources:** `FinvizSnapshots`, `StockPrices`

---

## Pillar 3: Signal Momentum

> Across all signals, is this stock becoming MORE or LESS attractive? Is the trend my friend?

This pillar uses the same subpillars as Pillar 2 but measures **change over time** rather than current state. Each leaf applies one or more momentum primitives (Delta, Velocity, Streak, Burst, Reversal).

### Momentum Primitives (shared toolkit)

| Primitive | Definition | Typical window |
|-----------|-----------|----------------|
| **Delta** | Value(now) − Value(N days ago) | 7d, 14d, 28d, 56d |
| **Velocity** | Delta / N days (normalized rate) | 7d, 14d, 28d |
| **Acceleration** | Velocity(now) − Velocity(prior period) | 14d vs prior 14d |
| **Streak** | Consecutive periods in same direction | Weekly snapshots |
| **Burst** | Events in window / historical average | 7d, 14d |
| **Reversal** | Direction changed within last N days | 14d, 28d |

### Subpillar 3.1: Consensus Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| All-analyst consensus delta 4w | ConsensusRating(now) − ConsensusRating(28d ago) | Curve to 0–1 |
| All-analyst consensus delta 8w | ConsensusRating(now) − ConsensusRating(56d ago) | Curve to 0–1 |
| Top-analyst consensus delta 4w | Same, IsTopAnalysts=true series | Curve to 0–1 |
| StrongBuy count trend | StrongBuyCount delta over 4w | Curve to 0–1 |
| Buy count trend | BuyCount delta over 4w | Curve to 0–1 |
| Sell count trend (inverse) | SellCount delta (decreasing sells = positive) | Inverse curve 0–1 |
| Consensus reversal | Was Sell/Hold 8w ago, now Buy or above | 0 or 1 boost |
| Consecutive improvement streak | Weeks of consecutive consensus improvement | Curve to 0–1 |

**Sources:** `TipRanksConsensusSnapshots` (time series)

### Subpillar 3.2: Price Target Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Average PT delta 4w | AvgPT(now) − AvgPT(28d ago) / price | Curve to 0–1 |
| Average PT delta 8w | Same, 56d window | Curve to 0–1 |
| PT revision count (recent) | Number of PT revisions in last 28d vs historical avg | Burst to 0–1 |
| PT revision direction | % of last 10 revisions that raised PT | 0–1 |
| PT convergence trend | Is PT spread narrowing over last 4w? | Curve to 0–1 |
| Highest PT movement | Max PT now vs max PT 4w ago | Curve to 0–1 |

**Sources:** `TipRanksAnalystRatings` (individual events over time)

### Subpillar 3.3: Composite Score Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| SmartScore delta 4w | SmartScore(now) − SmartScore(28d ago) | Curve to 0–1 |
| SmartScore delta 8w | Same, 56d | Curve to 0–1 |
| AiScore delta 4w | AiScore change | Curve to 0–1 |
| Zacks rank delta 4w | (6−Rank)(now) − (6−Rank)(28d ago) | Curve to 0–1 |
| Zacks rank improvement streak | Consecutive weeks of rank improvement | Curve to 0–1 |

**Sources:** `TipRanksRating` (historical snapshots), `ZacksRating` (historical snapshots)

### Subpillar 3.4: Analyst Action Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Net upgrades last 14d | (Upgrades − Downgrades) in last 14 days | Curve to 0–1 |
| Net upgrades last 28d | Same, 28d window | Curve to 0–1 |
| Upgrade acceleration | Upgrades last 14d vs prior 14d | Curve to 0–1 |
| Upgrade burst | Upgrades in 7d / avg upgrades per 7d over 90d | Curve to 0–1 |
| Initiation coverage burst | New analyst initiations in 14d | Curve to 0–1 |
| Quality-weighted actions | Upgrades × AnalystRank sum in last 28d | Curve to 0–1 |
| Action clustering | >2 upgrades within same 7-day window (binary boost) | 0 or 1 |

**Sources:** `TipRanksAnalystRatings` (event stream)

### Subpillar 3.5: Insider Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Monthly buy trend | BuyCount velocity over 3-month series | Curve to 0–1 |
| Monthly sell decline | SellCount decreasing over 3 months | Curve to 0–1 |
| Buy amount acceleration | BuyAmount this month vs 3-month avg | Curve to 0–1 |
| Informative buy burst | InformativeBuyCount this month vs 6-month avg | Curve to 0–1 |
| Insider activity reversal | Was net seller 3m ago, now net buyer | 0 or 1 boost |
| Multiple insiders buying | Distinct insider names buying in last 30d > 1 | Curve to 0–1 |
| Dollar conviction increase | BuyAmount / market cap trending up | Curve to 0–1 |

**Sources:** `TipRanksInsiderMonthlySummaries`, `TipRanksInsiderTransactions`

### Subpillar 3.6: Institutional Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Holder count velocity | HoldersChange direction over last 2–3 quarters | Curve to 0–1 |
| Consecutive accumulation | Quarters in a row where HoldersChange > 0 | Curve to 0–1 |
| Shares acceleration | SharesChange this Q vs prior Q | Curve to 0–1 |
| Buyback trend | Buyback value increasing over quarters | Curve to 0–1 |
| New institutional interest | HoldersChange > 0 AND was 0 or negative prior Q | 0 or 1 boost |

**Sources:** `TipRanksHedgeFundActivities`, `TipRanksBuybacks`

### Subpillar 3.7: Sentiment Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Media sentiment delta 2w | Bullish ratio now − bullish ratio 14d ago | Curve to 0–1 |
| Media sentiment delta 4w | Same, 28d | Curve to 0–1 |
| Media volume spike | This week's articles / 4-week avg articles | Curve to 0–1 |
| Blogger sentiment shift | Bullish % this month − prior month | Curve to 0–1 |
| Blogger new coverage | New unique bloggers covering in last 14d | Curve to 0–1 |
| Positive attention burst | Media + Blogger combined volume spike while bullish % high | Curve to 0–1 |
| Sentiment reversal | Was majority bearish 4w ago, now majority bullish | 0 or 1 boost |

**Sources:** `TipRanksMediaCoverages`, `TipRanksBloggerPosts`

### Subpillar 3.8: Short Interest Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Short interest decline | ShortPercentOfFloat decreasing (positive signal) | Curve to 0–1 |
| Short squeeze building | Short % high AND declining AND price rising | Curve to 0–1 |
| Daily short volume trend | ShortVolumeRatio declining over 2 weeks | Curve to 0–1 |
| Days-to-cover decline | DaysToCover decreasing | Curve to 0–1 |
| Short covering acceleration | Rate of short decline increasing | Curve to 0–1 |

**Sources:** `FinraShortInterest`, `FinraShortVolumeDaily`

### Subpillar 3.9: Fundamental Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| Margin expansion | Operating margin this Q > prior Q | Curve to 0–1 |
| Margin expansion streak | Consecutive quarters of margin improvement | Curve to 0–1 |
| ROIC improvement | ROIC this Q vs 4Q ago | Curve to 0–1 |
| Debt reduction | Debt-to-equity declining | Curve to 0–1 |
| FCF yield expansion | FCF yield this Q vs prior Q | Curve to 0–1 |
| Revenue growth acceleration | YoY growth this Q vs YoY growth prior Q | Curve to 0–1 |
| EPS growth acceleration | Same for EPS | Curve to 0–1 |

**Sources:** `TipRanksQuarterlyRatios`, `TipRanksEarningsRecords`

### Subpillar 3.10: Technical Momentum

| Leaf | Formula | Range |
|------|---------|-------|
| SMA20 crossover | Price crossed above SMA20 in last 5 days | 0 or 1 |
| SMA50 crossover | Price crossed above SMA50 in last 10 days | 0 or 1 |
| Golden cross proximity | SMA50 approaching SMA200 from below | Curve to 0–1 |
| RSI momentum | RSI rising from <40 (oversold recovery) | Curve to 0–1 |
| Volume surge | Volume last 5d / 50d avg > 1.5 | Curve to 0–1 |
| Price acceleration | 1-week return vs 4-week annualized return | Curve to 0–1 |
| New high proximity | Price within 5% of 52-week high | Curve to 0–1 |

**Sources:** `FinvizSnapshots`, `StockPrices`

---

## Pillar 4: Relative Positioning

> Even if this stock is good and improving, is the environment favorable? How does it compare to alternatives?

### Subpillar 4.1: Sector Strength

| Leaf | Formula | Range |
|------|---------|-------|
| Sector ETF vs SPY (4w) | Sector ETF 4-week return − SPY 4-week return | Curve to 0–1 |
| Sector ETF vs SPY (8w) | Same, 8-week | Curve to 0–1 |
| Sector ETF momentum | Sector ETF above its SMA20 and SMA50 | Curve to 0–1 |
| Sector ETF relative strength rank | This sector's RS rank among 11 sectors | 0–1 |
| Sector rotation direction | Is money flowing INTO this sector (improving RS)? | Curve to 0–1 |

**Sources:** `StockPrices` (SPY, XLK, XLF, XLV, XLY, XLP, XLE, XLB, XLI, XLU, XLRE, XLC)

### Subpillar 4.2: Stock vs Sector

| Leaf | Formula | Range |
|------|---------|-------|
| Stock vs sector ETF (4w) | Stock 4w return − Sector ETF 4w return | Curve to 0–1 |
| Stock vs sector ETF (8w) | Same, 8w | Curve to 0–1 |
| Stock vs sector ETF (12w) | Same, 12w | Curve to 0–1 |
| Relative strength vs sector | Stock RS rank within sector (percentile) | 0–1 |
| Outperformance consistency | Weeks out of last 8 where stock beat sector | 0–1 |

**Sources:** `StockPrices`, sector ETF prices

### Subpillar 4.3: Stock vs Market

| Leaf | Formula | Range |
|------|---------|-------|
| Stock vs SPY (4w) | Stock 4w return − SPY 4w return | Curve to 0–1 |
| Stock vs SPY (12w) | Same, 12w | Curve to 0–1 |
| RS Rating (universe-wide percentile) | Existing RS computation (percentile rank) | 0–1 |
| RS Rating improvement | RS percentile now vs 4w ago | Curve to 0–1 |
| Relative volume | Stock avg volume / sector avg volume (attention) | Curve to 0–1 |

**Sources:** `StockPrices`

### Subpillar 4.4: Peer Quality Rank

| Leaf | Formula | Range |
|------|---------|-------|
| Foundation rank in sector | This stock's Pillar 1 score percentile within sector | 0–1 |
| Current Signal rank in sector | This stock's Pillar 2 score percentile within sector | 0–1 |
| Signal Momentum rank in sector | This stock's Pillar 3 score percentile within sector | 0–1 |
| Combined rank in sector | This stock's overall score percentile within sector | 0–1 |
| Top-quartile in leading sector | Is Pillar 4.1 high AND Pillar 4.4 rank high? (binary boost) | 0 or 1 |

**Sources:** Derived from other pillar scores + sector grouping

---

## Conviction Gate (Aggregation Layer)

The Conviction Gate is NOT a scored pillar. It's the final aggregation logic that reads all 4 pillars and produces the final actionable score. It has three functions:

### 1. Minimum Threshold (Foundation Gate)

If Pillar 1 (Foundation) is below a configurable minimum (e.g., 0.25), cap the final score regardless of how good Pillars 2–4 look. Don't recommend garbage companies riding hype.

### 2. Confluence Boost

When multiple independent subpillars across Pillars 2 and 3 are all signaling positive simultaneously:

| Signals aligned | Modifier |
|----------------|----------|
| 3–4 subpillars above threshold | No modifier (normal) |
| 5–6 subpillars above threshold | +10% boost |
| 7–8 subpillars above threshold | +20% boost |
| 9+ subpillars above threshold | +30% boost |

Confluence means: analyst upgrades + insider buying + positive media + improving fundamentals firing in the same 2-week window. This is the "stars aligning" signal.

### 3. Risk Dampening

Certain leaves act as risk flags. When active, they dampen the final score:

| Risk signal | Dampening |
|-------------|-----------|
| Short interest > 20% of float AND rising | −15% |
| Consecutive insider selling (3+ months) | −10% |
| Debt-to-equity > 3.0 AND rising | −10% |
| Earnings miss last 2 consecutive quarters | −10% |
| SmartScore ≤ 3 AND declining | −10% |
| Multiple analyst downgrades in 14d | −15% |

Multiple risk flags stack (additively, with a cap at −40%).

### 4. Conflict Detection

When Pillar 2 and Pillar 3 strongly disagree (high current but declining momentum, or low current but improving), flag for manual review rather than auto-score. These are the "caution" and "early catch" quadrants where human judgment matters most.

---

## Intentional Redundancy Strategy

Some leaves are deliberately similar:
- All-analyst consensus vs top-analyst consensus vs weighted consensus
- SmartScore vs AiScore vs Zacks Rank
- Multiple time windows (4w/8w/12w) for the same delta

This is intentional:
1. **Phase 1:** Include all variants with equal weight within their subpillar
2. **Phase 2:** Run backtesting per leaf — correlate with 4w/8w/12w forward returns
3. **Phase 3:** Prune or reweight leaves based on predictive power
4. **Phase 4:** Monitor for regime changes

---

## Backlog

| Step | Title | Status | Deliverable |
|------|-------|--------|-------------|
| E-0 | Epic design & data inventory | ✅ | `EPIC.md` |
| E-0b | Complete leaf specification | ✅ | `LEAF-SPECIFICATION.md` — 281 leaves, 32 subpillars, full formulas |
| E-1 | Current engine audit | ✅ | `E1-CURRENT-ENGINE-AUDIT.md` — dimension→pillar mapping |
| E-1b | Gap analysis: old engine signals | ✅ | `E1b-GAP-ANALYSIS.md` — 10 signals added to v2 spec |
| S-0 | Fix Options Activity sync | ✅ | Upsert semantics (was watermark-blocked at 1 row/stock) |
| E-2 | Scoring primitives & curves | ✅ | `ScoringPrimitives.cs` — shared math (OLS, Sigmoid, Delta, Velocity, Streak, Burst, Percentile) |
| E-3 | V2 engine skeleton + Foundation pillar | ✅ | `ScoringEngineV2.cs` with DI, Pillar 1 (53 leaves) |
| E-4 | Current Signal pillar | ✅ | Pillar 2 (11 subpillars, ~65 leaves) |
| E-5 | Signal Momentum pillar | ✅ | Pillar 3 (11 subpillars, ~40 leaves) |
| E-6 | Relative Positioning pillar | ✅ | Pillar 4 (4 subpillars, ~20 leaves) |
| E-7 | Conviction Gate | ✅ | Gates 0–5: foundation floor, confluence, risk dampening, coherence, earnings proximity, PT purity |
| E-8 | Wire v2 adapter + remove old engines | ✅ | Adapter calls ScoringEngineV2; FactorRingEngine+FourPillarEngine marked obsolete; data query populates all 7 new collections; StockScoringEngine retained for utility methods |
| E-9 | Frontend adaptation | 🔲 | Update Angular components for new pillar names/structure |
| E-10 | Backtesting framework | 🔲 | Per-leaf correlation with forward returns |
| E-11 | Leaf pruning | 🔲 | Remove/reweight based on backtesting results |

### Decisions
- **Hard cutover** — no parallel running of old + new engines
- **DI-based** — v2 engine is injectable (not static) for ML integration (Phase 5)
- **All 281 leaves** implemented first; backtesting prunes later
- **Frontend breaks expected** during E-8; fixed in E-9

---

## Open Questions

1. **Options activity:** ✅ RESOLVED — Included as Subpillar 2.5b (Current) and 3.7b (Momentum). Sync fixed to upsert semantics (S-0).

2. **Drug pipeline (pharma only):** Sector-specific modifier? Binary boost when catalysts approaching? Or skip entirely?

3. **Zacks EPS forward estimates:** Use as forward-looking leaf in Pillar 1 (expected earnings power) or Pillar 2 (current attractiveness based on expected growth)?

4. **Weight defaults:** Equal weight across subpillars initially? Or pre-weight based on thesis (momentum subpillars heavier in Pillar 3)?

5. **Pillar blend:** What's the default weight across the 4 pillars? Suggestion: Foundation 15% / Current Signal 25% / Signal Momentum 35% / Relative Positioning 25%?

---

## Decision Log

| Date | Decision | Rationale |
|------|----------|-----------|
| 2025-05-14 | Split into Current Signal vs Signal Momentum as separate pillars (not sub-dimensions) | Directly maps to decision axes: "is it good" vs "is it getting better" |
| 2025-05-14 | Pillars 2 and 3 share subpillars but measure different things | Same data, different question. Not duplication — it's the same instrument read two ways |
| 2025-05-14 | Timing Confluence is aggregation logic, not a pillar | It has no independent data — it reads other pillars. Circular dependency if made a pillar |
| 2025-05-14 | Relative Positioning as Pillar 4 | Answers genuinely independent question with independent data (sector ETFs, peer comparison) |
| 2025-05-14 | Conviction Gate as non-pillar aggregation layer | Handles boosting, dampening, and gating without polluting pillar scores |
| 2025-05-14 | Intentional leaf redundancy — prune via backtesting only | Don't guess which variant is best before measuring |
| 2025-05-14 | Foundation as minimum threshold gate, not just a weighted pillar | Prevents high-scoring garbage stocks from reaching the top |
