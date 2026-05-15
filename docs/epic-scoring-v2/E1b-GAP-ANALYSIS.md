# E-1b: Gap Analysis — Old Engine Signals Missing from v2

## Purpose

This document identifies signals from the legacy/ring/four-pillar engines that are **NOT present** in the v2 `LEAF-SPECIFICATION.md` (265 leaves). These are candidates for inclusion before we abandon the old engines.

---

## 🟢 HIGH VALUE — Recommend Adding to v2

### 1. PT Purity Discount
**Source:** `StockScoringEngine.cs` — `ComputePtPurityDiscount`  
**What it does:** Discounts analyst upside when the "upside" grew because price dropped, not because analysts raised targets. Prevents false buy signals after price crashes.  
**Formula:** `purity = 1 - (priceDropContribution / totalUpsideGrowth)`  
**Why valuable:** Without this, a stock crashing 40% while analysts haven't updated looks like "great upside" — this is a trap. This signal has real alpha.  
**v2 placement:** Conviction Gate — quality filter on Subpillar 2.2 (Price Target) leaves.

### 2. Earnings Risk Penalty (Pre-Earnings Taper)
**Source:** `StockScoringEngine.cs` — applied in `Compute()`  
**What it does:** Quadratic taper reducing score as earnings date approaches. Discounted by beat streak (proven beaters keep full score — pre-earnings IS their setup).  
**Formula:** `penalty = (daysUntilEarnings / windowDays)² × (1 - beatStreakDiscount)`  
**Why valuable:** Binary events (earnings) introduce asymmetric risk. Stocks without beat track records should be penalized near earnings. Proven beaters should NOT be.  
**v2 placement:** Conviction Gate — new Gate 5: "Earnings Proximity" modifier.

### 3. EPS Dispersion Multiplier
**Source:** `StockScoringEngine.cs` — modifies beat streak leaf  
**What it does:** When analyst EPS estimates are tightly clustered (low std dev), beats are more meaningful. When estimates are widely dispersed, beats are less reliable.  
**Formula:** `dispersion = 1 - clamp(stddev/avg, 0, 0.4) × 1.5` → range [0.6, 1.2]  
**Why valuable:** A "beat" against a consensus of 5 tightly-clustered estimates is far more bullish than against a wild range of guesses. This is signal quality information.  
**v2 placement:** Foundation / Subpillar 1.1 — new leaf "EPS Estimate Confidence" (1.1.13), OR as a quality multiplier on 1.1.1–1.1.6.

### 4. Options Sentiment (Put/Call Ratio)
**Source:** `StockScoringEngine.cs` — `ComputeOptionsSentimentScore`  
**What it does:** Scores the 5-day average P/C ratio with a ±0.15 trend bonus (falling P/C = calls gaining = bullish pre-catalyst positioning by smart money).  
**Data table:** `TipRanksOptionsActivity`  
**Why valuable:** Options flow is one of the strongest leading indicators. Smart money positions via calls days before catalysts. COMPLETELY absent from v2 spec.  
**v2 placement:**  
- Current Signal: new Subpillar 2.10 "Options Flow" with leaves:
  - 2.10.1: Put/Call ratio level (5d avg, inverse)
  - 2.10.2: Call volume ratio (calls / total volume)
  - 2.10.3: Options volume relative to average
- Signal Momentum: new Subpillar 3.11 "Options Momentum" with leaves:
  - 3.11.1: P/C ratio decline (7d vs prior 7d)
  - 3.11.2: Call volume surge (5d / 20d avg)
  - 3.11.3: Options activity spike (total volume vs average)

### 5. Investor Holding Changes (7d/30d)
**Source:** `FactorRingEngine.cs` — SmartMoney bridge, `NormaliseInvestorFlow`  
**What it does:** TipRanks tracks aggregated investor portfolio changes at 7-day and 30-day windows. Positive = retail/institutional investors adding positions.  
**Data fields:** `TipRanksRating.InvestorChange7Days`, `InvestorChange30Days`  
**Why valuable:** Crowd-wisdom signal. When thousands of tracked investors increase holdings simultaneously, it's a demand signal that often precedes price movement.  
**v2 placement:**  
- Current Signal → Subpillar 2.6 or new 2.10: "Investor holding level" (blend 7d×0.6 + 30d×0.4)
- Signal Momentum: could derive from delta between consecutive snapshots

### 6. Insider Size Signal (Net Buy Value / Market Cap)
**Source:** `StockScoringEngine.cs` — `ComputeInsiderActivityDimension`  
**What it does:** Normalizes insider purchase dollar value by market cap so a $2M buy in a $500M company scores higher than $2M in a $50B company.  
**Why valuable:** Absolute dollar conviction. An insider buying 0.5% of the company is an enormously stronger signal than buying 0.001%.  
**v2 placement:** Current Signal / Subpillar 2.4 — new leaf 2.4.10: "Buy value as % of market cap (90d)"

