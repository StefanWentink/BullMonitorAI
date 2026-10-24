# Scoring V3 — Iteration Plan (working backlog)

> Working document for the assistant. Owner decisions are marked **[OWNER]**.
> Status values: `Todo` / `Running` / `Passed` / `Failed` / `Needs-consult`.

## 0. Goal & ground rules

**Goal**
1. Identify stocks that will outperform, preferably **short term (≈5–20 trading days)**.
2. Predict **when the run is over** ("rek eruit") — exit/exhaustion signal.

**Not a goal (yet):** keeping leaves, pillars, weights or the current UI. They are distilled afterwards, only if the new method works.
**[OWNER]** is not attached to leaves/pillars. Distil later and rebuild in the frontend.

**Hard rule — validate every step against the previous one**
After every step:
1. Re-run the previous step's headline metrics on the new setup (no silent drift).
2. Compare against the gate defined for the step.
3. If a gate fails, or the result contradicts an earlier conclusion → **STOP and consult the owner**. Do not continue "to see if it gets better".
4. Write the outcome (numbers, window, data cut-off, git commit) in the Decision Log (section 9).

**Evidence rules**
- Point-in-time only: a feature may use only data known at the signal date (use filing/publish dates, never period-end dates).
- Report **median and IC**, not only mean top-N (outliers like SNDK/MRVL/SIMO dominate the mean).
- Returns overlap → use **non-overlapping samples or block bootstrap by week**; effective N ≪ row count.
- 178 leaves tested = multiple-testing problem → expect false positives; require stability across sub-periods and FDR control.
- Every comparison must use the **same window, universe and data cut-off**; otherwise label it as not comparable.
- Fixed random seeds, fixed tie-breaker, versioned output (commit hash in file header).

## 1. Known starting facts (from the runs of 2026-10-22)

| Fact | Consequence |
|---|---|
| ConvictionScore top-20: +5.8% excess 30d, median +2.8%, hit 58%, top-10% 18.7% | Real but outlier-driven (mean ≈ 2× median) |
| RelativePositioning alone beats composite (+7.8%, top-10% 25%) | Composite dilutes the best signal |
| Top leaves are almost all price momentum (12-1m, SMA200, 52w range) | Engine ≈ momentum screener until proven otherwise |
| Weekly/score deltas are inverse or noise (TechnicalScoreDelta −8.8%, PTDelta −5.8%, BuzzDelta −4.0%) | Short-term "change" signals are trailing, not leading |
| Velocity adds nothing (VelocityAdjusted +3.9% < Conviction +5.8%) | Drop from final score for now |
| Winners and losers are the same names (semis/AI) | Possible sector/regime exposure |
| Tie rate 30–48% | Top-20 not deterministic |
| Analyst/insider data from 2025-03, media 2025-11, options 2024-10, Finviz 2026-04 | Short-history sources cannot be validated across regimes |
| Prices from 2018-12 (6,699 stocks), Edgar fundamentals long, Finra SI from 2017 | Long-history tier can be validated across 2019–2026 |
| Provider availability report shows negative "Available" | Reporting bug or semantic mismatch — check before relying on it |

## 2. Data tiers (decides what can be proven)

| Tier | Sources | History | Use |
|---|---|---|---|
| **A — long** | StockPrice (OHLCV), Edgar fundamentals, Finra short interest, TipRanks quarterly ratios/earnings records, SPY | 2018-12 → now | Build + validate across regimes (2019 bull, 2020 crash, 2021 mania, 2022 bear, 2023–26) |
| **B — medium** | TipRanks consensus snapshots (2009 but sparse), hedge funds (2023-06), options (2024-10) | 1.5–3 yr | Validate on single regime; treat as candidate only |
| **C — short** | Analyst ratings/insider (2025-03), blogger (2025-04), Finra daily SV (2025-04), media (2025-11), Finviz (2026-04) | < 20 months | Event studies only; no weighting until history grows |

Principle: **the core method must work on Tier A**. Tier B/C may only be added if they show incremental value on the window where they exist.

## 3. Phase plan

### Phase 0 — Foundations: can we trust the measurement?
Status: `Todo`

