---
name: forward-momentum
description: >-
  ForwardMomentumScore — 7 change-signal leaves, convergence premium, ConvictionScore blend
---

# ForwardMomentumScore — Change-Signal Specification

## When to read this file
Read before any work involving `ForwardMomentumScore`, `ConvictionScore`, or `FactorRingEngine`.

---

## Purpose

The `ForwardMomentumScore` (0–100) answers: **"Which stocks are developing into the biggest winners over the next 2–12 weeks?"**

It is one of two independent engine outputs alongside `OverallRingScore`. Both feed into `ConvictionScore`.

```
ConvictionScore = (OverallRingScore × 0.40) + (ForwardMomentumScore × 0.60)
```

The 60/40 weighting toward ForwardMomentum is deliberate: **you are not buying the best stock. You are buying the stock the market has not yet priced.**

**Alpha lives in OverallRingScore 52–78 with ForwardMomentumScore ≥ 62.**
A stock at ring 90 is already fully recognised and priced. No edge there.

---

## 7 Change-Signal Leaves

| Leaf key | Weight | Source | Signal | Phase |
|---|---|---|---|---|
| `ZacksRankImprovement` | 0.20 | Zacks | Rank improved from previous snapshot | 2 |
| `PtRevisionBurst14D` | 0.20 | TipRanks analyst ratings | 14-day PT revision burst | 2 |
| `ConsensusDrift90D` | 0.15 | TipRanks consensus history | 90-day buy-ratio change | 2 |
| `TechnicalBreakout` | 0.15 | Finviz | Near 52W high + RelVol >= 1.5x | 2 |
| `ScoreVelocity20D` | 0.15 | StockScoreHistory | 20-day ring score velocity (Phase 3) | 3 |
| `InvestorFlowAcceleration` | 0.10 | TipRanks | 7d flow > 30d flow = acceleration | 2 |
| `SmartScoreChange` | 0.05 | TipRanks | SmartScore delta between snapshots | 2 |

---

## Convergence Premium

When >= 4 leaves produce a non-null score and raw > 50:
ForwardMomentumScore = min(100, rawScore x 1.08)

---

## ZacksRankImprovement scoring

delta = previousZacksRank - currentZacksRank (positive = improvement)
delta >= +2 = 1.0, delta = +1 = 0.75, delta = 0 = 0.50, delta = -1 = 0.25, delta <= -2 = 0.05
No previous snapshot: score current rank as (5 - rank) / 4.

---

## TechnicalBreakout scoring

Near high (> -5%) AND high volume (RelVol >= 1.5x) = 1.0
Near high only = 0.70, high volume only = 0.45, neither = 0.20

---

## SmartScoreChange scoring

delta >= +2 = 1.0, +1 = 0.75, 0 = 0.50, -1 = 0.25, <= -2 = 0.05
No previous snapshot: (current - 1) / 9.

---

## InvestorFlowAcceleration

acceleration = InvestorChange7Days - InvestorChange30Days
Scored via ScoringCurves.ConsensusDrift (centred at 0, positive = accelerating).

---

## Phase 3 unlock

ScoreVelocity20D returns null until StockScoreHistory exists. WeightedDimensionScore
re-normalises the 0.15 weight across the 6 active leaves automatically.

