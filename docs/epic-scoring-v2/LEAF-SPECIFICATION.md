# Scoring Engine v2 — Complete Leaf Specification

> This document defines every leaf in the scoring engine with exact data sources, computation formulas,
> and normalization. It serves as both implementation spec and test documentation.
>
> **Conventions:**
> - All leaves output a value in range `[0.0, 1.0]`
> - `Curve(x, min, max)` = linear normalization clamped: `clamp((x - min) / (max - min), 0, 1)`
> - `Sigmoid(x, midpoint, steepness)` = `1 / (1 + exp(-steepness * (x - midpoint)))`
> - `InverseCurve(x, min, max)` = `1 - Curve(x, min, max)` (lower value = higher score)
> - `Percentile(x, universe)` = rank of x within universe / count (0–1)
> - `?? 0` means: if data unavailable, score is null (not zero). Null leaves are excluded from aggregation.
> - **Period notation:** `4w` = 28 calendar days, `8w` = 56d, `12w` = 84d, `1Q` = most recent quarter

---

## Pillar 1: Foundation

**Purpose:** Is this a healthy, real company worth owning?  
**Minimum threshold:** If Pillar 1 score < 0.25, cap final score at 0.50 regardless of other pillars.  
**Weight in final blend:** 15%

---

### Subpillar 1.1: Earnings Power

**Source tables:** `TipRanksEarningsRecords`, `ZacksRating`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 1.1.1 | EPS beat rate (4Q) | Count of last 4Q where EpsActual > EpsEstimate / 4 | Direct (0, 0.25, 0.5, 0.75, 1.0) | Null if <2 quarters available |
| 1.1.2 | EPS beat rate (8Q) | Same over last 8 quarters | Direct (0–1) | More stable, longer lookback |
| 1.1.3 | EPS surprise magnitude (4Q avg) | Avg of (EpsActual − EpsEstimate) / abs(EpsEstimate) over last 4Q | Sigmoid(x, 0.05, 20) | Centered at 5% beat |
| 1.1.4 | Revenue beat rate (4Q) | Count of last 4Q where RevenueActual > RevenueEstimate / 4 | Direct | |
| 1.1.5 | Revenue beat rate (8Q) | Same over 8Q | Direct | |
| 1.1.6 | Revenue surprise magnitude (4Q avg) | Avg of (RevActual − RevEstimate) / abs(RevEstimate) over 4Q | Sigmoid(x, 0.03, 30) | Revenue surprises are smaller |
| 1.1.7 | EPS growth YoY (latest Q) | EpsActual(latest Q) / EpsActual(same Q, prior year) − 1 | Sigmoid(x, 0.15, 5) | 15% growth = midpoint |
| 1.1.8 | EPS growth YoY (prior Q) | Same for the quarter before latest | Sigmoid(x, 0.15, 5) | Confirms pattern |
| 1.1.9 | Revenue growth YoY (latest Q) | RevenueActual latest / same Q prior year − 1 | Sigmoid(x, 0.10, 5) | 10% growth = midpoint |
| 1.1.10 | EPS growth acceleration | YoY growth(latest Q) − YoY growth(prior Q) | Sigmoid(x, 0.0, 10) | Positive = accelerating |
| 1.1.11 | Revenue growth acceleration | Same for revenue | Sigmoid(x, 0.0, 10) | |
| 1.1.12 | Zacks forward EPS growth (5Y) | ZacksRating.EpsGrowthNext5Y | Sigmoid(x, 10, 0.2) | 10% annual = midpoint |
| 1.1.13 | EPS estimate confidence | 1 − clamp(StdDev(analyst EPS estimates) / Avg(estimates), 0, 0.4) | Direct (0–1) | Tight clustering = high confidence; wide dispersion = unreliable consensus. Multiplier on beat-rate leaves. |
| 1.1.14 | EPS surprise acceleration | OLS slope of EPS surprise % over last 6 reported quarters | Sigmoid(x, 0.0, 15) | Positive = analysts are being beaten by increasing margins — estimate reset cycle in progress |
| 1.1.15 | Revenue surprise acceleration | OLS slope of revenue surprise % over last 6 quarters | Sigmoid(x, 0.0, 15) | Same concept for revenue |

---

### Subpillar 1.2: Profitability

**Source tables:** `TipRanksQuarterlyRatios` (latest quarter)

| # | Leaf | Column | Normalization | Notes |
|---|------|--------|---------------|-------|
| 1.2.1 | Gross profit margin | GrossProfitMargin | Sigmoid(x, 0.40, 5) | 40% = midpoint |
| 1.2.2 | Operating profit margin | OperatingProfitMargin | Sigmoid(x, 0.15, 8) | 15% = midpoint |
| 1.2.3 | Net profit margin | NetProfitMargin | Sigmoid(x, 0.10, 8) | 10% = midpoint |
| 1.2.4 | EBITDA margin | EbitdaMargin | Sigmoid(x, 0.20, 6) | 20% = midpoint |
| 1.2.5 | EBIT margin | EbitMargin | Sigmoid(x, 0.12, 8) | |
| 1.2.6 | Return on equity | ReturnOnEquity | Sigmoid(x, 0.15, 6) | 15% ROE = midpoint |
| 1.2.7 | Return on assets | ReturnOnAssets | Sigmoid(x, 0.08, 10) | |
| 1.2.8 | Return on invested capital | ReturnOnInvestedCapital | Sigmoid(x, 0.12, 6) | Key metric for capital allocators |
| 1.2.9 | Return on capital employed | ReturnOnCapitalEmployed | Sigmoid(x, 0.12, 6) | |
| 1.2.10 | Return on tangible assets | ReturnOnTangibleAssets | Sigmoid(x, 0.10, 6) | |
| 1.2.11 | Free cash flow yield | FreeCashFlowYield | Sigmoid(x, 0.05, 15) | 5% FCF yield = midpoint |
| 1.2.12 | Income quality | IncomeQuality | Sigmoid(x, 1.0, 3) | >1.0 = cash earnings exceed accrual |

---

### Subpillar 1.3: Revenue Stability & Diversification

**Source tables:** `TipRanksQuarterlyRatios`, `TipRanksKpis`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 1.3.1 | Revenue per share | Latest RevenuePerShare | Percentile(x, universe) | Relative to all scored stocks |
| 1.3.2 | Revenue per share growth (4Q) | RevenuePerShare(latest) / RevenuePerShare(4Q ago) − 1 | Sigmoid(x, 0.08, 8) | |
| 1.3.3 | Revenue per share growth (8Q) | Same, 8Q lookback | Sigmoid(x, 0.15, 4) | Longer trend |
| 1.3.4 | Segment count | Count distinct KpiGroup values for stock | Curve(x, 1, 6) | 1 segment = 0, 6+ = 1 |
| 1.3.5 | Segment concentration (HHI) | 1 − sum((segmentValue/total)²) | Direct (0–1) | Low HHI = diversified |
| 1.3.6 | Top segment dependency | 1 − (largest segment value / total revenue) | Direct (0–1) | Low dependency = good |
| 1.3.7 | Segment revenue consistency | Min quarterly growth across segments (all positive = stable) | Sigmoid(x, 0.0, 10) | Only for stocks with KPIs |

---

### Subpillar 1.4: Balance Sheet Health

**Source tables:** `TipRanksQuarterlyRatios` (latest quarter)