### 7. Recency-Weighted Insider Flow (Exponential Decay)
**Source:** `StockScoringEngine.cs` — 45d halflife exponential weighting  
**What it does:** Weights each transaction by `exp(-daysOld / 45)` so a buy last week dominates over a buy 10 weeks ago. More recent = more actionable.  
**Why valuable:** v2 has binary "recent insider buy (14d/30d)" signals but NOT a continuous recency-weighted aggregate. The exponential decay captures the full information without artificial cutoffs.  
**v2 placement:** Current Signal / Subpillar 2.4 — replace or augment 2.4.6/2.4.7 with continuous "Recency-weighted insider flow score" (2.4.10 or 2.4.11)

### 8. Overextension Detection (RSI + Standard Deviation)
**Source:** `StockScoringEngine.cs` — `EvaluateOverextension` in SellAnalysis  
**What it does:** Flags when RSI > 75 AND price > 2σ above 50d MA. This is a mean-reversion risk signal.  
**Why valuable:** Stocks that are overextended have poor near-term forward returns regardless of quality. This should REDUCE conviction score.  
**v2 placement:** Conviction Gate — Gate 3 Risk Dampening: add "Overextension: RSI > 75 AND price > 2σ above 50d MA → × 0.90"

### 9. Volume Divergence (Price Highs + Volume Decline)
**Source:** `StockScoringEngine.cs` — `EvaluateVolumeDivergence`  
**What it does:** Detects when price makes new highs but volume is declining 20%+ (last 5d vs prior 15d). Classic distribution signal.  
**Why valuable:** Wyckoff distribution. Smart money distributing to retail at the top. One of the most reliable exit signals.  
**v2 placement:** Conviction Gate — Gate 3 Risk Dampening: add "Volume divergence: price at highs with volume -20% → × 0.90"

### 10. Coherence Bridge (Continuous Cross-Pillar Multiplier)
**Source:** `FactorRingEngine.cs` — `ComputeCoherenceBridge`  
**What it does:** Continuous multiplier [0.70–1.15] based on cross-pillar agreement/contradiction. Confirmation rewards, contradiction penalizes.  
**Why valuable:** v2's Conviction Gate has binary conflict flag (Gate 4) but NOT a continuous reward for confirmation. Stocks where ALL pillars agree should score higher than just the sum of parts.  
**v2 placement:** Conviction Gate — replace/enhance Gate 2 (Confluence Boost) with a continuous coherence multiplier rather than step function.

---

## 🟡 MEDIUM VALUE — Consider Adding

### 11. Asymmetric Buy Ratio Formula
**Source:** `StockScoringEngine.cs` — `AsymmetricBuyRatio`  
**What it does:** Sell ratings penalized 2× relative to buys in the ratio calculation. Coverage discounted by `sqrt(total/12)`.  
**v2 status:** v2 has Buy Dominance (2.1.5/2.1.6) and Sell Absence (2.1.7/2.1.8) as separate leaves. These capture the same information differently but less elegantly.  
**Decision:** The decomposition into separate leaves is arguably better for transparency. **Skip** — already covered.

### 12. Analyst Quality Score (SR × AR Combined)
**Source:** `StockScoringEngine.cs` — `ComputeAnalystQualityScore`  
**What it does:** Single composite from success rate and average return per analyst.  
**v2 status:** v2 has quality-weighted consensus (2.1.9, 2.1.10) which weights by SR and AR separately.  
**Decision:** v2 approach is better (separates signals). **Skip** — already covered via 2.1.9/2.1.10.

### 13. TopAnalystPick (Binary High-Conviction Signal)
**Source:** `StockScoringEngine.cs` — `ComputeIsTopAnalystPick`  
**What it does:** Boolean: at least one top-quality analyst issued a buy within N days.  
**Why valuable:** Simple, interpretable, actionable. Good for dashboard display.  
**v2 placement:** Could be a Conviction Gate condition or a UI-only derivation. Not needed as a scoring leaf — already captured by 2.1.6 (top-analyst buy dominance).  
**Decision:** Derive from existing leaves at display time. **Skip from scoring.**

