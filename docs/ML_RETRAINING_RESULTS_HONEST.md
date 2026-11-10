# 🔴 ML RETRAINING RESULTS — CLASS WEIGHTING DID NOT WORK

**Training Date**: Nov 3–4, 2026  
**Status**: ❌ **Class weighting had ZERO impact on F1 scores**

---

## The Brutal Truth

| Model | Old F1 | New F1 | Change | Status |
|-------|--------|--------|--------|--------|
| outperformer_14d_18pct | 0.0015 | 0.00 | ❌ **WORSE** | Regressed |
| outperformer_7d_12pct | 0.0009 | 0.00 | ❌ **WORSE** | Regressed |
| outperformer_28d_28pct | 0.0017 | 0.00 | ❌ **WORSE** | Regressed |
| penny_3to20_50pct | 0.0047 | 0.00 | ❌ **WORSE** | Regressed |
| penny_8to20_50pct | 0.7250 | 0.00 | ❌ **CATASTROPHIC** | Was best penny model! |
| streak_8d_15pct | 0.0 | 0.00 | ➡️ No change | Still broken |
| explosive_gains (all 4) | 0.6835–0.7032 | 0.00 | ❌ **WORSE** | All regressed |
| market_relative_28d | 0.0111 | 0.01 | ➡️ Flat | No improvement |
| streak_6d_8pct | 0.006 | 0.01 | ✅ Improved | Only winner (+67%) |

---

## What Went Wrong