| # | Leaf | Column | Normalization | Notes |
|---|------|--------|---------------|-------|
| 1.4.1 | Current ratio | CurrentRatio | Sigmoid(x, 1.5, 3) | 1.5 = healthy midpoint |
| 1.4.2 | Quick ratio | QuickRatio | Sigmoid(x, 1.0, 4) | |
| 1.4.3 | Debt-to-equity (inverse) | DebtToEquityRatio | InverseSigmoid(x, 1.0, 2) | Lower = healthier |
| 1.4.4 | Debt-to-assets (inverse) | DebtToAssetsRatio | InverseSigmoid(x, 0.5, 4) | |
| 1.4.5 | Interest coverage | InterestCoverageRatio | Sigmoid(x, 5.0, 0.5) | 5x coverage = midpoint |
| 1.4.6 | Net debt / EBITDA (inverse) | NetDebtToEbitda | InverseSigmoid(x, 2.0, 1.5) | <2x = healthy |
| 1.4.7 | Cash conversion cycle (inverse) | CashConversionCycle | InverseSigmoid(x, 45, 0.03) | Lower = more efficient |

---

### Subpillar 1.5: Capital Efficiency

**Source tables:** `TipRanksQuarterlyRatios` (latest quarter)

| # | Leaf | Column | Normalization | Notes |
|---|------|--------|---------------|-------|
| 1.5.1 | Asset turnover | AssetTurnover | Sigmoid(x, 0.7, 3) | |
| 1.5.2 | Receivables turnover | ReceivablesTurnover | Sigmoid(x, 8, 0.2) | Higher = collecting faster |
| 1.5.3 | Inventory turnover | InventoryTurnover | Sigmoid(x, 6, 0.3) | Higher = selling faster |
| 1.5.4 | FCF / OCF ratio | FreeCashFlowOperatingCashFlowRatio | Sigmoid(x, 0.7, 5) | High = efficient capex |
| 1.5.5 | Operating CF per share | OperatingCashFlowPerShare | Percentile(x, universe) | |
| 1.5.6 | Free cash flow per share | FreeCashFlowPerShare | Percentile(x, universe) | |
| 1.5.7 | R&D to revenue | ResearchAndDevelopmentToRevenue | Curve(x, 0, 0.25) | Not good/bad — contextual. Higher = investing. |
| 1.5.8 | SBC to revenue (inverse) | StockBasedCompensationToRevenue | InverseSigmoid(x, 0.10, 15) | High SBC = dilution risk |

---

### Subpillar 1.6: Shareholder Returns

**Source tables:** `TipRanksQuarterlyRatios`, `TipRanksDividends`, `TipRanksBuybacks`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 1.6.1 | Dividend yield | Latest dividend Yield from `TipRanksDividends` | Sigmoid(x, 0.02, 40) | 2% yield = midpoint |
| 1.6.2 | Dividend consistency | Count of dividends in last 8 quarters / 8 | Direct (0–1) | |
| 1.6.3 | Dividend growth | Latest Amount / Amount 4 quarters ago − 1 | Sigmoid(x, 0.05, 15) | 5% growth = midpoint |
| 1.6.4 | Buyback presence (4Q) | Any BuybackValue > 0 in last 4 quarters? | 0 or 1 | Binary |
| 1.6.5 | Buyback magnitude | Sum Buyback value last 4Q / market cap estimate | Sigmoid(x, 0.02, 30) | 2% of market cap = midpoint |
| 1.6.6 | Shareholders equity per share | ShareholdersEquityPerShare | Percentile(x, universe) | |
| 1.6.7 | Tangible book per share | TangibleBookValuePerShare | Percentile(x, universe) | |
| 1.6.8 | Net income per share | NetIncomePerShare | Percentile(x, universe) | |

---

## Pillar 2: Current Signal

**Purpose:** Right now, across all signal types, how attractive is this stock?  
**Weight in final blend:** 25%

---

### Subpillar 2.1: Analyst Consensus (Current)

**Source tables:** `TipRanksConsensusSnapshots` (latest per IsTopAnalysts), `TipRanksAnalystRatings`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.1.1 | All-analyst consensus | Latest ConsensusRating where IsTopAnalysts=false | Curve(x, 1, 5) | 1=StrongSell, 5=StrongBuy |
| 2.1.2 | Top-analyst consensus | Latest ConsensusRating where IsTopAnalysts=true | Curve(x, 1, 5) | |
| 2.1.3 | Strong buy ratio (all) | StrongBuyCount / (StrongBuy+Buy+Hold+Sell+StrongSell) | Direct (0–1) | |
| 2.1.4 | Strong buy ratio (top) | Same from IsTopAnalysts=true row | Direct (0–1) | |
| 2.1.5 | Buy dominance (all) | (StrongBuy+Buy) / total | Direct (0–1) | |
| 2.1.6 | Buy dominance (top) | Same from top analysts | Direct (0–1) | |
| 2.1.7 | Sell absence (all) | 1 − (Sell+StrongSell) / total | Direct (0–1) | No bears = positive |
| 2.1.8 | Sell absence (top) | Same from top | Direct (0–1) | |
| 2.1.9 | Weighted consensus by success rate | Sum(rating × AnalystSuccessRate) / Sum(AnalystSuccessRate) from individual ratings last 90d | Curve(x, 1, 5) | Uses `TipRanksAnalystRatings` |
| 2.1.10 | Weighted consensus by avg return | Sum(rating × AnalystAvgReturn) / Sum(AnalystAvgReturn) from last 90d | Curve(x, 1, 5) | Weight by track record |
| 2.1.11 | Analyst coverage breadth | Count distinct analysts with rating in last 180d | Sigmoid(x, 10, 0.3) | More coverage = more reliable |

---

### Subpillar 2.2: Price Target (Current)

**Source tables:** `TipRanksAnalystRatings` (latest PT per analyst), `TipRanksRating`, `StockPrices`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.2.1 | Average PT upside (all analysts) | (AvgPT − CurrentPrice) / CurrentPrice | Sigmoid(x, 0.15, 8) | 15% upside = midpoint |
| 2.2.2 | Average PT upside (top analysts) | Avg PT from analysts where AnalystRank ≤ 3 minus price / price | Sigmoid(x, 0.15, 8) | |
| 2.2.3 | Average PT upside (high success) | Avg PT from analysts where SuccessRate > 0.6 minus price / price | Sigmoid(x, 0.15, 8) | |
| 2.2.4 | Highest PT upside | (MaxPT − CurrentPrice) / CurrentPrice | Sigmoid(x, 0.30, 4) | |
| 2.2.5 | Lowest PT upside | (MinPT − CurrentPrice) / CurrentPrice | Sigmoid(x, 0.0, 8) | Even bears see upside? |
| 2.2.6 | PT coverage ratio | Analysts with active PT / total covering analysts | Direct (0–1) | |
| 2.2.7 | PT convergence | 1 − (StdDev(PTs) / AvgPT) | Sigmoid(x, 0.7, 5) | Low spread = agreement |
| 2.2.8 | PT vs snapshot PT | AvgPT computed from individuals / TipRanksRating.PriceTarget | Near 1.0 = consistent | Cross-validation |

---

### Subpillar 2.3: Composite Scores (Current)