| # | Task | Output |
|---|---|---|
| 0.1 | Point-in-time audit per source (which date column is "known at"?). Edgar: filing date vs `PeriodEnd`; earnings records with dates in 2027; consensus snapshots | Table: source → known-at column → lag |
| 0.2 | Survivorship audit: are delisted/merged stocks in `StockPrice`? Are there stocks with price history that stops abruptly? Penny/illiquid share of top picks | Count + decision on filters |
| 0.3 | Universe definition: min price, min dollar volume (20d), min market cap, exclude lottery stocks (reuse `FilterLotteryStocks` logic) | One universe function used by all later tests |
| 0.4 | Return engine check: adjusted prices (splits/dividends), gaps, outlier returns (e.g. TPC −76%) | Data quality report |
| 0.5 | Fix/explain provider-availability negative counts | Note in findings |
| 0.6 | Determinism: tie-breaker, seeds, fixed as-of date | Reproducible runs |

**Gate 0:** reproduce the existing ConvictionScore and RelativePositioning numbers within ±0.3% on the same window using the new harness. If not → stop, find out why.

### Phase 1 — Define the target (what exactly do we predict?)
Status: `Todo`

Explicit labels (all excess vs SPY, and sector-adjusted variant):
- **Entry labels:** forward excess return at 5, 10, 20 trading days; "top-decile outperformer" (binary); risk-adjusted (return / forward vol); max favourable excursion within 20d.
- **Exhaustion labels** (for "rek eruit"): within the next N days (5/10/20) does the stock (a) draw down ≥ X% from its running peak, (b) underperform SPY by ≥ Y%, (c) fall below its 20d/50d average? Evaluate X, Y at several levels (e.g. 8/12/20%).
- Non-overlapping sampling plan (e.g. one observation per stock per 5/10/20 days) next to the overlapping version.

**Gate 1:** label base rates are sane per year (e.g. exhaustion rate not 5% in 2025 and 40% in 2022 without explanation). Show base rates per regime. If a label is unstable → redefine before continuing.

### Phase 2 — Baselines (the bar to beat)
Status: `Todo`

| Baseline | Description |
|---|---|
| B0 | Random top-20 from universe (seed-averaged) |
| B1 | 12-1 month momentum rank |
| B2 | Short-term reversal (1-week/1-month) — the usual counter-signal at short horizons |
| B3 | 52-week-high proximity |
| B4 | Current ConvictionScore / RelativePositioning (existing engine, frozen snapshot) |
| B5 | Equal-weight of B1 + 52w-high + low volatility |

Metrics for all: mean/median excess, hit rate, top-decile rate, **IC and ICIR per week**, decile spread, turnover, sector concentration, results per year/regime and per half-window.

**Gate 2:** B1 and B4 must be reproducible and B4 must be compared to B1 on the **same window**. If B4 − B1 ≈ 0 (within bootstrap CI) → the engine adds nothing beyond momentum; record it and consult before building on it.

### Phase 3 — Incremental alpha: what is NOT just momentum? (key analysis)
Status: `Todo`

Methods, in this order:
1. **Double sort:** within each momentum tercile/quintile (per week), measure the leaf's Q1−Q5 spread. Leaves surviving inside every momentum bucket carry independent information.
2. **Residualisation:** regress forward excess return on momentum factors (12-1, 6m, 1m, SMA200 distance, 52w proximity, vol) per date (Fama–MacBeth style); test the leaf's coefficient, t-stat with Newey-West/block-bootstrap by week.
3. **Orthogonalised IC:** IC of (leaf residualised on momentum cluster) vs forward return.
4. **Sector-neutral and size-neutral** versions of 1–3.
5. **Stability:** same result in first half vs second half; Tier A leaves also across 2019–2026.
6. **Multiple-testing control:** Benjamini–Hochberg FDR across all leaves; report how many survive.
7. **Redundancy clustering:** correlate leaves (rank correlation); keep one per cluster (e.g. `PerfRanking` = `PerfQuarter`).

