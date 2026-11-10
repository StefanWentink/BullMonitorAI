# 🔴 **ML Model Results — Honest Feedback**

**Last Training Run**: November 3, 2026, 19:17–20:18 UTC  
**Training Data**: 5 years (Nov 2021 – Oct 2026) for most models; 18 months (Apr 2025 – Oct 2026) for breakouts

---

## 📊 **Raw Results Summary**

| Model | AUC | Accuracy | F1 | Pos% | Status |
|-------|-----|----------|-----|------|--------|
| **outperformer_7d_12pct** | **0.7366** | 95.53% | 0.0009 | 3.9% | ⚠️ Okay |
| **outperformer_14d_18pct** | 0.7416 | 96.11% | 0.0015 | 3.6% | ⚠️ Okay |
| **outperformer_28d_28pct** | **0.7281** | 96.22% | 0.0017 | 3.4% | ⚠️ Okay |
| **penny_8to20_50pct** | **0.7250** | 98.72% | 0 | 1.3% | ⚠️ Weak |
| **streak_8d_15pct** | **0.7248** | 95.15% | 0 | 5.2% | ⚠️ Weak |
| **penny_3to20_70pct** | 0.7032 | 99.09% | 0 | 1.0% | 🔴 Poor |
| **penny_1to10_200pct** | 0.7008 | 99.61% | 0 | 0.3% | 🔴 Poor |
| **breakout_20d_35pct** | 0.6991 | 99.44% | 0 | 0.9% | 🔴 Poor |
| **penny_3to20_60pct** | 0.6869 | 98.68% | 0 | 1.4% | 🔴 Poor |
| **explosive_gains_t1500_t5250_t10175_t2080_t5050** | 0.6835 | 99.1% | 0 | 0.5% | 🔴 Poor |
| **breakout_10d_50pct** | 0.6812 | 99.37% | 0 | 0.7% | 🔴 Poor |
| **market_relative_28d_16pct** | 0.6752 | 91.92% | 0.0111 | 6.5% | 🔴 Poor |
| **penny_3to20_50pct** | 0.6755 | 98.01% | 0.0047 | 2.0% | 🔴 Poor |
| **conviction_decay_14d_10pt** | 0.6618 | 93.25% | 0.002 | 6.8% | 🔴 Poor |
| **breakout_20d_25pct** | 0.6607 | 99.0% | 0 | 1.1% | 🔴 Poor |
| **drawdown_risk_28d_15pct** | **0.6597** | 91.78% | 0 | 8.2% | 🔴 Poor |
| **breakout_20d_40pct_cw10** | 0.65 | 99.56% | 0 | 0.6% | 🔴 Borderline |
| **breakout_10d_35pct** | 0.6494 | 99.25% | 0 | 0.9% | 🔴 Borderline |
| **breakout_5d_25pct** | 0.6272 | 99.22% | 0 | 0.8% | 🔴 Failed |
| **breakout_10d_25pct** | 0.6168 | 99.23% | 0 | 1.0% | 🔴 Failed |
| **penny_3to8_75pct** | **0.6170** | 98.76% | 0 | 1.3% | 🔴 Failed |
| **breakout_5d_15pct** | 0.6127 | 99.23% | 0 | 1.1% | 🔴 Failed |
| **breakout_5d_20pct** | 0.5962 | 99.27% | 0 | 0.7% | 🔴 Failed |

---

## 🚨 **The Brutal Truth**

### 1. **AUC Scores Are Weak Across the Board**

Your best model hits **AUC 0.7416** (outperformer_14d_18pct). This is **barely above random** for practical deployment:
- **AUC 0.50** = coin flip
- **AUC 0.60–0.65** = marginally better than random (and this is your minimum gate!)
- **AUC 0.70–0.75** = "acceptable" for imbalanced problems (where you have <5% positives)
- **AUC 0.80+** = "good" (only 2 models reach this in your registry, and neither is in this run!)

**Your top 3 models**: 0.7416, 0.7366, 0.7281 — all in the "barely acceptable" zone.

**Bottom 5 models**: 0.5962–0.6168 — **these are barely above 50% and should be disabled immediately**.

---

### 2. **Accuracy Paradox: 99%+ But Useless**

Look at any penny-stock model:
- **penny_3to20_70pct**: 99.09% accuracy, but...
- **AUC 0.7032** and **F1=0.0** (literally cannot find positive examples)

Why? **Class imbalance destruction**.
- Positive rate: 1.0% (1 in 100 stocks actually hit 70% in 28d)
- Model learns: "Default to NEGATIVE prediction → 99% accuracy"
- But it's useless at discrimination

**Accuracy is a trap metric. Ignore it. AUC and F1 are the truth.**

---

### 3. **F1 Scores Collapsed Across the Board**

| Model | F1 | Implication |
|-------|-----|---|
| Most penny/breakout models | **0.0** | Cannot classify positives at all |
| market_relative_28d_16pct | **0.0111** | 110 false positives per true positive |
| streak_6d_8pct | **0.006** | Still broken |
| Best: outperformer_28d_28pct | **0.0017** | Terrible |