**Source tables:** `TipRanksRating`, `ZacksRating`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.3.1 | TipRanks SmartScore | SmartScore | Curve(x, 1, 10) | |
| 2.3.2 | TipRanks AI Score | AiScore | Curve(x, 1, 10) | |
| 2.3.3 | Zacks Rank | (6 − ZacksRank) / 5 | Direct (0–1) | Rank 1 → 1.0, Rank 5 → 0.0 |
| 2.3.4 | Zacks Value style | Map A=1, B=0.8, C=0.6, D=0.4, F=0.2 | Direct | |
| 2.3.5 | Zacks Growth style | Same mapping | Direct | |
| 2.3.6 | Zacks Momentum style | Same mapping | Direct | |
| 2.3.7 | Zacks VGM composite | Same mapping for VGM score | Direct | |

---

### Subpillar 2.4: Insider Position (Current)

**Source tables:** `TipRanksInsiderMonthlySummaries` (last 3 months), `TipRanksInsiderTransactions` (last 90d)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.4.1 | Net buy ratio (3 months) | Sum(BuyCount) / Sum(BuyCount + SellCount) over last 3 monthly summaries | Direct (0–1) | >0.5 = net buyer |
| 2.4.2 | Net buy ratio (6 months) | Same over 6 months | Direct (0–1) | Longer view |
| 2.4.3 | Informative buy ratio (3m) | Sum(InformativeBuyCount) / Sum(InformativeBuy+InformativeSell) | Direct (0–1) | Informativeness = higher signal |
| 2.4.4 | Dollar buy dominance (3m) | Sum(BuyAmount) / Sum(BuyAmount + SellAmount) | Direct (0–1) | Large buys matter more |
| 2.4.5 | Informative dollar buy dominance | Sum(InformativeBuyAmount) / Sum(InformativeBuyAmount + InformativeSellAmount) | Direct (0–1) | |
| 2.4.6 | Recent insider buy (30d) | Any transaction with ActionType=Buy in last 30 days? | 0 or 1 | Binary boost |
| 2.4.7 | Recent insider buy (14d) | Same, 14 days | 0 or 1 | Very recent = stronger signal |
| 2.4.8 | Distinct buyers (90d) | Count distinct InsiderName where ActionType=Buy in 90d | Sigmoid(x, 2, 1.5) | Multiple buyers = conviction |
| 2.4.9 | Buyer-to-seller ratio (90d) | Distinct buyers / (distinct buyers + distinct sellers) | Direct (0–1) | |
| 2.4.10 | Insider buy value / market cap | Sum(BuyAmount in 90d) / MarketCap | Sigmoid(x, 0.002, 500) | 0.2% of market cap = midpoint. Normalizes conviction by company size. |
| 2.4.11 | Recency-weighted insider flow | Σ(shares × exp(−daysOld/45) × actionWeight) buy / (buy+sell) | Direct (0–1) | Continuous 45d halflife decay — recent buys dominate; avoids arbitrary 14d/30d cutoffs |

---

### Subpillar 2.5: Institutional Positioning (Current)

**Source tables:** `TipRanksHedgeFundActivities` (latest), `TipRanksBuybacks` (latest 4Q)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.5.1 | Hedge fund holder count | Latest TotalHolders | Percentile(x, universe) | Relative to all stocks |
| 2.5.2 | Hedge fund net accumulation | Latest HoldersChange > 0 ? HoldersChange / TotalHolders : 0 | Sigmoid(x, 0.05, 20) | 5% growth = midpoint |
| 2.5.3 | Hedge fund shares growth | Latest SharesChange / TotalShares | Sigmoid(x, 0.05, 15) | |
| 2.5.4 | Hedge fund positive change | HoldersChange > 0 ? 1 : 0 | 0 or 1 | Binary: are they accumulating? |
| 2.5.5 | Buyback support (latest Q) | Latest BuybackValue > 0 ? 1 : 0 | 0 or 1 | |
| 2.5.6 | Buyback magnitude (4Q) | Sum BuybackValue last 4Q — relative to market | Percentile(x, universe) | |

---

### Subpillar 2.5b: Options Flow (Current)

**Source tables:** `TipRanksOptionsActivity` (daily series)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.5b.1 | Put/Call ratio (5d avg, inverse) | 1 − clamp(Avg(PutCallRatio, last 5 sessions), 0, 2) / 2 | Direct (0–1) | Low P/C = call dominance = bullish positioning |
| 2.5b.2 | Call volume dominance | Avg(CallVolume / (CallVolume + PutVolume)) last 5d | Direct (0–1) | |
| 2.5b.3 | Options activity level | (CallVolume + PutVolume) 5d avg / 20d avg | Sigmoid(x, 1.5, 2) | Volume surge = catalyst positioning |
| 2.5b.4 | Implied volatility position | IV percentile over 30d history | Custom: mid-range = neutral, low = cheap options, high = event expected | Informational — context for P/C signal |

---

### Subpillar 2.5c: Investor Crowd (Current)

**Source tables:** `TipRanksRating` (InvestorChange7Days, InvestorChange30Days)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.5c.1 | Investor holding change (7d) | InvestorChange7Days | Sigmoid(x, 0, 0.5) | Positive = investors adding; 0 = neutral |
| 2.5c.2 | Investor holding change (30d) | InvestorChange30Days | Sigmoid(x, 0, 0.3) | Longer window, smoother |
| 2.5c.3 | Investor flow blend (7d/30d) | InvestorChange7D × 0.6 + InvestorChange30D × 0.4 | Sigmoid(x, 0, 0.4) | Combined short+medium demand signal |

---

### Subpillar 2.6: News & Media Sentiment (Current)

**Source tables:** `TipRanksMediaCoverages` (latest 7d avg), `TipRanksBloggerPosts` (last 30d)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.6.1 | Media bullish ratio (7d) | Avg BuyCount / (Buy+Neutral+Sell) over last 7 days | Direct (0–1) | |
| 2.6.2 | Media bullish ratio (14d) | Same, 14-day average | Direct (0–1) | Smoother |
| 2.6.3 | Media bearish absence (7d) | 1 − Avg SellCount / total over 7d | Direct (0–1) | |
| 2.6.4 | Media volume (7d vs 30d avg) | Sum articles last 7d / (Avg weekly articles over 30d) | Sigmoid(x, 1.5, 2) | Spike = attention |
| 2.6.5 | Blogger bullish ratio (30d) | Count posts where Position=Bullish / total posts in 30d | Direct (0–1) | |
| 2.6.6 | Blogger bullish ratio (60d) | Same, 60d | Direct (0–1) | |
| 2.6.7 | Blogger quality-weighted (30d) | Sum(1 × BloggerSuccessRate) where bullish / Sum(BloggerSuccessRate) all | Direct (0–1) | Good bloggers bullish? |
| 2.6.8 | Blogger conviction (30d) | Avg BloggerAvgReturn of bullish bloggers in 30d | Sigmoid(x, 0.10, 8) | |
| 2.6.9 | Blogger rank-weighted (30d) | Sum(1 × (1/BloggerRank)) where bullish / Sum(1/BloggerRank) all | Direct (0–1) | Top-ranked bullish? |
| 2.6.10 | Blogger coverage breadth | Count distinct bloggers covering in last 60d | Sigmoid(x, 5, 0.5) | More attention = more relevant |

---

### Subpillar 2.7: Short Interest (Current — Inverse Risk)

