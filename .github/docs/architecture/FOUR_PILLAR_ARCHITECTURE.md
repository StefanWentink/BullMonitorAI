# Four-Pillar Scoring Architecture

## Design Philosophy

The system answers two critical questions for active portfolio management:
1. **"What should I buy now?"**
2. **"What should I replace now, and with what?"**

To answer these, we need four independent dimensions that together capture:
- Business quality (Foundation)
- Recognition of improvement (Trajectory)  
- Actionable edges (Timing)
- Market environment (Environment)

---

## The Four Pillars

### Foundation — "Is this a business worth owning?"

**Purpose**: Measures intrinsic business quality and financial stability.  
**Time Horizon**: Quarters to years  
**Update Frequency**: Quarterly (10-K/10-Q filings)  
**Use Case**: Position sizing — higher Foundation = larger position, lower = smaller or skip

#### Sub-Pillars (4 × 25% each):

1. **Profitability**
   - Gross margin (latest EDGAR annual)
   - Net margin (latest EDGAR annual)
   - ROE (TTM from EDGAR)
   - Operating margin (Finviz — more current)

2. **Financial Health**
   - Piotroski F-Score (0-9)
   - Debt trend (YoY net debt change)
   - Current ratio (liquidity)
   - Interest coverage (EBIT / interest)
   - Earnings quality (OCF / Net Income ratio)

3. **Competitive Position**
   - Gross margin trend (5Y OLS slope)
   - R&D intensity (R&D / Revenue)
   - SGA leverage trend (SGA/Revenue slope)
   - Dilution rate (YoY share count change)
   - SBC-adjusted FCF margin

4. **Quarterly Momentum**
   - Net margin slope (8 quarters)
   - FCF trend (8 quarters)
   - ROE trend (6 quarters)
   - Revenue growth acceleration (6 quarters YoY)

**Sources**: EDGAR (primary), Finviz (operating margin only)

**Interpretation**:
- 80+: Fortress business (MSFT, AAPL)
- 60-79: Quality compounder (holds through volatility)
- 40-59: Average business (requires better Trajectory/Timing to own)
- 20-39: Cyclical or turnaround (only if Trajectory is stellar)
- <20: Distressed (avoid unless special situation)

---

### Trajectory — "Is improvement being recognized?"

**Purpose**: Measures whether smart observers (analysts, institutions) are noticing business improvement.  
**Time Horizon**: Weeks to months  
**Update Frequency**: Weekly (estimate revisions, institutional 13F filings)  
**Use Case**: This is the **alpha engine** — high Trajectory = returns ahead as market catches up

#### Sub-Pillars:

1. **Estimate Revisions (30%)**
   - Zacks rank direction (1→2 = negative, 3→1 = positive)
   - EPS estimate revision % (30-day change)
   - PT revision velocity (90-day OLS slope)
   - Analyst upside gap (consensus PT vs. current price)

2. **Earnings Proof (25%)**
   - EPS beat streak (consecutive quarters)
   - Revenue beat streak
   - Latest EPS surprise magnitude
   - EPS surprise acceleration (trend improving)

3. **Institutional Recognition (25%)**
   - Hedge fund accumulation (13F quarterly trend)
   - Institutional ownership change (QoQ)
   - Investor flow (TipRanks 7d + 30d weighted)
   - SmartScore level + recent change

4. **Smart Money Positioning (20%)**
   - Best analyst ratio (top-rated analysts only)
   - Insider cluster signal (3+ distinct buyers, 90d)
   - Options flow sentiment (P/C ratio trend)
   - Short interest trend (covering = bullish signal)

**Sources**: Zacks, TipRanks, FINRA, SEC insider filings

**Interpretation**:
- 80+: Strong recognition (estimates rising, funds accumulating)
- 60-79: Building momentum (positive but not explosive)
- 40-59: Neutral (market is aware but uncommitted)
- 20-39: Losing recognition (estimates flat/down, funds selling)
- <20: Negative surprise cycle (avoid)

---

### Timing — "Is there an unpriced catalyst RIGHT NOW?"

**Purpose**: Detects fresh, actionable informational edges with short expiration windows.  
**Time Horizon**: Days  
**Update Frequency**: Daily  
**Use Case**: Entry timing — high Timing = edge exists NOW, low = wait or no edge

