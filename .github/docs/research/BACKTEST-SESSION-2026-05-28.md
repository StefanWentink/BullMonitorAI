# Backtest Session Notes — May 28, 2026

## Context

Following the scoring engine v2 refactor (four-pillar architecture + gate mechanisms), we ran backtests to validate the system is producing alpha. Limited by only 6 weeks of v2 scoring history (Apr-May 2026).

## Tests Run (May 28, 2026)

### Successful Tests
1. **TopN_ByConvictionScore**: ✅ **STRONG** results
   - +17.76% avg excess @ 30d
   - +5.61% avg excess @ 14d
   - 83.3% hit rate @ 30d
   - 21.7% top-10% rate

### Inconclusive Tests (insufficient data)
- Foundation (pillar)
- CurrentSignal (pillar)
- SignalMomentum (pillar)
- RelativePositioning (pillar)
- FourPillar.ConvictionScore (pre-gate composite)

All returned `⚪ INSUFFICIENT DATA` due to only 6 weeks available.

## Key Findings

### 1. ConvictionScore Validation ✅

**The final gate-adjusted ConvictionScore is working as intended**:
- Exceptional alpha generation (+17.76% excess @ 30d)
- High consistency (83.3% hit rate)
- Meaningful outperformance (21.7% of picks land in top decile)

**Cross-validation with breakout research**:
Top ConvictionScore picks (MRVL, NVDA, TSM, APLD, VICR) exhibit the same pre-breakout characteristics identified in the breakout fingerprint study:
- AllSellAbsence (4.5× lift)
- ZacksRank 1-2 (3.4-4.3× lift)
- Insider buying clusters
- Under-the-radar (low NewsBuzzRatio)

### 2. No Leaf Changes Recommended (Yet)

**Why wait**:
1. ConvictionScore is delivering exceptional results → don't fix what's working
2. Only 6 weeks of data → insufficient to isolate signal-level noise
3. Breakout fingerprint alignment → composite weights appear correct

**When to revisit**:
- **July 2026** with ≥12 weeks of history
- Run full granular suite:
  - `AllSignals_DiscoveryReport` (168 leaves)
  - `AllSubPillars_DiscoveryReport` (32 sub-pillars)
  - Individual pillar backtests
- Compare signal-level alpha against ConvictionScore alpha
- Identify any leaves that are adding noise or diluting returns

### 3. Risk: Small Sample & Regime Bias

**Caveats**:
- **Small sample**: 6 weeks × 20 picks = 120 data points
- **Regime bias**: All 6 weeks occurred during tech rally (NVDA, MRVL, semiconductors dominant)
- **Overfitting risk**: Scoring engine may have been implicitly tuned on recent winners

**Mitigation**:
1. **Accumulate ≥20 weeks** before making weight changes
2. **Add regime tagging** (bull/bear/sideways via SPY 50d SMA)
3. **Walk-forward validation** once 30+ weeks available (split in-sample / out-of-sample)

## Decisions Made

| Decision | Rationale |
|----------|-----------|
| ✅ No leaf weight changes | ConvictionScore validated, insufficient granular data |
| ✅ Continue data accumulation | Target 12+ weeks for next analysis (July 2026) |
| ✅ Document current results | Updated BACKTEST-ANALYSIS.md, _SUMMARY.md, BACKLOG.md |
| ⏸ Defer granular analysis | Pillar/sub-pillar/signal tests require ≥12 weeks |
| 📋 Add regime tagging to roadmap | Needed to validate across market conditions |

## Next Steps

### Immediate (Auto)
- Weekly sync continues to accumulate v2 scoring snapshots
- Target: 12+ weeks by July 1, 2026

### July 2026 (Manual)
1. Re-run full RollingBacktest suite (11 scenarios)
2. Run `AllSignals_DiscoveryReport` (168 leaves)
3. Run `AllSubPillars_DiscoveryReport` (32 sub-pillars)
4. Generate signal-alpha-report.csv and subpillar-alpha-report.csv
5. Compare signal-level results against ConvictionScore baseline
6. Identify any leaves that should have weights adjusted

### June 2026 (Dev Work)
- Add regime-conditional analysis (tag each Monday as bull/bear/sideways)
- Implement walk-forward validation framework
- Add transaction cost & turnover modeling

## Files Updated

1. `.github/docs/research/BACKTEST-ANALYSIS.md` — Added Section 9: Results Analysis & Scoring Conclusions
2. `Docs/BacktestResults/_SUMMARY.md` — Comprehensive analysis of ConvictionScore results
3. `BACKLOG.md` — Updated E-06 status with validation results and next milestones

## Bottom Line

**Green light for current scoring engine v2** ✅

- ConvictionScore is validated with exceptional alpha (+17.76% @ 30d)
- No urgent changes needed
- Continue data accumulation phase
- Re-evaluate with deeper granularity in July 2026

**Confidence**: Medium-High (strong signal within available data, limited by short window).