**Source tables:** `FinraShortInterest` (latest), `FinraShortVolumeDaily` (latest 5d), `FinvizSnapshots`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.7.1 | Short float (inverse) | 1 − ShortPercentOfFloat / 0.30 clamped | Direct (0–1) | >30% = score 0 |
| 2.7.2 | Days to cover (inverse) | 1 − DaysToCover / 10 clamped | Direct (0–1) | >10 days = score 0 |
| 2.7.3 | Short volume ratio (inverse, 5d avg) | 1 − Avg(ShortVolumeRatio) over last 5d | Direct (0–1) | |
| 2.7.4 | Short volume ratio (inverse, 10d avg) | Same, 10d | Direct (0–1) | |
| 2.7.5 | Finviz short float (inverse) | 1 − FinvizSnapshot.ShortFloat / 0.30 clamped | Direct (0–1) | Cross-validates FINRA |

---

### Subpillar 2.8: Valuation Attractiveness (Current)

**Source tables:** `TipRanksQuarterlyRatios` (latest), `FinvizSnapshots` (latest)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.8.1 | P/E attractiveness (Finviz) | Sector median P/E / stock P/E (>1 = cheaper than sector) | Sigmoid(x, 1.0, 3) | |
| 2.8.2 | Forward P/E attractiveness | Sector median FwdPE / stock FwdPE | Sigmoid(x, 1.0, 3) | |
| 2.8.3 | PEG ratio (inverse) | 1 / PEG clamped to [0, 2] / 2 | Direct (0–1) | PEG < 1 = undervalued |
| 2.8.4 | P/S attractiveness | Sector median P/S / stock P/S | Sigmoid(x, 1.0, 3) | |
| 2.8.5 | P/B attractiveness | Sector median P/B / stock P/B | Sigmoid(x, 1.0, 3) | |
| 2.8.6 | P/FCF attractiveness | PriceToFreeCashFlowRatio — sector relative (inverse) | InverseSigmoid(x, 20, 0.1) | |
| 2.8.7 | EV/EBITDA attractiveness | Sector median / stock EvToEbitda | Sigmoid(x, 1.0, 3) | |
| 2.8.8 | EV/Sales attractiveness | Sector median / stock EvToSales | Sigmoid(x, 1.0, 3) | |
| 2.8.9 | Earnings yield | EarningsYield | Sigmoid(x, 0.05, 15) | 5% = midpoint |
| 2.8.10 | P/E vs own 5-year range | (5Y max PE − current PE) / (5Y max − 5Y min) | Direct (0–1) | Cheap relative to self |

---

### Subpillar 2.9: Technical Position (Current)

**Source tables:** `FinvizSnapshots` (latest), `StockPrices`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 2.9.1 | Price vs SMA20 | (Price − SMA20) / SMA20 | Sigmoid(x, 0.02, 30) | 2% above = midpoint |
| 2.9.2 | Price vs SMA50 | (Price − SMA50) / SMA50 | Sigmoid(x, 0.05, 15) | |
| 2.9.3 | Price vs SMA200 | (Price − SMA200) / SMA200 | Sigmoid(x, 0.10, 8) | |
| 2.9.4 | SMA alignment | SMA20 > SMA50 > SMA200 ? 1.0 : partial scoring | Step: all aligned=1, 2of3=0.66, 1of3=0.33 | Perfect alignment = bullish |
| 2.9.5 | RSI position | RSI in sweet spot (50–70) scores highest | Custom: <30=0.2, 30–50=Curve, 50–70=1.0, 70–80=0.7, >80=0.4 | Overbought penalized slightly |
| 2.9.6 | 52-week range position | (Price − 52wLow) / (52wHigh − 52wLow) | Direct (0–1) | Near highs = strong |
| 2.9.7 | Volume vs 50d average | AvgVolume(5d) / AvgVolume(50d) | Sigmoid(x, 1.2, 3) | Above-avg volume = attention |
| 2.9.8 | Beta | Beta (context) | Curve(x, 0.5, 2.0) | Not good/bad — informational weighting |
| 2.9.9 | Distance from 52w high | 1 − (52wHigh − Price) / 52wHigh | Direct (0–1) | At highs = momentum |
| 2.9.10 | Above all SMAs | Price > SMA20 AND > SMA50 AND > SMA200 | 0 or 1 | Binary strength |

---

## Pillar 3: Signal Momentum

**Purpose:** Across all signals, is this stock becoming MORE or LESS attractive?  
**Weight in final blend:** 35%

**All leaves in this pillar measure CHANGE. Positive change = high score, negative = low score, no change = 0.5**

---

### Subpillar 3.1: Consensus Momentum

**Source tables:** `TipRanksConsensusSnapshots` (time series)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.1.1 | All-analyst consensus delta (2w) | ConsensusRating(now) − ConsensusRating(14d ago) | Sigmoid(x, 0, 3) | 0 = no change = 0.5 |
| 3.1.2 | All-analyst consensus delta (4w) | ConsensusRating(now) − ConsensusRating(28d ago) | Sigmoid(x, 0, 2.5) | |
| 3.1.3 | All-analyst consensus delta (8w) | ConsensusRating(now) − ConsensusRating(56d ago) | Sigmoid(x, 0, 2) | |
| 3.1.4 | All-analyst consensus delta (12w) | ConsensusRating(now) − ConsensusRating(84d ago) | Sigmoid(x, 0, 1.5) | Long-term trajectory |
| 3.1.5 | Top-analyst consensus delta (2w) | Same, IsTopAnalysts=true series | Sigmoid(x, 0, 3) | |
| 3.1.6 | Top-analyst consensus delta (4w) | Same | Sigmoid(x, 0, 2.5) | |
| 3.1.7 | Top-analyst consensus delta (8w) | Same | Sigmoid(x, 0, 2) | |
| 3.1.8 | StrongBuy count delta (4w) | StrongBuyCount(now) − StrongBuyCount(28d ago) | Sigmoid(x, 0, 0.5) | |
| 3.1.9 | Buy count delta (4w) | BuyCount(now) − BuyCount(28d ago) | Sigmoid(x, 0, 0.3) | |
| 3.1.10 | Sell count delta (4w, inverse) | −(SellCount(now) − SellCount(28d ago)) | Sigmoid(x, 0, 0.5) | Decreasing sells = positive |
| 3.1.11 | Consensus reversal (8w) | Was ≤2.5 at 56d ago AND now ≥3.5 ? | 0 or 1 | Major inflection |
| 3.1.12 | Consecutive improvement (weekly) | Count weeks where consensus improved consecutively | Curve(x, 0, 6) | 6+ weeks = max |
| 3.1.13 | Consensus acceleration | Delta(2w) − Delta(prior 2w) | Sigmoid(x, 0, 4) | Getting better faster? |

---

### Subpillar 3.2: Price Target Momentum

**Source tables:** `TipRanksAnalystRatings` (event stream, filter to last 90d for PTs)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.2.1 | Avg PT delta (4w) | AvgPT(ratings last 14d) − AvgPT(ratings 28d–42d ago) / price | Sigmoid(x, 0, 8) | |
| 3.2.2 | Avg PT delta (8w) | AvgPT(ratings last 28d) − AvgPT(ratings 56d–84d ago) / price | Sigmoid(x, 0, 6) | |
| 3.2.3 | PT revision direction (last 5 revisions) | Count where NewPT > PreviousPT / 5 | Direct (0–1) | Are PTs being raised? |
| 3.2.4 | PT revision direction (last 10 revisions) | Same, 10 revisions | Direct (0–1) | |
| 3.2.5 | PT revision burst (14d) | Count PT revisions in last 14d / avg per 14d over 90d | Sigmoid(x, 1.5, 2) | Clustering = catalyst |
| 3.2.6 | PT revision burst (7d) | Same, 7d window | Sigmoid(x, 2.0, 1.5) | Even tighter clustering |
| 3.2.7 | Highest PT movement (4w) | MaxPT(last 14d) − MaxPT(28d–42d ago) / price | Sigmoid(x, 0, 5) | Bull case improving? |
| 3.2.8 | PT convergence trend | StdDev(PTs last 30d) / StdDev(PTs 30d–60d ago) − 1 (inverse) | InverseSigmoid(x, 0, 3) | Narrowing = conviction increasing |

