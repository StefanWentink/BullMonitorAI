# Stock Evaluation Philosophy

## Core Signals (What We Trust)

1. **Zacks rank** + **TipRanks rank trajectory** — trend matters, not point-in-time
2. **Price target development %** — avoiding false signals from price drops (PT Revision Purity)
3. **Consensus development over time** — direction of analyst agreement
4. **Rising EPS curve + beats on that curve** — smooth growth > volatile growth
5. **Insider trading activity** — cluster buys are strong bullish signals

## Known Unreliable Metrics

- **28d velocity** — unreliable based on experience; a single good week can distort
- **ML contributor scores** — F1 ≈ 0 across all models (May 2026); disabled until unblock conditions met

## Architecture: Two-Score Blend

```
ConvictionScore = OverallRingScore × 0.40 + ForwardMomentumScore × 0.60
```

- **OverallRingScore**: 4-pillar ring (Foundation 0.15, CurrentSignal 0.35, SignalMomentum 0.35, RelativePositioning 0.15)
- **ForwardMomentumScore**: 7 change-signal leaves + convergence premium

## Decision Questions

> **Q1** — "I have 500 euros. Which stock should I buy now?"
> **Q2** — "Which position should I sell, and what should I replace it with?"
> **Q3** — "Does the engine actually work? Prove it."