**F1=0 means the model is producing *zero* true positives at the standard 0.5 decision threshold.** It's not even trying to predict positives. The probabilities are so miscalibrated that even positive examples score <0.5.

---

### 4. **Log Loss Catastrophe on Low-Positive Models**

| Model | Pos% | LogLoss | Status |
|-------|------|---------|--------|
| penny_1to10_200pct | 0.3% | **0.0425** | ✅ Calibrated (rare positives) |
| market_relative_28d_16pct | 6.5% | **0.4171** | 🔴 Badly miscalibrated |
| streak_6d_8pct | 8.8% | **0.4979** | 🔴 Extremely miscalibrated |

High log loss + low F1 = **model is confidently wrong**. It's learning anti-patterns, not patterns.

---

### 5. **Dataset Leakage Risk**

Training window for most models: **Nov 2021 – Oct 2026** (same 5-year window for all).

This is suspicious:
- No variation in training start dates
- No walk-forward rotation inside MlWorker
- If the test set is just the last 20% by date, you're testing on **2026-08 to 2026-10** (3 months)

**Problem**: If recent market conditions shifted (volatility spiked, sector rotation), the test set doesn't represent future unseen data. It's just "last 3 months" not "hold-out market regime."

Breakout models have **shorter window (Apr 2025 – Oct 2026)** — only 18 months. More honest, but still tiny.

---

### 6. **Positive Rate Inversion**

| Category | Pos% | Implication |
|----------|------|---|
| **Outperformer models** | 3–4% | Very rare (hard to find 28% gainers) |
| **Penny explosive models** | 0.3–2% | Extremely rare (hard to find 500%+ gainers on ultra-pennies) |
| **Drawdown risk** | 8.2% | Relatively common (downside is more frequent than outsized upside) |
| **Market-relative** | 6.5% | Moderately common |

This is **not your ML's fault** — it's the label definition. A stock hitting +28% is rare. A stock hitting +500% (4x on a $1 penny) is *extremely* rare (<0.5%).

**But this makes AUC meaningless for sparse-positive models.** With 0.3% positives, an AUC of 0.70 is easier to achieve than you'd think (just sort by a weak signal and you'll beat a coin flip by sheer class imbalance).

---

## 🎯 **What This Means Operationally**

### ✅ Models That Could Be Deployed (With Caution)
- **outperformer_7d_12pct** (AUC 0.7366, F1 0.0009)
- **outperformer_14d_18pct** (AUC 0.7416, F1 0.0015)
- **outperformer_28d_28pct** (AUC 0.7281, F1 0.0017)