---

### Subpillar 3.3: Composite Score Momentum

**Source tables:** `TipRanksRating` (historical rows per stock/date), `ZacksRating` (historical)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.3.1 | SmartScore delta (2w) | SmartScore(now) − SmartScore(14d ago) | Sigmoid(x, 0, 1) | Scale is 1–10 |
| 3.3.2 | SmartScore delta (4w) | SmartScore(now) − SmartScore(28d ago) | Sigmoid(x, 0, 0.8) | |
| 3.3.3 | SmartScore delta (8w) | SmartScore(now) − SmartScore(56d ago) | Sigmoid(x, 0, 0.6) | |
| 3.3.4 | AiScore delta (2w) | AiScore(now) − AiScore(14d ago) | Sigmoid(x, 0, 1) | |
| 3.3.5 | AiScore delta (4w) | AiScore(now) − AiScore(28d ago) | Sigmoid(x, 0, 0.8) | |
| 3.3.6 | Zacks rank delta (4w) | (6−Rank)(now) − (6−Rank)(28d ago) | Sigmoid(x, 0, 1) | Improvement = positive |
| 3.3.7 | Zacks rank delta (8w) | Same, 56d | Sigmoid(x, 0, 0.8) | |
| 3.3.8 | Zacks rank improvement streak | Consecutive weeks where rank improved or held at 1 | Curve(x, 0, 4) | |

---

### Subpillar 3.4: Analyst Action Momentum

**Source tables:** `TipRanksAnalystRatings` (event stream)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.4.1 | Net upgrades (7d) | Count(Action=Upgrade) − Count(Action=Downgrade) in 7d | Sigmoid(x, 0, 1) | |
| 3.4.2 | Net upgrades (14d) | Same, 14d | Sigmoid(x, 0, 0.7) | |
| 3.4.3 | Net upgrades (28d) | Same, 28d | Sigmoid(x, 0, 0.5) | |
| 3.4.4 | Upgrade acceleration | Upgrades(last 14d) − Upgrades(prior 14d) | Sigmoid(x, 0, 1) | |
| 3.4.5 | Upgrade burst (7d) | Upgrades in 7d / avg upgrades per 7d over 90d | Sigmoid(x, 2, 1) | |
| 3.4.6 | Initiation burst (14d) | Count Action=Initiate in 14d | Sigmoid(x, 1, 1.5) | New coverage = attention |
| 3.4.7 | Quality-weighted upgrades (28d) | Sum(1/AnalystRank) for upgrades in 28d | Sigmoid(x, 0.5, 3) | Top-ranked upgrades matter more |
| 3.4.8 | Action clustering (7d window) | ≥3 positive actions in same 7d window | 0 or 1 | Binary confluence signal |
| 3.4.9 | Downgrade absence (28d) | 1 if zero downgrades in 28d, 0.5 if 1 downgrade, 0 if 2+ | Step function | |
| 3.4.10 | Upgrade ratio (28d) | Upgrades / (Upgrades + Downgrades) in 28d | Direct (0–1) | Null if no actions |

---

### Subpillar 3.5: Insider Momentum

**Source tables:** `TipRanksInsiderMonthlySummaries` (series), `TipRanksInsiderTransactions` (events)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.5.1 | Monthly buy count velocity (3m) | Slope of BuyCount over last 3 monthly entries | Sigmoid(x, 0, 2) | Rising buys |
| 3.5.2 | Monthly sell count decline (3m) | −Slope of SellCount over last 3 months | Sigmoid(x, 0, 2) | Declining sells |
| 3.5.3 | Buy amount acceleration | BuyAmount(latest month) / Avg(BuyAmount prior 3m) | Sigmoid(x, 1.5, 1.5) | 1.5x avg = midpoint |
| 3.5.4 | Informative buy burst | InformativeBuyCount(latest month) / Avg(prior 6m) | Sigmoid(x, 2.0, 1) | |
| 3.5.5 | Activity reversal | Was net seller (BuyCount < SellCount) 3m ago AND net buyer now | 0 or 1 | Major inflection |
| 3.5.6 | Multiple insiders buying (30d) | Count distinct InsiderName with Buy in last 30d > 1 | Sigmoid(x, 2, 1) | |
| 3.5.7 | Dollar conviction growth | BuyAmount(latest month) / BuyAmount(3m ago) | Sigmoid(x, 1.0, 1.5) | |
| 3.5.8 | Consecutive net-buy months | Count consecutive months where BuyCount > SellCount | Curve(x, 0, 4) | Persistence |
| 3.5.9 | Insider transaction frequency | Count transactions last 30d / avg per 30d over 180d | Sigmoid(x, 1.5, 2) | Activity picking up |
| 3.5.10 | Informative sell absence (3m) | All 3 latest months have InformativeSellCount = 0 | 0 or 1 | Smart insiders not selling |

---

### Subpillar 3.6: Institutional Momentum

**Source tables:** `TipRanksHedgeFundActivities` (quarterly series), `TipRanksBuybacks` (quarterly)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.6.1 | Holder count delta (latest Q) | HoldersChange / TotalHolders (latest entry) | Sigmoid(x, 0, 10) | |
| 3.6.2 | Consecutive accumulation quarters | Count consecutive entries where HoldersChange > 0 | Curve(x, 0, 4) | |
| 3.6.3 | Shares growth acceleration | SharesChange(latest) / SharesChange(prior) − 1 | Sigmoid(x, 0, 3) | Growing faster? |
| 3.6.4 | Holder count acceleration | HoldersChange(latest) − HoldersChange(prior) | Sigmoid(x, 0, 0.5) | |
| 3.6.5 | New institutional interest | HoldersChange > 0 AND prior entry was HoldersChange ≤ 0 | 0 or 1 | Reversal signal |
| 3.6.6 | Buyback trend (4Q) | Slope of BuybackValue over last 4 quarters | Sigmoid(x, 0, 0.5) | Increasing buybacks |
| 3.6.7 | Buyback initiation | BuybackValue > 0 now AND was 0 in prior 2 quarters | 0 or 1 | New buyback program |

---

### Subpillar 3.7: Sentiment Momentum