Candidate families to test explicitly (not necessarily existing leaves):
- Price/volume: trend quality (R² of log-price), volatility contraction, volume surge, relative strength vs sector, gap behaviour, distance to highs, accumulation/distribution.
- Fundamentals/earnings: growth acceleration, margin trend, surprise magnitude/streak, estimate revisions (Tier A where possible).
- Analyst: PT raise ratio, consensus quality, **PT upside consumed** (exhaustion input).
- Short interest level/change (Finra bi-weekly, long history).

**Gate 3:** at least a handful of independent, stable factors survive (positive incremental IC in both halves, FDR-controlled). If **none** survive → conclusion "price momentum only". Consult the owner: decide between (a) a great momentum + exhaustion system, (b) sourcing new data (see BACKLOG data gaps), (c) stop.

### Phase 4 — Short-horizon behaviour (5–20 days)
Status: `Todo`

Existing tests measure 14d/30d and 4–12w with skip-periods. The goal is short term, so re-run Phases 2–3 at 5/10/20 trading days:
- Does the 12-1m momentum edge hold at 5–10 days, or does short-term reversal dominate?
- Which factors work at which horizon (horizon-decay curve per factor)?
- Event studies (not weekly rankings) for sparse events: PT raise cluster, upgrade, insider cluster buy, earnings beat/surprise, 52w-high breakout, volume breakout, gap-up. Window: day 0 … +60, vs matched controls (same sector/size/momentum).

**Gate 4:** horizon where the signal is strongest and survives costs (assume e.g. 10–20 bps per side plus slippage for small caps; report turnover). If the edge exists only at 4–12 weeks → tell the owner; "short term" expectation must be reset.

### Phase 5 — Exhaustion model ("when is the rek eruit")
Status: `Todo`

Condition on stocks that already ran (e.g. top-quintile 1–3 month return) and predict the exhaustion labels from Phase 1.

Candidate features (all point-in-time):
- Extension: distance above SMA20/50/200 in ATR/vol units, RSI/overbought, days since last 5% pullback, run length (consecutive up weeks).
- Volume: climax/blow-off volume, volume divergence (price up, volume down), up/down volume ratio.
- Momentum decay: slope of relative strength, rate of change of momentum, failed breakouts.
- Volatility: vol expansion, ATR % vs 60d average.
- Valuation/expectation: PT upside consumed, forward PE expansion, consensus crowding, short-interest squeeze fading.
- Calendar: days to earnings, post-earnings drift status.
- Market regime: SPY trend, breadth, VIX proxy (if available).

Method: start with simple monotone tests (decile of each feature → exhaustion probability), then logistic / small gradient-boosted tree with walk-forward; compare with a naive rule (e.g. 2×ATR trailing stop, close < 20d average).

**Gate 5:** exhaustion signal must beat naive exits **out-of-sample** (precision/recall at fixed alert rate, avoided drawdown vs the cost of leaving early). If it cannot beat a trailing stop, say so and ship the trailing stop.

### Phase 6 — Combine (entry + exit) and test as a system
Status: `Todo`

- Simple combination first: equal-weight rank of surviving factors (Phase 3) + exhaustion filter (Phase 5). No hand-tuned weights.
- Variants: rolling-IC weights, ridge. ML (existing `BullMonitor.ML`) only as an **upper-bound comparator**; keep the simple model unless ML clearly wins out-of-sample.
- Portfolio simulation: top-N, holding rules, exit on exhaustion, sector cap, liquidity cap, costs. Report CAGR-equivalent, hit rate, drawdown, turnover, exposure.
- **Purged walk-forward** with embargo equal to the label horizon; final untouched holdout (most recent N months) used once.

**Gate 6:** beats B1 and B4 in walk-forward and on the holdout, in ≥ 2 sub-periods, after costs, with sector exposure reported. Otherwise revert to the best baseline and consult.

### Phase 7 — Robustness & regime
Status: `Todo`

- Parameter sensitivity (±20% on thresholds) — performance must be stable, not a spike.
- Remove the top 5 best picks and re-evaluate (outlier dependence).
- Remove semis/AI (sector ablation), then re-evaluate.
- Regime splits: bull / bear / sideways / high-vol (SPY-based); 2020 and 2022 on Tier A.
- Momentum-crash scenario (sharp reversal months): drawdown behaviour with and without vol-scaling.