### 14. ActionType Weighting (Informative vs Uninformative Transactions)
**Source:** `StockScoringEngine.cs` — `ActionTypeWeight`  
**What it does:** Graduated weighting: InformativeBuy=1.0, UninformativeBuy=0.6, InformativeSell=1.0, UninformativeSell=0.3.  
**v2 status:** v2 has "Informative buy ratio" (2.4.3) and "Informative dollar buy dominance" (2.4.5) which capture this concept.  
**Decision:** The graduated weight system is more nuanced than binary informative/not. **Consider** embedding the weight formula inside the v2 leaf computation for 2.4.1–2.4.5 rather than adding new leaves.

### 15. ForwardMomentumScore Convergence Premium
**Source:** `FactorRingEngine.cs` — `ComputeForwardMomentumScore`  
**What it does:** When ≥4 of 7 forward-signal types are all positive simultaneously, applies a convergence bonus (up to +10 pts).  
**v2 status:** Gate 2 (Confluence Boost) counts aligned subpillars across P2+P3, which is similar but broader.  
**Decision:** Gate 2 already captures this. The v2 version is better (counts across more signals). **Skip.**

### 16. SellAnalysis Conditions (11 Independent Evaluations)
**Source:** `StockScoringEngine.cs` — `ComputeSellAnalysis`  
**What it does:** 11 conditions: ThesisCollapsed, ScoreDropVelocity, RelativeUnderperformance, UpsideExhausted, Below50dMA, PriceDrop7d, ConsecutiveDownDays, Overextension, VolumeDivergence, InsiderSellingCluster, EstimateCut.  
**v2 status:** Some covered by Gate 3 Risk Dampening. Others (#8, #9 above) recommended for addition.  
**Remaining uncovered:**
- **ScoreDropVelocity** — score velocity concept requires Score History (Phase 3). Will come naturally.
- **ConsecutiveDownDays** — too noisy as an isolated signal. Captured by momentum leaves.
- **Below50dMA** — captured by Technical Position leaf 2.9.2 (below SMA50 = low score).
- **EstimateCut** — captured by 3.2.3/3.2.4 (PT revision direction). Already in v2.
- **InsiderSellingCluster** — add to Gate 3 (already recommended in original spec).
**Decision:** Items #8 and #9 above already recommended. Rest is covered. **Skip remainder.**

---

## 🔴 LOW VALUE — Do Not Add

### 17. ProfileScores (Compounder/Catalyst/Momentum)
Secondary weighted composites of existing dimensions. These are **presentation-layer** concerns, not scoring signals. Derive from v2 pillar scores at display time.

### 18. InvestmentProfile Classification
Derived boolean classifications (LongTerm/MediumTerm/QuickWin/Diamond/Squeeze/Exit). Same as #17 — derive post-scoring from v2 pillar scores using configurable thresholds.

### 19. StretchOverallScore
Calibration function. If needed, apply to final v2 score. Not a signal.

### 20. Income Dimension (DividendYield/Stability/PayoutSustainability)
Already captured in v2 as Subpillar 1.6 (Shareholder Returns) with 8 leaves including dividend yield, consistency, and growth.

---

## Summary of Recommendations

| # | Signal | Action | v2 Location |
|---|--------|--------|-------------|
| 1 | PT Purity Discount | **ADD** | Gate — quality filter on PT leaves |
| 2 | Earnings Risk Penalty | **ADD** | Gate 5 — Earnings Proximity |
| 3 | EPS Dispersion Multiplier | **ADD** | Leaf 1.1.13 or multiplier on 1.1.1–6 |
| 4 | Options Sentiment | **ADD** | New subpillars 2.10 + 3.11 |
| 5 | Investor Holding Changes | **ADD** | Leaf in 2.6 or 2.10 + momentum variant |
| 6 | Insider Size Signal | **ADD** | Leaf 2.4.10 |
| 7 | Recency-Weighted Insider Flow | **ADD** | Leaf 2.4.11 (continuous, replaces binary) |
| 8 | Overextension Detection | **ADD** | Gate 3 risk dampening |
| 9 | Volume Divergence | **ADD** | Gate 3 risk dampening |
| 10 | Coherence Bridge | **ENHANCE** | Upgrade Gate 2 to continuous multiplier |
| 11 | Asymmetric Buy Ratio | Skip | Covered by 2.1.5–2.1.8 |
| 12 | Analyst Quality Score | Skip | Covered by 2.1.9/2.1.10 |
| 13 | TopAnalystPick | Skip | Derive from 2.1.6 at display time |
| 14 | ActionType Weighting | Consider | Embed in 2.4.x computation formulas |
| 15 | Convergence Premium | Skip | Covered by Gate 2 |
| 16 | SellAnalysis (remaining) | Skip | Covered by existing v2 leaves/gates |
| 17–20 | Profiles/Classification/Calibration/Income | Skip | Presentation-layer or already covered |

---

## Proposed Additions to LEAF-SPECIFICATION.md

### New Subpillar 2.10: Options Flow (Current)

| # | Leaf | Computation | Normalization |
|---|------|-------------|---------------|
| 2.10.1 | Put/Call ratio (5d avg, inverse) | 1 − Avg(PutCallRatio, last 5d) clamped [0,2] / 2 | Direct (0–1) |
| 2.10.2 | Call dominance ratio | Avg(CallVolume / TotalVolume) last 5d | Direct (0–1) |
| 2.10.3 | Options volume vs average | Sum(TotalVolume last 5d) / Avg(5d volume over 20d) | Sigmoid(x, 1.5, 2) |

### New Subpillar 3.11: Options Momentum

| # | Leaf | Computation | Normalization |
|---|------|-------------|---------------|
| 3.11.1 | P/C ratio decline (7d) | Avg P/C(prior 7d) − Avg P/C(latest 7d) | Sigmoid(x, 0, 8) |
| 3.11.2 | P/C ratio decline (14d) | Avg P/C(14–28d ago) − Avg P/C(last 14d) | Sigmoid(x, 0, 6) |
| 3.11.3 | Call volume surge (5d vs 20d) | Avg call volume last 5d / Avg last 20d | Sigmoid(x, 1.5, 2) |
| 3.11.4 | Smart positioning (P/C declining + volume rising) | Both 3.11.1 > 0.6 AND 2.10.3 > 0.6 | Combined min() |

### New Leaves in Existing Subpillars

| # | Leaf | Location | Computation |
|---|------|----------|-------------|
| 1.1.13 | EPS estimate confidence | Subpillar 1.1 | 1 − clamp(stddev(estimates) / avg(estimates), 0, 0.4) |
| 2.4.10 | Insider buy value / market cap | Subpillar 2.4 | Sum(BuyAmount 90d) / MarketCap |
| 2.4.11 | Recency-weighted flow score | Subpillar 2.4 | Σ(shares × exp(-daysOld/45) × actionWeight) buy / (buy+sell) |
| 2.10.4 | Investor holding change (7d/30d blend) | Subpillar 2.10 | InvestorChange7D×0.6 + InvestorChange30D×0.4, normalized |

### Conviction Gate Additions

**Gate 3 — Additional Risk Dampening rows:**

| Risk condition | Source | Penalty |
|---|---|---|
| Overextension (RSI > 75 AND price > 2σ above 50d MA) | FinvizSnapshot + StockPrices | × 0.90 |
| Volume divergence (price at 5d highs, volume −20% vs prior 15d) | StockPrices | × 0.92 |
| Upside exhausted (price > consensus PT) | Derived from PT leaves | × 0.88 |

**Gate 5 — Earnings Proximity (NEW):**

```
if daysUntilEarnings ≤ earningsWindow:
    earningsFactor = (daysUntilEarnings / earningsWindow)²
    beatStreakDiscount = clamp(epsBeatStreak / requiredStreak, 0, 1)
    penalty = earningsFactor × (1 − beatStreakDiscount)
    FinalScore × = (1 − penalty × maxEarningsPenalty)
```
- `earningsWindow` = 14 days (configurable)
- `requiredStreak` = 3 (configurable)
- `maxEarningsPenalty` = 0.12 (max 12% reduction)
- Proven beaters (streak ≥ 3) are NOT penalized — pre-earnings IS their setup.

**Gate 2 — Upgrade to Continuous Coherence:**

Replace step function with:
```
coherence = correlate direction of P2 subpillars with P3 subpillars
coherenceMultiplier = 0.85 + (coherence × 0.30)  // range [0.85, 1.15]
```
This rewards confirmation continuously and penalizes contradiction smoothly.

**PT Purity — Quality filter on Subpillar 2.2:**

```
for each PT upside leaf in 2.2:
    if priceChange(90d) < −10%:
        ptChange = avgPT(now) − avgPT(90d ago)
        if ptChange ≈ 0 (analysts didn't move):
            purityDiscount = max(0.5, 1 − abs(priceChange) × 0.8)
            leafScore × = purityDiscount
```
This ensures upside from price crash (not analyst raise) is discounted.

---

## Updated Leaf Count

| Component | Original | Added | New Total |
|-----------|----------|-------|-----------|
| Pillar 1 | 50 | 1 | 51 |
| Pillar 2 | 72 | 8 | 80 |
| Pillar 3 | 107 | 4 | 111 |
| Pillar 4 | 36 | 0 | 36 |
| Conviction Gate | 4 gates | +1 gate, +3 risk rows, enhancements | 5 gates |
| **Total leaves** | **265** | **13** | **278** |