**Source tables:** `TipRanksMediaCoverages` (daily series), `TipRanksBloggerPosts` (events)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.7.1 | Media sentiment delta (7d) | BullishRatio(last 7d avg) − BullishRatio(7d–14d ago avg) | Sigmoid(x, 0, 8) | |
| 3.7.2 | Media sentiment delta (14d) | BullishRatio(last 14d) − BullishRatio(14d–28d ago) | Sigmoid(x, 0, 6) | |
| 3.7.3 | Media sentiment delta (28d) | BullishRatio(last 28d) − BullishRatio(28d–56d ago) | Sigmoid(x, 0, 5) | |
| 3.7.4 | Media volume spike (7d) | Sum(articles 7d) / Avg(weekly articles over 28d) | Sigmoid(x, 1.5, 2) | |
| 3.7.5 | Media volume spike (14d) | Sum(articles 14d) / Avg(biweekly articles over 56d) | Sigmoid(x, 1.5, 1.5) | |
| 3.7.6 | Positive attention burst | Volume spike AND bullish ratio > 0.6 | Combined: min(3.7.4, 2.6.1>0.6?1:0) | Both conditions |
| 3.7.7 | Blogger sentiment shift (30d) | Bullish%(last 30d) − Bullish%(30d–60d ago) | Sigmoid(x, 0, 5) | |
| 3.7.8 | Blogger new coverage (30d) | Count distinct new bloggers (not seen in prior 90d) in last 30d | Sigmoid(x, 2, 1) | Fresh attention |
| 3.7.9 | Blogger sentiment reversal | Was majority bearish 60d ago, majority bullish now | 0 or 1 | |
| 3.7.10 | Media sentiment reversal | BullishRatio was < 0.3 at 28d ago, now > 0.6 | 0 or 1 | |
| 3.7.11 | Sustained positive sentiment | BullishRatio > 0.5 for 4 consecutive weeks | Curve(x, 0, 4) | Persistence |

---

### Subpillar 3.7b: Options Momentum

**Source tables:** `TipRanksOptionsActivity` (daily series)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.7b.1 | P/C ratio decline (7d) | Avg P/C(7d–14d ago) − Avg P/C(last 7d) | Sigmoid(x, 0, 8) | Falling P/C = calls gaining = pre-catalyst bullish |
| 3.7b.2 | P/C ratio decline (14d) | Avg P/C(14d–28d ago) − Avg P/C(last 14d) | Sigmoid(x, 0, 6) | Longer trend |
| 3.7b.3 | Call volume surge (5d vs 20d) | Avg CallVolume last 5d / Avg last 20d | Sigmoid(x, 1.5, 2) | Smart money positioning via calls |
| 3.7b.4 | Smart options positioning | Both P/C declining (3.7b.1 > 0.6) AND volume rising (2.5b.3 > 0.6) | min(3.7b.1, 2.5b.3) | Confluence: direction + conviction |

---

### Subpillar 3.8: Short Interest Momentum

**Source tables:** `FinraShortInterest` (bi-monthly), `FinraShortVolumeDaily` (daily)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.8.1 | Short interest decline (latest report) | ShortInterest(prior) − ShortInterest(latest) / ShortInterest(prior) | Sigmoid(x, 0, 5) | Declining shorts |
| 3.8.2 | Short interest decline (3 reports) | Slope of ShortPercentOfFloat over 3 reports (negative = good) | InverseSigmoid(x, 0, 5) | |
| 3.8.3 | Short squeeze setup | ShortFloat > 15% AND declining AND price rising (2w) | Custom: all 3 conditions → 1 | |
| 3.8.4 | Daily short volume decline (5d) | Avg ShortVolumeRatio(last 5d) − Avg(5d–10d ago) (negative = good) | InverseSigmoid(x, 0, 10) | |
| 3.8.5 | Daily short volume decline (10d) | Avg(last 10d) − Avg(10d–20d ago) | InverseSigmoid(x, 0, 8) | |
| 3.8.6 | Days to cover decline | DaysToCover(latest) − DaysToCover(prior report) (negative = good) | InverseSigmoid(x, 0, 1) | |
| 3.8.7 | Short covering acceleration | ShortInterest decline rate increasing | Derivative of 3.8.2 slope | |

---

### Subpillar 3.9: Fundamental Momentum

**Source tables:** `TipRanksQuarterlyRatios` (quarterly series), `TipRanksEarningsRecords`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.9.1 | Gross margin expansion (1Q) | GrossMargin(latest) − GrossMargin(prior Q) | Sigmoid(x, 0, 20) | |
| 3.9.2 | Gross margin expansion (4Q) | GrossMargin(latest) − GrossMargin(4Q ago) | Sigmoid(x, 0, 10) | |
| 3.9.3 | Operating margin expansion (1Q) | OperatingMargin delta | Sigmoid(x, 0, 20) | |
| 3.9.4 | Operating margin expansion (4Q) | Same, 4Q | Sigmoid(x, 0, 10) | |
| 3.9.5 | Net margin expansion (1Q) | NetMargin delta | Sigmoid(x, 0, 20) | |
| 3.9.6 | ROIC improvement (4Q) | ROIC(latest) − ROIC(4Q ago) | Sigmoid(x, 0, 12) | |
| 3.9.7 | ROE improvement (4Q) | ROE delta | Sigmoid(x, 0, 12) | |
| 3.9.8 | FCF yield expansion (4Q) | FCFYield(latest) − FCFYield(4Q ago) | Sigmoid(x, 0, 15) | |
| 3.9.9 | Debt reduction (4Q) | DebtToEquity(4Q ago) − DebtToEquity(now) (positive = improving) | Sigmoid(x, 0, 3) | |
| 3.9.10 | Interest coverage improvement (4Q) | InterestCoverage(now) − InterestCoverage(4Q ago) | Sigmoid(x, 0, 0.5) | |
| 3.9.11 | Revenue growth acceleration | YoY revenue growth(latest Q) − YoY growth(prior Q) | Sigmoid(x, 0, 10) | |
| 3.9.12 | EPS growth acceleration | YoY EPS growth(latest) − YoY growth(prior Q) | Sigmoid(x, 0, 10) | |
| 3.9.13 | Margin expansion streak | Consecutive Q where operating margin improved | Curve(x, 0, 4) | |
| 3.9.14 | Asset turnover improvement | AssetTurnover(latest) − AssetTurnover(4Q ago) | Sigmoid(x, 0, 5) | |

---

### Subpillar 3.10: Technical Momentum

**Source tables:** `FinvizSnapshots` (historical), `StockPrices`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 3.10.1 | SMA20 crossover (5d) | Price crossed above SMA20 within last 5 trading days | 0 or 1 | |
| 3.10.2 | SMA50 crossover (10d) | Price crossed above SMA50 within last 10d | 0 or 1 | |
| 3.10.3 | SMA200 crossover (20d) | Price crossed above SMA200 within last 20d | 0 or 1 | Major bullish signal |
| 3.10.4 | Golden cross proximity | (SMA50 − SMA200) / SMA200 when SMA50 approaching from below | Sigmoid(x, 0, 30) when negative→positive | |
| 3.10.5 | RSI momentum (14d) | RSI(now) − RSI(14d ago) | Sigmoid(x, 0, 0.1) | Rising RSI |
| 3.10.6 | RSI recovery | RSI was < 35 within last 14d AND now > 45 | 0 or 1 | Oversold bounce |
| 3.10.7 | Volume surge (5d) | Avg volume last 5d / 50d avg | Sigmoid(x, 1.5, 2) | |
| 3.10.8 | Volume surge (10d) | Avg volume last 10d / 50d avg | Sigmoid(x, 1.3, 2.5) | |
| 3.10.9 | Price acceleration (1w vs 4w) | 1w return / (4w annualized return / 52) | Sigmoid(x, 1.5, 1.5) | Recent > trend = accelerating |
| 3.10.10 | New 52w high (5d) | Price made new 52w high in last 5 trading days | 0 or 1 | Breakout |
| 3.10.11 | Distance from 52w high improving | (52wHigh − Price)/Price now vs 14d ago (closer = better) | Sigmoid(delta, 0, 10) | |
| 3.10.12 | SMA alignment gained | Was not fully aligned (2.9.4 < 1) 14d ago, now aligned | 0 or 1 | |
| 3.10.13 | Consecutive up days (5d) | Count days in last 5 where close > prior close | Curve(x, 0, 5) | Streak |
| 3.10.14 | 4-week return | (Price now − Price 28d ago) / Price 28d ago | Sigmoid(x, 0.05, 10) | |
| 3.10.15 | 8-week return | Same, 56d | Sigmoid(x, 0.10, 6) | |
| 3.10.16 | 12-week return | Same, 84d | Sigmoid(x, 0.15, 4) | |

