# BullMonitor Backlog

Items parked for later pickup. Ordered roughly by impact.

---

## High Impact

### 1. Sector-Relative Scoring
Add `SectorPercentile` to `StockSummaryResult` — computed during `GetRankedStocks` by grouping stocks by sector and ranking within each group. Answers "is this the best semiconductor right now?" without requiring a separate endpoint.

### 2. Historical Backtest
Use StockScoreHistory to simulate: "if I bought every Diamond stock at signal and sold on ExitSignal, what's my annualised return?" Validates the scoring philosophy empirically. Could be a simple endpoint returning CAGR, Sharpe, max drawdown.

### 3. Score Stability Indicator
Standard deviation of OverallScore over the last 20 snapshots (data already available via `GetRecentWindowAllAsync`). High volatility = thesis uncertainty. Low volatility + high score = high-conviction compounder. Add `ScoreStability` to `StockSummaryResult`.

### 4. Earnings Countdown / Earnings Watch Panel
Stocks approaching earnings (DaysUntilEarnings ≤ 7) with high EpsBeatStreak deserve a dedicated filtered endpoint. Data already exists — purely a presentation endpoint.

### 5. Price Alert / Notification Integration
When SellAnalysis flips to "Sell" or `SellConviction` hits High, push notification (SignalR or email). Turns passive dashboard into active advisor.

---

## Medium Impact

### 6. Multi-Currency P&L
Portfolio positions are USD-denominated. Add FX conversion using ECB daily EUR/USD rate for accurate EUR-based P&L.

### 7. Watchlist with Entry Targets
"I want MU but only below $100." Store target price per symbol, surface alert when price crosses down. Simple entity + endpoint.

### 8. Foundation Score Calibration (Optional)
Consider reducing `ValuationFloor` weight within Foundation cross-cut from 20% to 10–12%, redistributing to ProfitabilityPower + CompoundingGrowth. Would raise ceiling for high-quality growth stocks. Trade-off: Foundation becomes less defensive.

---

## Frontend

### 9. Insights Panel Reorganization
Backend already emits `StockInsightItem.Type` = "foundation" / "opportunity" / "risk". Frontend should embed these within their respective Foundation Analysis and Opportunity Analysis panels, removing the standalone "Strengths & Weaknesses" panel.

### 10. Score History Graph — Additional Series
Endpoint now returns `MomentumScore`, `FundamentalScore`, `GrowthScore` alongside Overall/Foundation/Opportunity. Add 3 new chart series (toggleable) to the Angular component.

### 11. Portfolio Dashboard — Qualifying Alternatives Badge
`GET /api/portfolio/switch-opportunities` returns `QualifyingAlternativeCount` + `SellConviction` per held position. Display as colored badge: ≥10 = red, ≥5 = orange, <5 = default.

---

## Phase 5 — ML

### 12. Train ML Models
`MlForwardMomentumContributor` ensemble is scaffolded (10 model slots, AUC targets documented). Need to:
1. Export training data from StockScoreHistory + price returns
2. Train `.zip` models via ML.NET CLI or notebook
3. Place in configured model path

Feature vector: 9 ring sub-node scores (already normalized 0–100). EDGAR/Finviz raw values are redundant unless model accuracy plateaus — then add 3–4 supplementary features (EV/EBITDA, RevenueGrowthYoY, RSI14, ShortInterestPercent) as v2.
