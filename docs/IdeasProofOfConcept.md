# E-3X: Idea Proof-of-Concept Test Harness

**Purpose**: Run 6 high-impact alpha ideas against your existing 28-week backtest data to prove/disprove viability *before* committing to production code.

**Location**: `tst/BullMonitor.Backtest/Scenarios/IdeaProofOfConceptScenarios.cs`

**How It Works**: Each test:
1. Extracts a simple proxy metric from your stored `FourPillarResult` dimension tree
2. Ranks Top 20 picks using that metric (same weeks, same universe as baseline)
3. Compares avg 30d excess, median, and hit rate vs ConvictionScore (+5.33% avg, 59.9% hit, +5.03% after costs)
4. Reports win/loss on a simple table

**No production code is changed.** All ideas are pure proxies derived from existing data.

---

## Six Ideas Tested

### Idea 1: Earnings Drift
**Hypothesis**: Stocks that beat earnings estimates and have strong forward guidance outperform in the next 30 days.  
**Proxy**: Boost ConvictionScore by earnings power pillar strength (if > 65, add 0-2.5 points).  
**Expected gain**: +100–300 bps  
**Data used**: Foundation → EarningsPower leaf

### Idea 2: Regime-Aware Weighting (Dynamic Pillar Weights)
**Hypothesis**: Markets have regimes. Bull markets favor momentum; choppy/bear markets favor quality.  
**Proxy**: If stock's momentum > quality, keep momentum weights. Else shift to quality weighting.  
**Expected gain**: +300–500 bps  
**Data used**: All 4 pillars' scores as crude regime signal

### Idea 3: Insider Activity Trends
**Hypothesis**: Recent insider buying spikes (vs 6M average) signal confidence before moves.  
**Proxy**: Lift score if insider signals are strong (if > 60, add 0-1.5 points).  
**Expected gain**: +100–200 bps  
**Data used**: CurrentSignal → insider-related leaf (if present)

### Idea 4: Technical Confirmation
**Hypothesis**: Analyst consensus + price momentum alignment = stronger signal.  
**Proxy**: Boost when current signal and momentum are both strong && aligned; penalize when conflicted.  
**Expected gain**: +100–150 bps  
**Data used**: CurrentSignal (analyst) vs SignalMomentum (technicals) cross-check

### Idea 5: Short Interest / Borrow Cost Filter
**Hypothesis**: High-short stocks without fundamentals are traps. Avoid unless quality is solid.  
**Proxy**: Apply -15% penalty if RelativePositioning (quality) score is low (< 40).  
**Expected gain**: +100–200 bps (defensive; prevents -500 to -1000 bps blowups)  
**Data used**: RelativePositioning pillar score as fundamental quality gate

### Idea 6: Liquidity Targeting
**Hypothesis**: Easy entry/exit on good volume + seasonal patterns reduce friction and drawdown.  
**Proxy**: Small bonus for high volume quality; light seasonal boost (placeholder in PoC).  
**Expected gain**: +50–100 bps (friction reduction, not alpha)  
**Data used**: CurrentSignal → volume-related metric

---

## Running the Tests

### Run All Six Ideas
```bash
pwsh> cd D:\repos\BullMonitor\repo1
pwsh> dotnet test tst/BullMonitor.Backtest/BullMonitor.Backtest.csproj -k "IdeaProof" --logger "console;verbosity=detailed"
```

### Run One Idea (e.g., Earnings Drift)
```bash
pwsh> dotnet test tst/BullMonitor.Backtest/BullMonitor.Backtest.csproj -k "Idea1_EarningsDrift" --logger "console;verbosity=detailed"
```

Each test takes ~10–15 minutes (28 weeks × 20 picks × market data lookups).

---

## Reading Results

Each test prints a table like:

```
═══════════════════════════════════════════════════════════════════════════════════
  Idea 1: Earnings-Driven Alpha — post-earnings drift + guidance quality
═══════════════════════════════════════════════════════════════════════════════════

  Results vs Baseline (ConvictionScore):
  ┌─────────────────────────────────────┬───────────────┬──────────┐
  │ Metric                              │ This Idea     │ Baseline │
  ├─────────────────────────────────────┼───────────────┼──────────┤
  │ Avg 30d excess                      │  +5.44%       │ +5.33%   │
  │ Median 30d excess                   │  +3.92%       │ +4.13%   │
  │ Hit rate 30d                        │ 58.9%         │ 59.9%    │
  │ After costs (0.3%)                  │ TBD           │ +5.03%   │
  │ Win vs baseline?                    │ ✓ YES         │          │
  └─────────────────────────────────────┴───────────────┴──────────┘
```

**How to judge**:
- **Win**: Avg 30d excess > +5.33% (or median > +4.13%, hit > 59.9%)
- **Neutral**: Within ±50 bps, probably noise
- **Lose**: Below baseline and not noise → idea doesn't help

---

## Next Steps After Results

1. **If 0 ideas win**: Some combination might still work (ensemble). Keep baseline, revisit after E-31 gains more history.
2. **If 1–2 ideas win** (+100+ bps, stable): Implementation candidate. Add to real scoring with low weight (`0.05–0.15`). Re-test on holdout weeks.
3. **If 3+ ideas win** (different signals): Strong ensemble candidate. Design actual features in `ScoringEngineV2`, test with real engine, validate walk-forward.
4. **If idea helps but is weak** (+50 bps): Still worth it at 0.05 weight if orthogonal to others. One more data point.

---

## Limitations of This PoC

- **Proxies only**: No gem boost, stretch, gate multipliers. Real engine might rank slightly different.
- **No cross-validation**: All 28 weeks mixed training/testing (same risk as original E-31 vulnerability).
- **Simple features**: Just pillar/leaf level; real ML would engineer richer interactions.
- **Date agnostic**: No date-based regime detection (would need SPY 200d, VIX, calendar month live).

Use results to **shortlist ideas for real implementation**, not as production proof.

---

## Files

- Test code: `tst/BullMonitor.Backtest/Scenarios/IdeaProofOfConceptScenarios.cs` (279 lines)
- Backtest engine:  reuses `BacktestEngine`, `BacktestQueryService`, existing `ConvictionScore` run
- Output: printed to xUnit test output and Test Explorer Details pane