---

## Pillar 4: Relative Positioning

**Purpose:** Even if this stock is good and improving, is the sector context favorable?  
**Weight in final blend:** 25%

---

### Subpillar 4.1: Sector Strength

**Source tables:** `StockPrices` (SPY + sector ETFs: XLK, XLF, XLV, XLY, XLP, XLE, XLB, XLI, XLU, XLRE, XLC)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 4.1.1 | Sector ETF vs SPY (2w) | SectorETF 2w return − SPY 2w return | Sigmoid(x, 0, 15) | |
| 4.1.2 | Sector ETF vs SPY (4w) | Same, 4w | Sigmoid(x, 0, 10) | |
| 4.1.3 | Sector ETF vs SPY (8w) | Same, 8w | Sigmoid(x, 0, 6) | |
| 4.1.4 | Sector ETF vs SPY (12w) | Same, 12w | Sigmoid(x, 0, 5) | |
| 4.1.5 | Sector ETF above SMA20 | SectorETF price > SMA20 ? 1 : 0 | 0 or 1 | |
| 4.1.6 | Sector ETF above SMA50 | Same SMA50 | 0 or 1 | |
| 4.1.7 | Sector ETF SMA alignment | SMA20 > SMA50 > SMA200 for sector ETF | Step (like 2.9.4) | |
| 4.1.8 | Sector rank (11 sectors) | This sector's 4w return rank among 11 sectors / 11 | Direct (0–1) | Top sector = 1.0 |
| 4.1.9 | Sector rank (8w) | Same, 8w return | Direct (0–1) | |
| 4.1.10 | Sector momentum improving | Sector rank(4w) > Sector rank(8w) | 0 or 1 | Sector gaining relative strength |
| 4.1.11 | Sector rotation inflow | Sector ETF volume spike (5d / 50d avg) > 1.3 AND price rising | Combined condition | Money flowing in |

---

### Subpillar 4.2: Stock vs Sector

**Source tables:** `StockPrices`, sector ETF prices

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 4.2.1 | Stock vs sector (2w) | Stock 2w return − Sector ETF 2w return | Sigmoid(x, 0, 10) | |
| 4.2.2 | Stock vs sector (4w) | Same, 4w | Sigmoid(x, 0, 8) | |
| 4.2.3 | Stock vs sector (8w) | Same, 8w | Sigmoid(x, 0, 5) | |
| 4.2.4 | Stock vs sector (12w) | Same, 12w | Sigmoid(x, 0, 4) | |
| 4.2.5 | Outperformance consistency (8w) | Count weeks out of last 8 where stock weekly return > sector ETF | Curve(x, 0, 8) | |
| 4.2.6 | Outperformance consistency (4w) | Same, 4 weeks | Curve(x, 0, 4) | |
| 4.2.7 | Stock vs sector volume relative | Stock volume growth (5d/50d) / sector ETF volume growth | Sigmoid(x, 1.0, 2) | Disproportionate attention |
| 4.2.8 | Stock vs sector during sector dip | Stock held up better than sector in worst sector week (last 8w) | Sigmoid(x, 0, 10) | Resilience signal |

---

### Subpillar 4.3: Stock vs Market

**Source tables:** `StockPrices` (SPY benchmark)

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 4.3.1 | Stock vs SPY (2w) | Stock 2w return − SPY 2w return | Sigmoid(x, 0, 10) | |
| 4.3.2 | Stock vs SPY (4w) | Same, 4w | Sigmoid(x, 0, 8) | |
| 4.3.3 | Stock vs SPY (8w) | Same, 8w | Sigmoid(x, 0, 5) | |
| 4.3.4 | Stock vs SPY (12w) | Same, 12w | Sigmoid(x, 0, 4) | |
| 4.3.5 | RS Rating (percentile) | Existing RS computation: stock rank in universe | Direct (0–1) | Already implemented |
| 4.3.6 | RS Rating delta (4w) | RS percentile now − RS percentile 28d ago | Sigmoid(x, 0, 5) | Improving in ranks |
| 4.3.7 | RS Rating delta (8w) | Same, 56d | Sigmoid(x, 0, 4) | |
| 4.3.8 | Consistent outperformer (12w) | Stock beat SPY in 8+ of last 12 weeks | Curve(x, 6, 12) | |
| 4.3.9 | Market-adjusted momentum | Stock 4w return − SPY 4w return, then percentile in universe | Percentile(x, universe) | |

---

### Subpillar 4.4: Peer Quality Rank

**Source tables:** Derived from other pillar scores + Industry/Sector grouping from `Stock.IndustryId`

| # | Leaf | Computation | Normalization | Notes |
|---|------|-------------|---------------|-------|
| 4.4.1 | Foundation rank in sector | Percentile of this stock's Pillar 1 score within same sector | Direct (0–1) | |
| 4.4.2 | Current Signal rank in sector | Percentile of Pillar 2 score within sector | Direct (0–1) | |
| 4.4.3 | Signal Momentum rank in sector | Percentile of Pillar 3 score within sector | Direct (0–1) | |
| 4.4.4 | Combined rank in sector | Percentile of weighted(P1+P2+P3) within sector | Direct (0–1) | |
| 4.4.5 | Foundation rank in industry | Same but narrower: within same IndustryId | Direct (0–1) | More precise peers |
| 4.4.6 | Current Signal rank in industry | Percentile of P2 within industry | Direct (0–1) | |
| 4.4.7 | Top-quartile in leading sector | Sector rank (4.1.8) > 0.7 AND combined rank (4.4.4) > 0.75 | 0 or 1 | Best stock in best sector |
| 4.4.8 | Bottom-quartile in leading sector (penalty) | Sector rank > 0.7 BUT combined rank < 0.25 | Results in 0 | Laggard in good sector |

---

## Conviction Gate (Aggregation Layer)

**Not a pillar — applied after pillar scoring**

### Gate 0: Price Target Purity Filter

Applied to Subpillar 2.2 (Price Target) leaves before aggregation:

```
for each PT upside leaf in 2.2:
    priceChange90d = (currentPrice − price90dAgo) / price90dAgo
    ptChange90d = (avgPT_now − avgPT_90dAgo) / avgPT_90dAgo

    if priceChange90d < −0.10 AND abs(ptChange90d) < 0.03:
        # Price dropped but analysts didn't revise — upside is a trap
        purityDiscount = max(0.5, 1 − abs(priceChange90d) × 0.8)
        leafScore × = purityDiscount
```

Prevents false buy signals when "upside" grew because price crashed, not because analysts raised targets.

### Gate 1: Foundation Minimum

```
if Pillar1Score < 0.25:
    FinalScore = min(FinalScore, 0.50)
if Pillar1Score < 0.15:
    FinalScore = min(FinalScore, 0.35)
```

### Gate 2: Confluence Boost