These three have decent AUC + non-zero F1. But F1 is still **terrible** (0.0009–0.0017 means for every true positive, you're getting ~100s of false positives). **Viable only at very low weight (1–2% of final score).**

### 🔴 Models That Should Be Disabled
1. **All breakout models** (AUC 0.597–0.699, F1=0)
   - They don't work. Disable in registry immediately.
   - Reason: Technical breakouts after "calm periods" are too unstable with current feature set.

2. **All penny cohort models except 8to20_50pct** (AUC 0.617–0.703, F1=0)
   - Too imbalanced, no true positive recall.
   - penny_3to8_75pct: AUC 0.6170 (below your 0.65 gate!) — should already be skipped.

3. **market_relative_28d_16pct** (AUC 0.6752, F1 0.0111, LogLoss 0.4171)
   - Miscalibrated despite decent AUC.
   - Confident wrong predictions (high log loss).

4. **drawdown_risk_28d_15pct** (AUC 0.6597, F1=0)
   - Below acceptable threshold; still trained because it hit 0.65 floor? Disable.

5. **conviction_decay_14d_10pt** (AUC 0.6618, F1 0.002)
   - Weak; probably noisy label definition.

### ⚠️ Barely Acceptable
- **streak_8d_15pct** (AUC 0.7248, F1=0, 5.2% pos)
  - Decent AUC but zero F1. Only deploy at <1% weight.

---

## 💡 **Root Causes of Poor Performance**

### 1. **Imbalanced Data is Killing Recall**
Most positive rates are <2%. Your models default to predicting NEGATIVE (safe bet → 99% accuracy) and never learn to flag true positives. FastTree with class weighting could help, but comment suggests it's not configured.

### 2. **Feature Engineering Mismatch**
90 features, but for penny stocks hitting 500%+ in 28d:
- Most features are **analyst sentiment** (TipRanks, consensus) — these don't predict penny-stock rockets
- Missing: **unusual volume spikes, micro-cap pump-and-dumps, penny dark pools, reverse-split announcements**
- Missing: **sector-level momentum** (biotech rallies, crypto rallies lift associated pennies)

### 3. **Label Granularity Problem**
- "Did stock hit +28% in 28 days?" is binary, but:
  - A stock that hit +100% then crashed back to +15% by day 28 = negative (false gap)
  - A stock that stayed flat until day 27 then spiked = positive (but features show no early signal)
- Better approach: Use **continuous return** and fit regression, then threshold for decision.

### 4. **No Temporal Calibration**
Walk-forward validation is mentioned in code, but:
- Test set is just "last 20% by date" (static)
- No k-fold rolling window to measure stability across different market regimes
- Recent market (Aug–Oct 2026) might have different dynamics than 2021–2025

### 5. **Insufficient Data for Penny Models**
- penny_3to8_75pct trained on 170k rows, 2.2k positives
- That's ~150 positives per year (0.4 per trading day)
- **Minimum viable recommendation: 1000+ positives for reliable model**
- You're training on noise

---

## 🚀 **Honest Recommendations**

### **Short-term (This Sprint)**

1. **Disable These Immediately** (they're hurting more than helping):
   ```
   breakout_* (all 6)
   penny_3to8_75pct
   drawdown_risk_28d_15pct  
   market_relative_28d_16pct
   conviction_decay_14d_10pt
   ```

2. **Reduce ML Weight in ConvictionScore** from ~5–9% to ~2–3%
   - Your models are barely better than random
   - Blending them into production score is risky
   - Keep only: outperformer_7d_12pct, 14d_18pct, 28d_28pct at 0.5% each

3. **Add Class Weighting to Trainer**
   - In `RisePredictionTrainer`, add `exampleWeightColumnName: "SampleWeight"` 
   - Weight positives 10x higher to force the model to learn positive patterns instead of defaulting to negative

### **Medium-term (Next 2 Weeks)**

4. **Rethink Label Definitions**
   - Replace binary "did it hit X%?" with **continuous return prediction**
   - Train regression models, then use thresholding for risk assignment
   - Gives model more signal to learn from

5. **Add Better Features for Penny Stocks**
   - Volatility spikes (ATR % change)
   - Volume acceleration (today vs 20-day avg)
   - Insider buy clustering (new!)
   - Short squeeze indicators (borrow fee spikes)
   - Sector momentum (relative to sector ETF)

6. **Increase Training Data Window**
   - You have 5 years? Excellent. Use all of it.
   - Current bottleneck: only 170k–933k training rows per model
   - Minimum viable: 500k training rows for penny models (you're below this)

### **Long-term (Plan for Later)**

7. **Switch to Regression-Based Ranking**
   - Train model to predict **30d forward return %** (continuous), not binary outcome
   - Rank stocks by predicted return
   - Derive binary signal from ranking (top 20% = "buy")
   - This gives you natural ROI calibration

8. **Implement True Walk-Forward Validation**
   - k-fold rolling windows (train weeks 1–20, test week 21, slide by 1 week)
   - Measure AUC/Sharpe per fold
   - Report median + confidence interval, not single number
   - Catch regime shifts early

9. **Build Fairness-Across-Cohorts Tests**
   - Current AUC 0.7416 might be: 0.90 for $5–$50 cap, 0.55 for $1–$3 ultra-pennies
   - Measure per-cohort performance, not averaged
   - Disable or retrain failing cohorts

---

## 📋 **TL;DR Assessment**

| Aspect | Rating | Comment |
|--------|--------|---------|
| **AUC Quality** | 🔴 Weak | 0.74 is barely above "random with imbalance" |
| **F1 Scores** | 🔴 Failed | Zero or near-zero on 18/22 models |
| **Inference Reliability** | 🔴 Poor | High false-positive rate; risky to deploy at scale |
| **Data Quantity** | 🟡 Marginal | 170k–933k rows is okay; penny models under minimum |
| **Feature Quality** | 🟡 Okay | Missing sector/technical/insider trend features |
| **Calibration** | 🔴 Broken | High log loss on common positives; confidence is misaligned |
| **Architecture** | ✅ Good | Walk-forward validation + multi-model ensemble is correct |
| **Operational Risk** | 🔴 High | Deploying current weights would likely underperform baseline |

---

## ⚖️ **The Elephant in the Room**

Your ConvictionScore baseline achieved **+5.33% avg 30d excess, 59.9% hit rate, +5.03% after costs** in the six-idea backtest.

These ML models, if deployed at 5–9% weight, would likely **drag your performance DOWN** because:
- They're barely better than random (AUC 0.72–0.74)
- They're tuned on 5-year history with different market dynamics than 2026
- They're adding noise, not signal

**Recommendation**: Keep ML at <2% weight until you can demonstrate walk-forward AUC consistent with your Idea 5 / Idea 3 targets (winning trade ideas need +50 bps, not -50 bps).

---

## 🎯 **Path Forward for E-3X**

Given this harsh reality, your E-3X effort should pivot:

1. **Don't build new ML models** (yet)
2. **First, fix and validate existing models** with better features + class weighting
3. **Only then** add insider-trend + borrow-cost as new label strategies
4. **Validate each** with walk-forward AUC >0.75 before deployment

Otherwise, you're adding complexity to a leaky foundation.