#### Sub-Pillars:

1. **Fresh Catalysts (40%)**
   - PT revision burst (14-day spike in revisions)
   - Recent insider buy (days since + size as % of market cap)
   - Consensus drift acceleration (30d buy-ratio slope)
   - Post-earnings surprise (<14 days, PEAD window active)

2. **Sentiment Shift (30%)**
   - News sentiment (positive, recency-weighted)
   - Blogger sentiment rising
   - SmartScore just jumped (level change last 7 days)
   - Analyst rating upgrade (<30 days)

3. **Price Lag Detection (30%)**
   - Price vs. PT gap widening (PT rose, price didn't)
   - Analyst upside expanding (not just level, but rate of change)
   - Institutional buying visible but price flat
   - Post-earnings drift opportunity (beat + price hasn't moved)

**Sources**: TipRanks (PT/ratings), Zacks (earnings dates), SEC (insider filings), news feeds

**Interpretation**:
- 80+: Strong edge (fresh catalyst, price hasn't reacted)
- 60-79: Moderate edge (some signals, act soon)
- 40-59: No clear edge (neutral timing)
- 20-39: Edge fading (signals are stale or price already moved)
- <20: Negative signals (insiders selling, PTs cut recently)

---

### Environment — "Is the market structure supportive?"

**Purpose**: Measures technical health and market environment risk/support.  
**Time Horizon**: Days to weeks  
**Update Frequency**: Daily  
**Use Case**: Veto power — even perfect Foundation/Trajectory/Timing can fail in hostile environment

#### Sub-Pillars:

1. **Trend Health (40%)**
   - RS Rating (cross-sectional momentum percentile 1-100)
   - SMA alignment (price vs. 20/50/200 SMA, all trending same direction)
   - Multi-frame return (1M × 50% + 3M × 35% + 6M × 15%)
   - 52W high proximity (within 5% = breakout zone OR exhaustion — context-aware)

2. **Volume Dynamics (35%)**
   - Relative volume on up days (buying pressure)
   - Distribution day count (inverse — fewer days = better)
   - Short volume trend (SVR5 vs SVR20 — shorts covering = supportive)
   - Accumulation/distribution line (volume-weighted price action)

3. **Risk Level (25%)**
   - RSI zone scoring (40-65 ideal = high; >75 overbought = low)
   - Overextension signal count (from ConvictionModifiers — inverse)
   - Proximity to 52W high (< 3% = potential exhaustion risk)
   - Volatility regime (ATR relative to 50d average — high vol = lower score)

**Sources**: Finviz (RSI, SMA, 52W, volume), FINRA (short volume), computed (RS Rating, distribution days)

**Interpretation**:
- 80+: Tailwind (strong trend, healthy volume, low risk)
- 60-79: Supportive (uptrend intact, no major red flags)
- 40-59: Neutral (choppy or sideways)
- 20-39: Headwind (weak trend, distribution visible)
- <20: Hostile (overextended, distribution, broken trend)

**Key**: Environment is the only pillar that can DROP sharply in days (distribution spike, RSI spikes to 80). This is your DAVE at 485 detector.

---

## ConvictionScore Formula

```
ConvictionScore = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor

where:
  EnvironmentMultiplier = 0.5 + (Environment / 100) × 0.7     → ranges 0.5 to 1.2
  TimingBoost           = 0.9 + (Timing / 100) × 0.3          → ranges 0.9 to 1.2
  FoundationFloor       = max(0.7, min(1.0, Foundation / 50)) → ranges 0.7 to 1.0
```

### Why This Formula

- **Trajectory is the base**: Returns come from improving business being recognized
- **Environment is a multiplier**: Bad tape can cut returns in half; good tape adds 20%
- **Timing is an accelerant**: Fresh edges add 0-20% urgency
- **Foundation is a floor**: Only penalizes weak businesses; doesn't boost (it's risk control, not alpha)

### Formula Examples

| Scenario | Foundation | Trajectory | Timing | Environment | Conviction |
|---|---|---|---|---|---|
| **Perfect storm** | 70 | 85 | 90 | 85 | **105** |
| **MU at trough breakout** | 30 | 85 | 75 | 80 | **71** |
| **DAVE at 485** | 55 | 60 | 40 | 15 | **37** |
| **Quality compounder, no edge** | 85 | 55 | 35 | 70 | **51** |
| **Value trap** | 25 | 30 | 20 | 50 | **18** |

---

## Decision Rules

### "What to buy now?"

```sql
SELECT Symbol, ConvictionScore, Foundation, Trajectory, Timing, Environment
FROM StockScoreHistory
WHERE SnapshotDate = @today
  AND Timing >= 60              -- Fresh edge exists
  AND Environment >= 50         -- Market structure supportive
  AND Trajectory >= 60          -- Recognition building
ORDER BY ConvictionScore DESC
LIMIT 20
```

**Position sizing**:
- Foundation 70+: Full position
- Foundation 50-69: 75% position
- Foundation 30-49: 50% position (cyclical/turnaround)
- Foundation <30: 25% position or skip

---

### "What to replace now?"

**Sell signals (any ONE condition triggers review)**:

```sql
-- Environment hostile
Environment < 30

-- Timing edge expired or turned negative
Timing < 30 AND TimingVelocity < -2

-- Trajectory losing steam
Trajectory < 50 AND TrajectoryVelocity < -1

-- Foundation deteriorating (thesis broken)
FoundationVelocity < -0.2
```

**Replacement candidates**:
- Same sector: `ConvictionScore > current_stock + 20`
- Different sector: `ConvictionScore > current_stock + 10`

This prevents rotation into marginal improvements (noise).

---

## StockScoreHistory Schema

```csharp
public class StockScoreHistory
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public DateOnly SnapshotDate { get; set; }

    // ── Four Main Pillars ─────────────────────────────────────────────
    public double? FoundationScore { get; set; }
    public double? TrajectoryScore { get; set; }
    public double? TimingScore { get; set; }
    public double? EnvironmentScore { get; set; }

    // ── Conviction (computed from formula) ───────────────────────────
    public double? ConvictionScore { get; set; }

    // ── Foundation Sub-Pillars (4 × 25%) ─────────────────────────────
    public double? ProfitabilityScore { get; set; }
    public double? FinancialHealthScore { get; set; }
    public double? CompetitivePositionScore { get; set; }
    public double? QuarterlyMomentumScore { get; set; }

    // ── Trajectory Sub-Pillars ───────────────────────────────────────
    public double? EstimateRevisionsScore { get; set; }       // 30%
    public double? EarningsProofScore { get; set; }           // 25%
    public double? InstitutionalRecognitionScore { get; set; } // 25%
    public double? SmartMoneyPositioningScore { get; set; }   // 20%

    // ── Timing Sub-Pillars ───────────────────────────────────────────
    public double? FreshCatalystsScore { get; set; }          // 40%
    public double? SentimentShiftScore { get; set; }          // 30%
    public double? PriceLagDetectionScore { get; set; }       // 30%

    // ── Environment Sub-Pillars ──────────────────────────────────────
    public double? TrendHealthScore { get; set; }             // 40%
    public double? VolumeDynamicsScore { get; set; }          // 35%
    public double? RiskLevelScore { get; set; }               // 25%

    // ── Velocities (computed from prior snapshots) ───────────────────
    public double? FoundationVelocity { get; set; }    // 60-day OLS slope
    public double? TrajectoryVelocity { get; set; }    // 20-day OLS slope
    public double? TimingVelocity { get; set; }        // 5-day OLS slope
    public double? EnvironmentVelocity { get; set; }   // 10-day OLS slope

    // ── Signal Classification ─────────────────────────────────────────
    public ConvictionSignalType? DominantSignal { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Stock Stock { get; set; } = null!;
}
```

**Total**: 4 main + 14 sub + 4 velocities + 1 signal = **23 numeric fields**

---

## Implementation Phases

### Phase 1: Core Model & Engine (No Breaking Changes)

**Goal**: Create the four-pillar result structure and computation engine alongside existing code.

#### Files to Create:

1. **`src/BullMonitor.Data.Analysis/Models/FourPillarResult.cs`**
   - Record with 4 main scores + 14 sub-scores + ConvictionScore
   - Parallel to existing `RingScoreResult`

2. **`src/BullMonitor.Data.Analysis/Services/FourPillarEngine.cs`**
   - Static class, consumes existing `FactorRingEngine` leaf results + raw `StockAnalysisData`
   - Methods:
     - `ComputeFoundation(data, quality, compoundingQuality, valueCatalyst)` → 4 sub-scores + total
     - `ComputeTrajectory(data, growth, estimateEngine, conviction, smartMoney)` → 4 sub-scores + total
     - `ComputeTiming(data, analystRatings, insiderTransactions, consensusHistory)` → 3 sub-scores + total
     - `ComputeEnvironment(data, momentum, priceHistory, shortVolumeDaily)` → 3 sub-scores + total
     - `ComputeConviction(foundation, trajectory, timing, environment)` → multiplicative formula

3. **Update `src/BullMonitor.Data.Analysis/Services/FactorRingEngine.cs`**
   - After computing ring dimensions, call `FourPillarEngine.Compute(...)`
   - `RingScoreResult` gets new property: `FourPillarResult FourPillar { get; init; }`

**Deliverable**: Ring engine still works exactly as before; four-pillar is computed in parallel and attached to result.

---

### Phase 2: Entity & History Migration

**Goal**: Update `StockScoreHistory` to store four-pillar scores.

#### Files to Modify:

4. **`src/BullMonitor.Data.Abstractions/Entities/StockScoreHistory.cs`**
   - Replace `OverallScore`, `MomentumScore`, `FundamentalScore`, `GrowthScore`, `FoundationScore`, `OpportunityScore` with new schema
   - Keep old fields temporarily with `[Obsolete]` attribute for backward compat
   - Add 23 new fields from schema above

5. **EF Migration**
   - `dotnet ef migrations add FourPillarHistory --project src\BullMonitor.Data.EF --startup-project src\BullMonitor.Api`
   - Migration adds new columns (nullable for backward compat)

6. **`src/BullMonitor.Data.EF/Repositories/StockScoreHistoryRepository.cs`**
   - Update insert/upsert to populate new fields from `FourPillarResult`

7. **`src/BullMonitor.Data.Analysis/Services/StockScoreSnapshotService.cs`**
   - Populate new fields from `RingScoreResult.FourPillar`
   - Compute velocities from prior snapshots (use existing OLS helper)

**Deliverable**: New snapshots store four-pillar data; old snapshots still readable.

---

### Phase 3: Velocity Computation

**Goal**: Add velocity fields (Foundation/Trajectory/Timing/Environment over time).

#### Files to Modify:

8. **`src/BullMonitor.Data.Abstractions/Interfaces/IStockScoreHistoryRepository.cs`**
   - Add `Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocity(DateOnly targetDate, int days, CancellationToken ct)`
   - Returns last N days of snapshots per stock for OLS computation

9. **`src/BullMonitor.Data.Analysis/Services/StockScoreSnapshotService.cs`**
   - Before inserting new snapshot, fetch prior window
   - Compute 4 velocity slopes using existing `OlsSlope` helper
   - Populate velocity fields in new snapshot

**Deliverable**: Each snapshot has 4 velocity fields showing pillar trends.

---

### Phase 4: Ranking & Query Updates

**Goal**: Use ConvictionScore for ranking; expose four-pillar data in APIs.

#### Files to Modify:

10. **`src/BullMonitor.Data.Analysis/Services/StockAnalysisService.cs`**
    - `GetRankedStocks` sorts by `FourPillar.ConvictionScore` instead of `AdjustedConvictionScore`
    - Pass velocities into result for display

11. **`src/BullMonitor.Api/Contracts/*`**
    - Update `StockSummaryResult`, `StockDetailResult` to include four-pillar breakdown
    - Add new contract: `FourPillarBreakdown` with all sub-scores

12. **`src/BullMonitor.Api/Endpoints/StockEndpoints.cs`**
    - Expose `/stocks/ranked` with four-pillar filters: `?minTiming=60&minEnvironment=50`
    - Expose `/stocks/{symbol}/pillar-history?days=30` for charting

**Deliverable**: API returns four-pillar data; frontend can consume it.

---

### Phase 5: ConvictionModifiers Integration

**Goal**: Update modifiers to consume four-pillar scores for smarter signal classification.

#### Files to Modify:

13. **`src/BullMonitor.Data.Analysis/Services/FactorRingEngine.cs` → `ComputeConvictionModifiers`**
    - Accept `FourPillarResult` as parameter
    - OverextensionRisk: check `Environment.RiskLevel < 20` (more precise than raw RSI)
    - DistributionDays: already part of Environment.VolumeDynamics (informational only)
    - FoundationFalling: check `FoundationVelocity < -0.2` (not just overall velocity)

14. **`src/BullMonitor.Data.Analysis/Models/ConvictionModifier.cs`**
    - Add `PillarSource` property (Foundation/Trajectory/Timing/Environment) for traceability

**Deliverable**: Modifiers are tied to specific pillars; UI can show "Environment turned hostile (−10)" with drill-down.

---

### Phase 6: Testing & Validation

15. **Unit tests** for `FourPillarEngine` — mock `StockAnalysisData`, verify sub-pillar scores
16. **Integration test** — load real stock (DAVE/MU), verify pillar scores match expectations
17. **Backtest validation** — recalculate historical snapshots, compare ConvictionScore vs. returns

**Deliverable**: High confidence that four-pillar scores are correct and actionable.

---

## Leaf-to-Pillar Mapping Reference

### Foundation Leaves

| Current Leaf | Current Location | Sub-Pillar |
|---|---|---|
| GrossMargin | QualityPillar | Profitability |
| NetMargin | QualityPillar | Profitability |
| ReturnOnEquity | QualityPillar | Profitability |
| OperatingMargin | (new, from Finviz) | Profitability |
| Piotroski | ValueCatalyst | FinancialHealth |
| DebtTrend | QualityPillar | FinancialHealth |
| CurrentRatio | QualityPillar | FinancialHealth |
| InterestCoverage | QualityPillar | FinancialHealth |
| EarningsQuality (OCF/NI) | CompoundingQuality | FinancialHealth |
| GrossMarginTrend | QualityPillar | CompetitivePosition |
| RdIntensity | CompoundingQuality | CompetitivePosition |
| SgaLeverage | QualityPillar | CompetitivePosition |
| DilutionRate | CompoundingQuality | CompetitivePosition |
| SbcAdjustedFcfMargin | CompoundingQuality | CompetitivePosition |
| NetMarginSlope8Q | QualityPillar | QuarterlyMomentum |
| FcfTrend8Q | CompoundingQuality | QuarterlyMomentum |
| RoeTrend6Q | CompoundingQuality | QuarterlyMomentum |
| RevenueAcceleration6Q | CompoundingQuality | QuarterlyMomentum |

### Trajectory Leaves

| Current Leaf | Current Location | Sub-Pillar |
|---|---|---|
| ZacksRankLevel | EstimateEngine | EstimateRevisions |
| EpsEstimateRevision | EstimateEngine | EstimateRevisions |
| PtRevisionVelocity | EstimateEngine | EstimateRevisions |
| AnalystUpside | EstimateEngine | EstimateRevisions |
| EpsBeatStreak | GrowthPillar | EarningsProof |
| RevenueBeatStreak | GrowthPillar | EarningsProof |
| EpsSurprise | GrowthPillar | EarningsProof |
| SurpriseAcceleration | (new computed) | EarningsProof |
| HedgeFundAccumulation | ConvictionPillar | InstitutionalRecognition |
| InstitutionalOwnership (change) | ConvictionPillar | InstitutionalRecognition |
| InvestorFlow | SmartMoneyBridge | InstitutionalRecognition |
| SmartScore + momentum | SmartMoneyBridge | InstitutionalRecognition |
| BestAnalystRatio | ConvictionPillar | SmartMoneyPositioning |
| InsiderCluster | ConvictionModifier → leaf | SmartMoneyPositioning |
| OptionsSentiment | SmartMoneyBridge | SmartMoneyPositioning |
| ShortInterestTrend | ConvictionPillar | SmartMoneyPositioning |

### Timing Leaves

| Current Leaf | Current Location | Sub-Pillar |
|---|---|---|
| PtRevisionBurst | EstimateEngine | FreshCatalysts |
| InsiderBuyRecency | (new computed from InsiderTransactions) | FreshCatalysts |
| ConsensusDrift | SmartMoneyBridge | FreshCatalysts |
| PostEarningsCatalyst | ConvictionModifier → leaf | FreshCatalysts |
| NewsSentiment | ConvictionPillar | SentimentShift |
| BloggerSentiment | ConvictionPillar | SentimentShift |
| SmartScoreJump | (new computed from TipRanks history) | SentimentShift |
| AnalystUpgradeRecent | (new computed from AnalystRatings) | SentimentShift |
| PriceVsPtGapWidening | (new computed) | PriceLagDetection |
| AnalystUpsideTrend | (new computed) | PriceLagDetection |
| InstitutionalBuyingUnpriced | (new computed) | PriceLagDetection |
| PeadWindow | (new computed from earnings date) | PriceLagDetection |

### Environment Leaves

| Current Leaf | Current Location | Sub-Pillar |
|---|---|---|
| RsRating | MomentumPillar | TrendHealth |
| SmaAlignment | MomentumPillar | TrendHealth |
| MultiFrameReturn | MomentumPillar | TrendHealth |
| 52WHighProximity | ValueCatalyst | TrendHealth (context-aware) |
| RelativeVolume | MomentumPillar | VolumeDynamics |
| DistributionDays | (new from PriceHistory) | VolumeDynamics (inverse) |
| ShortVolumeTrend | MomentumPillar | VolumeDynamics |
| AccumulationDistribution | (new computed) | VolumeDynamics |
| Rsi (zone-scored) | MomentumPillar | RiskLevel |
| OverextensionSignalCount | ConvictionModifier → leaf | RiskLevel (inverse) |
| 52WHighExhaustion | (new computed) | RiskLevel |
| VolatilityRegime | (new from ATR) | RiskLevel |

---

## Open Questions & Design Decisions

### Q1: Should Foundation include Finviz Operating Margin?
**Decision**: YES. Finviz updates more frequently than EDGAR annual (reflects latest quarter). It's still a "level" metric (not trajectory), so it fits Foundation philosophically.

### Q2: How to handle stocks with missing EDGAR data (recent IPOs)?
**Decision**: Foundation sub-scores that depend on EDGAR return null. Foundation total uses dynamic weight renormalization (existing `WeightedDimensionScore` logic). Stock can still score well on Trajectory/Timing/Environment.

### Q3: What if Timing and Environment both signal "sell"?
**Decision**: ConvictionScore formula multiplicatively collapses (Timing 20 × Environment 0.6 = big penalty). Modifiers add narrative ("Distribution + Overextension"). UI should show BOTH sell signals clearly.

### Q4: How to prevent overfitting to recent market regime?
**Decision**: Foundation and Trajectory use research-backed factors (Fama-French, PEAD, Piotroski). Timing/Environment are regime-sensitive by design. Test on multiple market cycles (2020 COVID, 2022 bear, 2023 rally) before deploying.

### Q5: Should we keep the ring visualization?
**Decision**: YES for detail pages (leaf-level drill-down). But Command Centre (stock list) shows four bars: Foundation/Trajectory/Timing/Environment + ConvictionScore as overall rank.

---

## Success Metrics

After deployment, track:
1. **Precision**: Of stocks with ConvictionScore > 80, what % outperform SPY over next 30 days?
2. **Recall**: Of stocks that outperform SPY by >10% in 30d, what % had ConvictionScore > 70?
3. **Sell signal accuracy**: When Environment < 30 triggers, what % of stocks underperform over next 14 days?
4. **Rotation effectiveness**: Stocks replaced due to low Trajectory — did replacements outperform?

Target: >60% precision on buy signals, >70% on sell signals.

---

## Future Enhancements (Out of Scope for Initial Release)

- **Sector-relative scoring**: MU Foundation 30 is different from bank Foundation 30 (cyclicals vs. stable)
- **ML-based pillar weights**: Learn optimal formula per market regime
- **Alert thresholds**: Notify when Timing spikes >30 pts in 3 days (edge forming)
- **Portfolio-level aggregation**: Average Environment across holdings (market regime detector)

---

**End of Design Document**