Count subpillars across Pillars 2 + 3 where subpillar score > 0.65:

| Aligned subpillars (of ~19 total) | Modifier |
|---|---|
| ≤ 5 | No modifier |
| 6–8 | × 1.05 |
| 9–11 | × 1.10 |
| 12–14 | × 1.15 |
| 15+ | × 1.20 |

### Gate 3: Risk Dampening

| Risk condition | Source | Penalty |
|---|---|---|
| Short float > 20% AND increasing (3.8.2 < 0.4) | FinraShortInterest | × 0.90 |
| Consecutive insider selling ≥ 3 months (3.5.8 = 0 AND 2.4.1 < 0.3) | InsiderMonthlySummaries | × 0.92 |
| Debt-to-equity > 3.0 AND rising (1.4.3 < 0.2 AND 3.9.9 < 0.4) | QuarterlyRatios | × 0.92 |
| EPS miss last 2 consecutive Q (1.1.1 ≤ 0.5 AND both latest 2Q missed) | EarningsRecords | × 0.92 |
| SmartScore ≤ 3 AND declining (2.3.1 < 0.3 AND 3.3.1 < 0.4) | TipRanksRating | × 0.90 |
| ≥ 2 analyst downgrades in 14d (3.4.1 < 0.3 for 7d window) | AnalystRatings | × 0.88 |

| Overextension (RSI > 75 AND price > 2σ above 50d MA) | FinvizSnapshot + StockPrices | × 0.90 |
| Volume divergence (price at 5d highs + volume −20% vs prior 15d) | StockPrices | × 0.92 |
| Upside exhausted (price > consensus PT by 5%+) | Derived from PT leaves | × 0.88 |

Penalties multiply (stack). Minimum floor: × 0.65 (never penalize more than 35%).

### Gate 5: Earnings Proximity

```
if daysUntilEarnings ≤ earningsWindow (default 14):
    earningsFactor = (1 − daysUntilEarnings / earningsWindow)²
    beatStreakDiscount = clamp(epsBeatStreak / requiredStreak, 0, 1)  // requiredStreak = 3
    penalty = earningsFactor × (1 − beatStreakDiscount) × maxPenalty   // maxPenalty = 0.12
    FinalScore × = (1 − penalty)
```

- Proven beaters (streak ≥ 3) are NOT penalized — pre-earnings IS their momentum setup
- Unproven stocks near earnings face up to 12% score reduction
- Quadratic taper: penalty grows as earnings approach

### Gate 4: Conflict Flag

When Pillar 2 and Pillar 3 diverge significantly:

(Also apply continuous coherence multiplier — replaces binary step function in Gate 2 for cross-pillar agreement):

```
coherence = correlation of direction across P2 subpillar scores and P3 subpillar scores
coherenceMultiplier = 0.85 + (coherence × 0.30)  // range [0.85, 1.15]
FinalScore × = coherenceMultiplier
```

This continuously rewards confirmation (all pillars agree) and penalizes contradiction (pillar divergence) rather than using only a step function.

```
conflict = abs(Pillar2Score - Pillar3Score)
if conflict > 0.35:
    Flag for manual review
    Add "conflicting signals" annotation
    Do NOT suppress score — let user decide
```

---

## Leaf Count Summary

| Pillar | Subpillars | Leaves |
|--------|-----------|--------|
| 1. Foundation | 6 | 53 |
| 2. Current Signal | 11 | 81 |
| 3. Signal Momentum | 11 | 111 |
| 4. Relative Positioning | 4 | 36 |
| **Total** | **32** | **281** |

---

## Performance Considerations

### Computation Strategy

1. **Daily batch scoring** (not real-time): Score all active stocks once per day after sync completes
2. **Leaf independence**: Each leaf computes in isolation — no cross-leaf dependencies within the same pillar (Pillar 4.4 depends on Pillar 1–3 scores, so compute Pillars 1–3 first, then 4)
3. **Null propagation**: Missing data → null leaf → excluded from subpillar aggregation (re-weight remaining leaves)
4. **Caching**: Pillar 1 (Foundation) changes quarterly — cache and only recompute when new QuarterlyRatios arrive
5. **Subpillar pre-aggregation**: Store subpillar scores, not just final pillar score — enables debugging and explanation

### Data Access Pattern

| Data need | Strategy |
|---|---|
| Latest row per table per stock | Single query with `MAX(Date)` group by or `OrderByDescending.First()` |
| Time series lookback (e.g., "28 days ago") | Query rows in date range, take first ≤ target date |
| Percentile within universe | Compute all stock values first, then rank (in-memory sort) |
| Sector comparison | Group by IndustryId → sector mapping, compute per group |

### Expected Execution Time Budget (per stock, per scoring run)

| Phase | Expected | Notes |
|---|---|---|
| Load all data for stock | ~5ms | Single round-trip with includes or projection |
| Compute Pillar 1 (50 leaves) | ~1ms | Pure math on loaded data |
| Compute Pillar 2 (72 leaves) | ~1ms | Pure math |
| Compute Pillar 3 (107 leaves) | ~2ms | More lookbacks but still in-memory |
| Compute Pillar 4 (36 leaves) | ~1ms | Needs universe data (pre-loaded) |
| Conviction Gate | <1ms | Simple conditionals |
| **Total per stock** | **~10ms** | |
| **Universe (200 stocks)** | **~2 seconds** | Plus initial data load |

### Optimization: Pre-load Strategy

Load ALL stocks' data for the scoring run in one batch:
1. Query all latest QuarterlyRatios (one query)
2. Query all consensus snapshots for last 90 days (one query)
3. Query all analyst ratings for last 180 days (one query)
4. etc.

Then score in-memory. This avoids 200 × N queries.

---

## Testing Strategy

### Per-Leaf Unit Tests

Each leaf gets a test that verifies:
1. **Happy path**: Known input → expected normalized output
2. **Null handling**: Missing data → returns null (not 0)
3. **Boundary conditions**: Input at min/max of normalization curve
4. **Edge cases**: Zero denominators, negative values where unexpected

### Per-Subpillar Integration Tests

1. All leaves within subpillar compute without error given realistic data
2. Null leaves are correctly excluded from aggregation
3. Subpillar score is in [0, 1] range

### Pillar-Level Smoke Tests

1. Stock with all-positive signals → score > 0.7
2. Stock with all-negative signals → score < 0.3
3. Stock with mixed signals → score near 0.5
4. Stock with mostly null data → still produces a score (from available leaves)

### Conviction Gate Tests

1. Low foundation + high momentum → capped final score
2. Many aligned subpillars → boosted score
3. Risk conditions active → dampened score
4. Conflicting pillars → flag raised

---

## Appendix: Normalization Function Reference

### Sigmoid(x, midpoint, steepness)
```
score = 1 / (1 + exp(-steepness * (x - midpoint)))
```
- At `x = midpoint`: score = 0.5
- Higher steepness = sharper transition
- Always outputs (0, 1)

### Curve(x, min, max)
```
score = clamp((x - min) / (max - min), 0, 1)
```
- Linear interpolation between min and max
- Below min = 0, above max = 1

### InverseSigmoid(x, midpoint, steepness)
```
score = 1 - Sigmoid(x, midpoint, steepness)
```
- Lower values = higher score

### Percentile(x, universe)
```
score = count(universe where value < x) / count(universe)
```
- Relative to all stocks being scored in this run
- Re-computed each scoring run