**Gate 7:** acceptable degradation in the worst regime; if the system is only good in "AI-bull" regime → document and consult on regime filter.

### Phase 8 — Distil and productise
Status: `Todo`

Only after Gates 3–7 pass:
1. Distil surviving factors → minimal set of "signals" with plain definitions (replace leaves/pillars where possible).
2. Implement as a versioned engine next to the existing one (provider/strategy pattern); keep old engine for A/B tracking.
3. Persist score history for the new engine so live tracking continues (forward test is the real final validation).
4. Expose: entry rank + confidence band, exhaustion alert, reasons (top contributing factors), backed by backend (E-28 backend-first).
5. Frontend redesign aligned with E-26.
6. Monitoring: weekly IC, drift of score distribution, decay alarm per factor, regression suite (golden baseline) in CI.

**Gate 8:** live/forward results over ≥ 8–12 weeks are in line with backtest expectation; otherwise investigate before expanding.

## 4. Harness additions needed in `BullMonitor.Backtest`

| Component | Purpose |
|---|---|
| `Universe` filter | Consistent liquidity/price/market-cap filter |
| `ForwardReturnLabeler` | Entry + exhaustion labels at several horizons, point-in-time |
| `IcCalculator` | Rank IC per date, ICIR, bootstrap CI by week block |
| `DoubleSortAnalyzer` / `FamaMacBeth` | Incremental alpha vs momentum |
| `PurgedWalkForward` | Train/test splits with embargo |
| `BaselineScenarios` | B0–B5 in one comparable report |
| `EventStudyEngine` | Sparse-event analysis with matched controls |
| `ReportWriter` v2 | Single scorecard (CSV + MD), commit hash, window, universe size, data cut-off, seeds |

Keep existing scenarios untouched (regression reference); add new scenarios beside them.

## 5. Release scorecard (same for every iteration)

Window / universe size / data cut-off / commit — then per horizon (5/10/20d):
mean + median excess, hit rate, IC, ICIR, top-decile rate, decile spread, turnover, cost-adjusted excess, sector concentration, top-5-removed excess, first-half vs second-half, per-regime, exhaustion precision/recall at fixed alert rate.

## 6. Risks & traps to watch

- Look-ahead through period-end dates or later-restated data.
- Survivorship bias and illiquid/penny picks inflating means.
- Overlapping-return significance inflation.
- Sector/regime bet mistaken for stock-picking skill (semis/AI).
- Overfitting on 20 months; tuning many leaves/weights.
- Score ties → arbitrary ordering.
- Short history sources (C-tier) given weight too early.
- Momentum crashes (sharp reversals) after strong runs.
- Changing several things at once → cannot attribute effects (**one change per iteration**).

## 7. Consult triggers (stop and talk to the owner)

- Any gate fails or is ambiguous.
- Result contradicts an earlier decision-log entry.
- Edge disappears after costs, or only exists at long horizons (not short term).
- Only price momentum survives Phase 3.
- Exhaustion model does not beat a trailing stop.
- New data/provider is needed, or scope (universe, horizon) should change.

## 8. Re-validation checklist (run at the end of every step)

- [ ] Re-ran previous step's headline metric with the current harness; matches within tolerance
- [ ] Same window/universe/data cut-off as the comparison
- [ ] Median and IC reported, not only mean
- [ ] First-half vs second-half stable
- [ ] Outlier removal (top-5) does not flip the conclusion
- [ ] Costs included where relevant
- [ ] Decision Log updated
- [ ] Next step still makes sense given the result (else consult)

## 9. Decision log

| Date | Step | Result (numbers) | Gate | Decision / next |
|---|---|---|---|---|
| 2026-10-22 | Baseline analysis of existing engine | Conviction +5.8% / med +2.8%; RP +7.8%; Tier-1 leaves are price momentum; delta leaves inverse | n/a | Start Phase 0; do not tune weights before Phase 3 |

- 2026-10-24: Phase 0 done. Look-ahead + split fixes applied, Gate 0 not reproducible by design, new baseline in SCORING-V3-PHASE0-RESULTS.md. Phase 1 = price/volume only; start daily snapshots of non-price sources.
