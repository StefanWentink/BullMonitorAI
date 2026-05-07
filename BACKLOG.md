# BullMonitor Backlog

Items parked for later pickup. Ordered roughly by impact.

---

## 🟢 Active Sprint — Pillar Band Widening & Signal Depth

### S1. Timing Pillar — Score Delta Signals (Zacks + SmartScore)
**Problem**: Timing range 17–57 because leaves use step functions and ignore trajectory.
- [ ] Add `ZacksRankDelta` leaf: week-over-week AND month-over-month rank change with recency decay.
  - A "dip recovery" (back to where it was 3 weeks ago) scores lower than a fresh improvement.
  - Continuous scoring: −2 rank improvement in 1 week = 95, −1 in 1 week = 70, no change = 40, worsening = 10.
- [ ] Replace SmartScoreChange 5-step function with continuous sigmoid.
  - Compare current vs 7d ago AND vs 21d ago: `recentDelta * 0.6 + trendDelta * 0.4`.
  - Penalize "recovered from dip" vs "fresh breakout" differently.
- [ ] Both go into **SentimentShift** sub-pillar.

### S2. Timing Pillar — Conviction Momentum (Best Analyst Trend)
- [ ] Add `ConvictionMomentum` leaf: delta of best-analyst Buy% over 14d and 28d.
  - A stock going 40%→80% top-analyst Buy in 2 weeks = 95 (massive signal).
  - Flat or declining = 20.
- [ ] Goes into **FreshCatalysts** or as a new Timing sub-pillar.

### S3. Timing Pillar — Insider Sell Pressure
- [ ] Add `InsiderSellPressure` leaf: distinct sellers × volume × recency decay (mirrors buy logic).
  - 3+ distinct sellers in 30d = score 10 (strong warning).
  - 0 sellers = score 80 (neutral/positive).
  - Goes into **SentimentShift** sub-pillar (replaces weight from SmartScoreChange).

### S4. Timing Pillar — Price Pattern Recognition
- [ ] Add `HigherLowPattern` leaf: detect higher-low sequence in last 20 trading days.
  - 3+ consecutive higher lows = 90 (bullish structure forming).
  - Lower lows = 15 (breakdown).
  - Consolidation (flat) = 50.
- [ ] Goes into **PriceLagDetection** sub-pillar.

### S5. Foundation Pillar — Widen Ceiling Past 68
- [ ] Add `RevenueGrowthRate` leaf (absolute YoY growth rate, not just trend) to QuarterlyMomentum.
- [ ] Adjust Profitability curves: GrossMargin/ROE scoring is too flat at the top.
  - Top-decile profitability (ROE > 30%, Gross Margin > 60%) should score 95+, currently caps ~70.

### S6. Trajectory Pillar — Lower the 48 Floor
- [ ] Make EstimateRevisions return 0–10 when estimates are actively declining (currently floors ~40).
- [ ] Add `InstitutionalMomentum` leaf: change in institutional ownership % over 90d.
- [ ] EarningsProof: DualBeatStreak 0 beats should score 5, not 0 (complete absence is still data).

### S7. Environment Pillar — Upper Band Compression
- [ ] Widen RiskLevel RSI sweet zone: currently 45–60 = 100, too generous.
  - New: 48–55 = 100 (tighter sweet zone), 40–48 = 85, 55–62 = 85.
- [ ] AccumulationLine placeholder (currently null) → implement simple A/D ratio from price+volume.

---

## 🟡 Queued — Signal Quality & Trustworthiness

### Q0a. PriceLag Context Guard — Suppress on Active Decline
**Problem**: PriceLag sub-pillar (70% of leaves) fires strongly on a declining stock, interpreting breakdown as "opportunity." 3 of 4 leaves (PtGapWidening, UpsideExpanding, InstBuyingFlat) score 85-100 when price drops — only HigherLowPattern catches the contradiction.
- [ ] Add **distribution-day gate**: count days in last 10 where close < prior close AND volume > 20d average volume.
- [ ] If distribution days ≥ 4 → suppress PriceLag (return null or floor at 15).
- [ ] This distinguishes "price lagging fundamentals" (healthy divergence) from "price breaking down" (unhealthy denial).
- [ ] Consider also gating on weekly return < −5% as secondary suppression.

### Q0b. ScoreVelocity28d — Misleading Metric
**Problem**: UI shows "28d velocity" but it's just `currentScore − scoreFromSnapshot28dAgo` — a raw point delta, not a rate. Traditional/mining stocks score artificially high because (a) first-score artifacts inflate delta, (b) stable fundamentals mean any data refresh creates a jump.
- [ ] Rename UI label → "Score Δ 28d" (honest label, no "velocity" implication).
- [ ] Gate: require ≥ 2 historical snapshots before reporting velocity (eliminates first-score artifacts).
- [ ] Consider normalising to per-day rate (`delta / actualDaysBetween`) for FactorRing's ScoreVelocity20D leaf.
- [ ] Document what the number actually means in tooltip: "Change in overall score vs 28 days ago."

---

## 🟡 Queued — Sync Performance & Architecture

### Q1. Sync Staleness Bug — Stocks Restarting Instead of Skipping
- [ ] Investigate `GetAlreadySyncedAsync` / `MinFreshDate` logic per provider
- [ ] Add diagnostic logging to identify which stocks are NOT being skipped
- [ ] Profile sync endpoint timing

### Q2. Separate Sync Worker API (Aspire)
- [ ] Create `BullMonitor.SyncWorker` project (Minimal API, sync endpoints only)
- [ ] Move sync endpoints from `BullMonitor.Api` to SyncWorker
- [ ] Register in AppHost as separate Aspire resource

### Q3. General Sync Performance Audit
- [ ] Profile `UpdateAllLatestPrices` for N+1 queries
- [ ] Review `Parallel.ForEachAsync` degree optimization
- [ ] Batch DB operations in `SyncOne`

---

## 🟠 Queued — Stock Narrative & Sell Signals

### Q4. StockNarrativeEngine (Replace Strengths/Warnings)
- [ ] Create `StockNarrativeEngine` (static, pure) in `BullMonitor.Data.Analysis`
- [ ] Generate categorized narrative items: Strengths, Concerns, Catalysts, Key Metrics
- [ ] Natural language: "Revenue grew 23% YoY while margins expanded — rare combination"
- [ ] Each item: category, headline, detail, severity

### Q5. Dashboard — Wire MyPortfolio Panel
- [ ] Investigate why MyPortfolio panel never loads
- [ ] Show active sell signals per position
- [ ] Show overall portfolio health summary

---

## 🔵 Queued — ML Models

### Q6. Model Consolidation (Done in registry — ✅ 27→17 strategies)
### Q7. DrawdownRisk + ConvictionDecay models (✅ Strategies created, need training data pipeline)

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
