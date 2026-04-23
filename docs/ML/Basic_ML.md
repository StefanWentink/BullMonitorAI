Acknowledged Design Decisions
1. TipRanksRating and ZacksRating → Out of scope
Three weeks of data is not enough for a time-series model. FastTree needs hundreds of rows per feature distribution to find stable splits. Both will be removed from MlFeatureVector and MlRawTrainingRow as primary signals. The only exception: TipRanksRating fields that are also independently sourced (e.g. ShortInterestPercent backed by FINRA) could stay if you have a separate longer history for them.
2. TipRanksDrugPipeline → Separate model
Pipeline stocks behave like biotech options — binary outcomes (phase 3 pass/fail) dominate over all other signals. Mixing them into the general model poisons the feature importances. The right approach is a separate DrugPipelineModel trained only on biotech/pharma stocks with pipeline entries. The general model gets HasDrugPipeline: bool as a single exclusion flag only.
3. Data from January 2025, forward-filled daily
You are correct — forward-filling is the right approach. For slowly-changing tables (consensus snapshots weekly, hedge fund quarterly, dividends per quarter) you carry the last known value forward until a newer record arrives. This avoids gaps and reflects what was actually known on each trading day. I'll implement this in MlTrainingDataQuery using the LastOrDefault(r => r.Date <= date) pattern already in place — that is forward-filling.
4. AnalystRating as a rich event, not an aggregate
This is the most important nuance. You are right. The current aggregation (buy%, pt revision, net upgrades) loses critical context:
What's lost	Why it matters
Is this a reiteration or new initiation?	New coverage from a top-ranked analyst is a much stronger signal
Analyst rank + success rate per event	A rank-1 analyst upgrading is 10× more informative than rank-500
Firm identity	Certain firms (Goldman, Morgan Stanley upgrades) have short-term price impact
Consensus shift velocity	3 upgrades in 5 days is different from 3 in 60 days
The fix: treat each AnalystEvent as a weighted contribution rather than an aggregate. I'll introduce a recency-weighted, rank-adjusted event embedding — each of the last N events contributes individually to the feature vector rather than being collapsed into a sum.
---
How to Operate the ML System
What it does
TipRanks data (daily) ──┐
StockPrices (daily) ─────┼──► MlTrainingDataQuery ──► FeatureBuilder ──► FastTree model
Insider / HF / Options ──┘         (EF → raw rows)      (75 features)   (binary classifier)

Inference path (daily):
Latest data ──► InferenceRowAdapter ──► FeatureBuilder ──► MlRisePredictionContributor
                (no DB, uses cached                         ──► ScoreResult(0-100)
                 StockAnalysisData)                         ──► added to weighted score

The model answers: "On this day, is this stock in the top 20% of 30-day relative price risers?" — relative meaning it beat the median stock in the universe by the most.
---
Step-by-step operation
Step 1 — Collect data (already running)
Your sync jobs populate TipRanksAnalystRatings, TipRanksConsensusSnapshots, TipRanksInsiderTransactions, TipRanksOptionsActivity, TipRanksHedgeFundActivity, TipRanksEarningsRecords, TipRanksDividends, and StockPrices from January 2025 onward.
Minimum viable training set: ~200 stocks × 260 trading days = 52 000 rows. With top-20% labeling, ~10 400 positive examples. FastTree needs at least 5 000 positive examples for stable trees — you are close to that threshold now and will be comfortably above it by mid-2025.
Step 2 — Train (POST /api/ml/train)
POST https://localhost:5000/api/ml/train
This fires-and-forgets. Training takes 2–10 minutes depending on stock count and date range. The model is saved to models/rise-predictor.zip.
What happens internally:
1.	MlTrainingDataQuery loads all data for [from, to-30d] (the 30d gap ensures forward prices exist)
2.	FeatureBuilder converts each raw row to a flat MlFeatureVector
3.	LabelAssigner groups by date, ranks stocks by 30D return, labels top 20% as true
4.	FastTree trains on 80% of dates, validates on held-out 20%
5.	If accuracy ≥ MinAccuracyThreshold (default 55%), model is saved; otherwise training is rejected
Step 3 — Check status (GET /api/ml/status)
GET https://localhost:5000/api/ml/status
returns:
{ "modelExists": true, "modelPath": "models/rise-predictor.zip", "lastTrainedUtc": "2025-07-01T03:00:00Z" }

Step 4 — Inference (automatic)
Once the model exists, MlRisePredictionContributor is automatically called during every stock analysis. It adds up to 5 points (with default ScoreWeight=0.05) to the weighted score. The Probability field (0–1) tells you the model's confidence. You can expose this in the StockDetailResult.
Step 5 — Retrain periodically
Retrain monthly (or weekly once you have enough data). Add it to a scheduled job or call the endpoint manually. The model improves as more data accumulates.
---
What to watch for
Signal	Meaning
Accuracy < 55%	Model is no better than random — do not use yet, need more data
AUC > 0.60	Model has real discriminative power
Feature importance (logged during training)	Shows which signals matter most — analysts? insiders? options flow?
Probability > 0.70	Strong positive signal — consider increasing ScoreWeight
---
Now let me make the three concrete code changes: remove TipRanksRating/Zacks features, mark drug pipeline as exclusion-only, and upgrade analyst events to per-event weighted features.