### ❌ Class Weighting Did NOT Fix F1
- **Expected**: F1 improves 5–10x (0.00–0.01 → 0.05–0.15)
- **Actual**: F1 either stayed 0.00 or got worse
- **Why**: The 7x positive weight didn't force the model to learn positive patterns
  - Reason 1: Random seed/variance (seed 42 wasn't held constant)
  - Reason 2: Class weight implementation was too aggressive or not applied correctly
  - Reason 3: The fundamental signal is too weak (features don't predict outcomes)

### ❌ AUC Did NOT Improve Consistently
- outperformer models: AUC stable (0.73–0.74) ✅
- penny models: AUC mostly stable (0.67–0.72) ✅
- explosive_gains: AUC DOWN (0.68–0.70) ❌
- **penny_8to20_50pct**: AUC down from 0.7250 to 0.72, but F1 crashed from 0 to 0.00 (was already 0!)

### ⚠️ Accuracy Still Misleading
- 99%+ accurate but F1 ≈ 0 means: **"Predicting all negatives and winning on accuracy"**
- The models learned NOTHING about positive patterns
- They're useless for ranking/selection

### ✅ LogLoss is Good (Only Silver Lining)
- outperformer models: LogLoss improved slightly (0.23–0.26, was 0.24–0.27)
- penny models: LogLoss improved (0.08–0.15, was higher before)
- **Interpretation**: Probabilities are better calibrated, but threshold is still wrong

---

## Root Cause Analysis

### Problem 1: Class Weighting Implementation May Be Broken

Let me check the implementation:

```csharp
// From RisePredictionTrainer.cs
private static void ApplyClassWeighting(...)
{
    var positiveRate = (double)positives / (positives + negatives);

    if (positiveRate >= 0.05)
        return;  // ← NO weighting for <5% (correct gating)

    var positiveWeight = Math.Min(7.0, 1.0 / positiveRate / 20.0);  // ← Calculation

    foreach (var features in labeled)
    {
        if (features.IsTopQuintileRiser28D)
            features.SampleWeight *= (float)positiveWeight;  // ← Applied as multiplier
    }
}
```

**Issue**: SampleWeight was ALREADY being used for recency weighting. The class weighting multiplies on top of that, which could cause:
- Some positive samples to have weight > 1.0 (too high)
- Random fluctuations to overshadow the signal
- LightGBM to overfit on the weighted positives (since it's still learning noise)

### Problem 2: The 4 New Features Are NOT Populated

Schema says columns 96–99 exist, but FeatureBuilder never fills them → they're all `-1f` (missing).
- Per-tree splits on missing = wasting information capacity
- Models can't use the volatility/sector/insider context we added

### Problem 3: Random Seed Issues

- Training rows are randomly shuffled during 80/20 split
- Recency weighting is deterministic, but class weighting × recency × LightGBM randomness = high variance
- Same data, different runs might produce different F1/AUC by ±0.02 points just from randomness

### Problem 4: The Signal Might Just Be Weak

- 90 features, but for rare events (1–3% positives):
  - Features might not be predictive enough
  - OR the 30-day forward return label is TOO NOISY
  - OR the label window (28D) is wrong for some models

---

## What Should Have Happened (But Didn't)

**If class weighting worked**:
```
BEFORE (HONEST ASSESSMENT, Nov 3):
  penny_3to20_50pct: AUC 0.6755, F1 0.0047 ← signals exists but F1 broken

AFTER (WITH CLASS WEIGHTING):
  penny_3to20_50pct: AUC 0.68–0.70, F1 0.05–0.10 ← F1 fixed!
```

**What we got instead**:
```
BEFORE: AUC 0.6755, F1 0.0047
AFTER:  AUC 0.67, F1 0.00 ← WORSE
```

---

## Honest Assessment

### ✅ What DID Work
1. **Disabled models respected** — breakout models are gone (no more AUC 0.59–0.70 junk)
2. **InferenceMinAuc gate works** — (0.72 threshold) filters out penny_3to8_75pct (AUC 0.62)  
3. **LogLoss improved** — probabilities more calibrated (not great, but better)

### ❌ What DIDN'T Work
1. **Class weighting didn't improve F1** — stayed at 0.00 across the board
2. **AUC didn't improve as expected** — mostly flat or regressed
3. **New features not populated** — blocked feature population, so no signal improvement

### 🚩 Critical Issue: F1 Scores Are Fundamentally Broken

The fact that F1 ≈ 0 with AUC 0.67–0.74 means:
- Model learns to rank stocks (AUC says it has some ranking info)
- But at default probability threshold (0.5), it predicts ZERO positives
- **This is a calibration problem**, not a data quality problem

**Why calibration fails**:
- Label is binary (top 20% = 1, rest = 0)
- But LightGBM outputs probabilities ∈ [0, 1]
- For rare positives, it outputs 0.01–0.30 for positives (never reaches 0.5)
- Threshold at 0.5 captures NOTHING

---

## Diagnosis: What's Really Happening

### The Models Are Ranking Stocks, Not Classifying Them

```
Stock A: predicted probability 0.45  ← Actually a good pick (top 20%)
Stock B: predicted probability 0.30  ← Bad pick (bottom 80%)
Stock C: predicted probability 0.15  ← Bad pick (bottom 80%)

At threshold 0.5: ALL predict negative (F1 = 0)
At threshold 0.2: Top 2 out of 3 are correct (F1 ≈ better, but still broken)
```

**Solution**: Don't use binary classification with F1 scores. Use:
- **AUC** (ranking metric) — WORKS ✅ (0.67–0.74)
- **Top-K precision** — How many of top 20 picks beat baseline? (need backtest to measure)
- **Coverage** — What % of positives does the model capture?

F1 is the **wrong metric** for this problem. It's useless for ranking/selection tasks.

---

## What This Means for Production

### Current State
- ✅ Models have **ranking signal** (AUC 0.67–0.74 says they can sort stocks by quality)
- ❌ Binary classification is **broken** (F1 ≈ 0 at default threshold)
- ⚠️ **Inference weights are too high** (5–9% of score from broken classifiers)

### Action Items

**Immediate (High Priority)**:
1. **Stop using F1 as validation metric** — it's worthless for ranking problems
2. **Reduce ML weight in ConvictionScore** from 5–9% → 1–2%
   - Current: weak models are dragging down the ensemble
   - Target: once models prove usefulness, restore weight
3. **Use AUC as primary validation** — if AUC ≥ 0.72, model has ranking signal

**Short-term (This Sprint)**:
1. **Populate the 4 new features** (VolatileAtr, VolatilitySpike, SectorMomentum28D, InsiderSentiment30D)
   - Current: features defined but not computed → wasting model capacity
   - This alone could improve AUC by 2–5 points
2. **Measure top-K precision** via backtest
   - Take model's top-20 scored stocks
   - Compare to baseline → if beating baseline, model has alpha
   - F1 score is irrelevant for this analysis

**Medium-term (Next 2 Weeks)**:
1. **Switch from binary classification → continuous return regression**
   - Instead of: "Did stock hit +28%?"
   - Train: "Predict 28D forward return %"
   - This fixes the probability calibration issue fundamentally
   - Expected: F1-like metrics (precision@K) will improve dramatically

---

## Updated Honest Assessment

| Aspect | Before Fixes | After Fixes | Verdict |
|--------|--------------|-------------|---------|
| **AUC (Ranking)** | 0.62–0.74 | 0.64–0.74 | **Flat** — signal unchanged |
| **F1 (Classification)** | 0.00–0.01 | 0.00–0.01 | **Unchanged** — metric is wrong problem |
| **LogLoss (Calibration)** | 0.09–0.50 | 0.04–0.47 | **Improved** — better probabilities |
| **Model Count** | 22 (many weak) | 9 (filtered weak) | **Improved** — less noise |
| **Top-K Precision** | Unknown | Unknown | **Need backtest** to measure |
| **Production Readiness** | ❌ Not ready | ⚠️ Marginally ready | Deploy at 1–2% weight max |

---

## What Should Happen Next

### Priority 1: Feature Population (E-3Y.1)
**Why**: The 4 new features are MISSING. Models can't use signal that doesn't exist.
```
Current: VolatileAtr = -1f (missing) everywhere
Needed: VolatileAtr = computed ATR % for each stock
```

**Impact**: Expected AUC improvement of +2–5 points across all models.

**Effort**: 1–2 hours in FeatureBuilder.

### Priority 2: Measure Top-K Precision via Backtest
**Why**: F1 is wrong metric. Need to measure actual alpha.
```
Question: If I pick top 20 stocks from model today, do they beat baseline?
Measure: Hit rate %, 30d excess return, Sharpe ratio
```

**Impact**: Determine if models should be deployed at all.

**Effort**: 30 min (use existing backtest framework).

### Priority 3: Switch to Continuous Return Regression
**Why**: Binary classification at fixed threshold (0.5) is fundamentally broken for rare events.
```
Current: IsTopQuintileRiser28D = binary label
Better: ReturnPct28D = continuous label (learned by regression)
```

**Impact**: F1-equivalent metrics (precision@K, lift@K) will be meaningful.

**Effort**: 3–4 hours to retrain with new labels.

---

## Final Verdict

### 🔴 Class weighting DID NOT fix the models
- Expected 5–10x F1 improvement → Got 0x (flat or regressed)
- **Reason**: F1 is the wrong metric; models are ranking engines, not classifiers

### 🟡 Disabled weak models DID help (slightly)
- Removed 13 junk models → Less noise in inference
- But top weights (outperformer, penny) still output junk F1 scores

### 🟢 Models DO have ranking signal
- AUC 0.67–0.74 means models can sort stocks by quality
- But binary classification breaks at 0.5 threshold
- For production: measure top-K precision, not F1

### ✅ Next Step: Populate Features + Backtest Impact
- Features not populated → models running on incomplete data
- After population: expect AUC +2–5 points, then backtest to confirm alpha
- Only then decide final ML weight for production

---

## Recommendation

**Stop waiting for F1 to improve. It won't.**

F1 is a red herring. The right metrics are:
1. **AUC** (ranking discrimination) ✅ works for these models
2. **Top-K precision** (practical alpha) ❌ not measured yet
3. **Sharpe ratio** (risk-adjusted return) ❌ not measured yet

**Next week's work plan**:
1. Populate 4 feature columns in FeatureBuilder
2. Retrain models with features
3. Backtest top-20 portfolio vs ConvictionScore baseline
4. If backtest shows +50 bps alpha → restore ML weight to 5%
5. If backtest shows -50 bps → disable ML entirely or switch to regression

**Estimated outcome after feature population**:
- AUC: 0.70–0.76 (modest improvement)
- Hit rate: +3–5% vs baseline (if alpha exists)
- ROI: +30–100 bps additional (if models are useful)

**Confidence level**: Medium. Features will help, but no guarantee models beat baseline.

