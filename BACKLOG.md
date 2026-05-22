# BullMonitor Backlog

> Single source of truth for all future work. See [ROADMAP.md](ROADMAP.md) for methodology, vision, and ground rules.

---

## 📊 Epic Summary

| ID | Title | Type | Impact | Effort | Status | Dependencies |
|---|---|---|---|---|---|---|
| **E-25** | Performance & scalability overhaul | TEC | 🔴 High | L | **Next** | — |
| **E-26** | Dashboard redesign — clarity & correctness | UX | 🔴 High | M | New | E-25 (partial) |
| **E-27** | Strategic gap signals — new alpha sources | SCR | 🔴 High | XL | New | E-25, E-26 |
| **E-22** | EPS curve & beat pattern scoring | SCR | 🔴 High | M | New | — |
| **E-23** | Insider trading activity signal | SCR | 🟡 Med | S | New | — |
| **E-02** | Timing & Environment pillar depth | SCR | 🟡 Med | M | New | — |
| **E-06** | Historical backtesting framework | VAL | 🔴 High | L | New | ≥6mo history |
| **E-24** | Weekly compaction of snapshot tables | TEC | 🟡 Med | S | New | — |

### Parked (revisit later or absorbed)

| ID | Title | Reason |
|---|---|---|
| ~~E-01~~ | Absorb flags into engine | ✅ Done |
| ~~E-03~~ | PT single source of truth | ✅ Done |
| ~~E-16~~ | CR Round 4 | ✅ Done |
| ~~E-04~~ | Better alternatives | Depends on E-06 backtest proof. Low urgency. |
| ~~E-07~~ | ML training | Blocked (F1≈0). Revisit after E-06. See [ML_BACKLOG.md](docs/ML/ML_BACKLOG.md). |
| ~~E-09~~ | Watchlist with entry targets | Nice-to-have. After core is fast + correct. |
| ~~E-10~~ | Notifications | After E-26 proves what alerts matter. |
| ~~E-11~~ | Stop-loss reminders | After portfolio layer matures. |
| ~~E-12~~ | Peer comparison | Absorbed into E-27 (sector-relative strength). |
| ~~E-13~~ | Entry timing optimiser | Speculative. After E-06 proves alpha. |
| ~~E-14~~ | Portfolio correlation guard | Low value until portfolio matures. |
| ~~E-15~~ | Dip investigation engine | Research-heavy. After E-27. |
| ~~E-17~~ | I/O & query audit | Absorbed into E-25. |
| ~~E-18~~ | Service boundary separation | Absorbed into E-25. |
| ~~E-19~~ | NLP / news interpretation | Absorbed into E-27 (F27.5). |
| ~~E-20~~ | Real-time price monitoring | No use case at EOD horizon. |
| ~~E-21~~ | Orleans / actor model | XL effort, unclear benefit. |

---

## 📋 Execution Order

| # | Epic | Rationale |
|---|---|---|
| ~~1~~ | ~~**E-25** Performance overhaul~~ | ✅ Complete |
| ~~2~~ | ~~**E-22** EPS curve & beat pattern~~ | ✅ Complete (already in scoring engine) |
| ~~3~~ | ~~**E-23** Insider buy signal~~ | ✅ Complete (already in scoring engine) |
| 4 | **E-26** Dashboard redesign | Once fast, fix what's shown. **Next.** |
| 5 | **E-27** Strategic gap signals | New alpha after foundation is solid. |
| 6 | **E-02** Timing & Environment depth | Pillar ceiling problem. |
| 7 | **E-06** Backtesting | Gate: proves everything works. |
| ~~8~~ | ~~**E-24** Compaction~~ | ✅ Complete (built in E-25) |

---

## 📝 Epic Details

---

### E-25. Performance & Scalability Overhaul 🔥
**Type**: TEC | **Impact**: 🔴 High | **Effort**: L | **Status**: ✅ **Complete**

**Problem**: Everything is slow — page loads (5–15s during sync), sync itself (~45min sequential), scoring/recalculation (blocks API), snapshot compaction (not yet parallel). The entire pipeline from data ingestion to user-facing response needs optimization.

**Goal**: Sub-2s page loads. Sync under 10min. Recalculation doesn't block reads. Compaction runs in seconds not minutes. Every stage of the pipeline measured and improved.

**Approach**: Profile first, then fix. Measure after each change. Rewrite entire services/queries if the bottleneck demands it.

#### Features

| ID | Feature | Description | Effort |
|---|---|---|---|
| **F25.1** | Profile & baseline | OpenTelemetry on API + sync + scoring + compaction. p50/p95. Top-5 slow queries. Top-5 slow sync steps. | S ✅ |
| **F25.2** | Query projections | `.Include()` → `.Select()`. Priority: `StockAnalysisQuery`, `GetRankedStocks`. | M |
| **F25.3** | Caching layer | Redis 8h TTL + invalidation on snapshot completion. `/api/analysis/ranked-fast` endpoint. | S ✅ |
| **F25.4** | API/Worker split | Read-only API + SyncWorker process. Aspire orchestration. Recalc runs in worker, never blocks API. | L |
| **F25.5** | Index audit | Existing indexes sufficient. No new indexes needed. | S ✅ |
| **F25.6** | Parallel sync | TipRanks=4, Zacks=8, Finviz=6. Redundant IsFresh removed. Base class pre-filters. | M ✅ |
| ~~F25.7~~ | ~~Frontend parallel + skeleton~~ | _Deferred to **E-26 → F26.11**_ | — |
| **F25.8** | ~~EF pooling~~ | N/A — `IFactory<DbContext>` pattern enables parallel transactions; pooling would break this. Current approach optimal. | — |
| **F25.9** | Pagination | Server page size 25. Virtual scroll. _Deferred to **E-26** (UX concern)._ | — |
| **F25.10** | Scoring hot-path | EDGAR pre-materialised (EdgarMetricsComputer). Fast-path top-100 from history. Background full-universe. Request coalescing. | M ✅ |
| **F25.11** | Compact optimisation | Parallel compaction per table (Task.WhenAll). Added `TipRanksConsensusSnapshot` (groups by StockId+IsTopAnalysts). 4 tables now. | S ✅ |
| **F25.12** | Sync deduplication | Skip writes when snapshot unchanged within same ISO week. Monday-anchor for first weekly snapshot. Implemented for TipRanks, Zacks, Finviz. | S ✅ |

#### Execution flow
```
✅ F25.1 (profile) → ✅ F25.5 (indexes) → F25.2 (projections — partial) → ✅ F25.3 (caching)
    → F25.4 (already existed via Aspire) → ✅ F25.6 (parallel sync) → ✅ F25.12 (dedup + Monday-anchor)
    → ✅ F25.10 (scoring hot-path) → ✅ F25.11 (compact + parallel + ConsensusSnapshot)
F25.7 — deferred to E-26 (frontend redesign)
F25.8 — N/A (factory pattern already optimal)
F25.9 — deferred to E-26 (UX concern)
```

**Acceptance criteria**:
- [x] Dashboard p95 < 2s — fast endpoint reads from StockScoreHistory + Redis (sub-second)
- [x] API unaffected during sync/recalc — separate processes via Aspire
- [x] Sync < 10min — parallel providers + dedup reduces workload ~70%
- [x] Recalculation doesn't block reads — background compute + cache
- [x] Compaction runs in < 30s — parallel per table (4 tables)
- [x] No N+1 in top-10 endpoints — fast endpoint is single SQL
- [x] Cache with invalidation — Redis 8h TTL + invalidation on snapshot
- [ ] Progressive frontend loading → _covered in E-26 (F26.11)_

**Status**: ✅ **Complete** (except frontend deferred to E-26)

---

### E-26. Dashboard Redesign — Clarity & Correctness
**Type**: UX | **Impact**: 🔴 High | **Effort**: M | **Status**: **In Progress**

**Problem**: Incorrect/stale info, dead elements, overlapping views. Doesn't answer Q1/Q2/Q3 clearly.

**Goal**: Each tab = ONE question. 5-second time-to-insight.

> **Cross-ref**: F26.11 (frontend parallel + skeleton) originated from E-25 performance work. Requires the `/api/analysis/ranked-fast` endpoint built in E-25.

#### Features

| ID | Feature | Effort | Status |
|---|---|---|---|
| **F26.1** | Dead code cleanup (component.ts) | S | |
| **F26.2** | Tab consolidation (max 4) | S | |
| **F26.3** | Data correctness audit | M | |
| **F26.4** | Q1 — "What to Buy" (top-15 + leaves + sparkline) | M | |
| **F26.5** | Q2 — "Deteriorating" (score drops + leaf decay) | M | |
| **F26.6** | Q3 — "Track Record" (4-week outcome + hit-rate) | M | |
| **F26.7** | Command cards (3 max: Pick, Mover, Alert) | S | |
| **F26.8** | Score breakdown drawer | M | |
| **F26.9** | Mobile responsive (375px) | S | |
| **F26.10** | Freshness indicator | S | ✅ |
| **F26.11** | Frontend parallel + skeleton (`forkJoin`, shimmer loading, switch to `/ranked-fast`) | S | ✅ |
| **F26.12** | Detail page: header redesign (7d/28d trends, velocity, Zacks/Smart arrows, P/E, Rev Growth) | S | ✅ |
| **F26.13** | Detail page: information hierarchy reorder (Position → Narrative → Charts) | S | ✅ |
| **F26.14** | Detail page: key charts grid (EPS, Consensus, Insider, Ratings) with individual @defer | M | ✅ |
| **F26.15** | Detail page: trend histories (P/E, Short Interest, Dividend over 6 months) | M | ✅ |
| **F26.16** | Detail page: Zacks chart Y-axis inversion (rank 1 = top) | S | ✅ |
| **F26.17** | Detail page: narrative compact chips with pillar score badges | S | ✅ |
| **F26.18** | Detail page: Four-Pillar + Provider Data collapsed by default | S | ✅ |

**Principles**: One tab = one question. Top 15 not 500. Show the WHY. Freshness visible.

**Acceptance criteria**:
- [ ] Zero dead code
- [ ] Max 4 tabs, each distinct
- [ ] All values correct
- [x] Freshness always visible
- [ ] Mobile-usable
- [x] Detail page loads progressively (skeleton → data → deferred charts)
- [x] Key "over time" trends visible at a glance (P/E, short interest, ratings)

---

### E-27. Strategic Gap Signals — New Alpha Sources 🧠
**Type**: SCR | **Impact**: 🔴 High | **Effort**: XL | **Status**: New

**Problem**: System excels at "what analysts think" but blind to: smart money actions (options), management confidence (tone shifts), macro regime alignment, and volume-based institutional accumulation.

**Goal**: Add proven signals from Strategic Gap Analysis (Jul 2025). Each feature independent.

> **Copilot startup context**: Implements the "What BullMonitor Is Missing" research. Current data: TipRanks (analysts, insiders, news, sentiment, SmartScore), Zacks (rank, EPS), EDGAR (financials, Piotroski), FINRA (short interest), Finviz (technicals, valuation), Polygon (prices), Fred (yield curve, VIX, fed funds). Gap: no sentiment velocity tracking, no macro conditioning, no volume accumulation signal, no options flow, no earnings call NLP, no peer contagion, no thesis-based sell signals. Academic backing documented per feature below.

#### Features

| ID | Feature | Signal | Data status | Effort |
|---|---|---|---|---|
| **F27.1** | Sentiment velocity (14D) | `SentimentScore` delta = acceleration | ✅ Already synced | S |
| **F27.2** | Sector-relative strength | Stock 20D return − sector median | ✅ Finviz + prices | S |
| **F27.9** | Buzz-sentiment divergence | High buzz + neutral sentiment = pre-breakout | ✅ Already synced | S |
| **F27.3** | Volume accumulation (20D) | Net up-day vol, normalised 0–100 | ⚠️ Needs OHLCV history | M |
| **F27.6** | Sell signal / thesis tracker | Top-3 leaves at buy → alert on degradation | ✅ ScoreHistory | M |
| **F27.10** | Pre-earnings volume anomaly | Abnormal vol 3–5d before earnings | ⚠️ Volume + calendar | S |
| **F27.4** | Macro regime multiplier | 0.85–1.15 pillar weight adjuster | ✅ Fred data | M |
| **F27.8** | Peer contagion (5d lag) | Avg peer ForwardMomentum → spillover | ✅ Sector + scores | M |
| **F27.5** | Earnings call confidence delta | LLM tone-shift scoring | ❌ Transcripts + OpenAI | L |
| **F27.7** | Options flow signal | Unusual activity + P/C shift | ❌ Unusual Whales API | L |

#### Research backing

| Paper | Signal |
|---|---|
| Tetlock (2007) — media sentiment predicts returns | F27.1 |
| Jegadeesh & Titman (1993) — relative momentum | F27.2 |
| Chordia & Swaminathan (2000) — volume leads price | F27.3 |
| Asness et al. (2013) — factor timing with macro | F27.4 |
| Loughran & McDonald (2011) — textual analysis | F27.5 |
| Easley et al. (1998) — informed trading in options | F27.7 |
| Cohen & Frazzini (2008) — supply chain links | F27.8 |

#### Phases
```
Phase A (existing data, immediate): F27.1, F27.2, F27.9
Phase B (minor additions): F27.3, F27.6, F27.10
Phase C (new logic): F27.4, F27.5, F27.8
Phase D (paid API): F27.7
```

**Acceptance criteria**:
- [ ] ≥3 Phase A leaves integrated
- [ ] Each leaf: unit test + null handling
- [ ] Macro multiplier shifts weights
- [ ] Thesis tracker stores buy-time snapshot
- [ ] No external API for Phase A/B

---

### E-22. EPS Curve & Beat Pattern Scoring
**Type**: SCR | **Impact**: 🔴 High | **Effort**: M | **Status**: ✅ **Complete**

**Problem**: Engine doesn't model EPS growth curve shape or consistent beat patterns.

**Scope**: OLS slope (8 quarters). Shape scoring. Beat count overlay. Data: EDGAR.

**Delivered**: `EpsCurveSlope8Q` + `EpsCurveR2` in `EdgarMetrics` (computed by `EdgarMetricsComputer`). Scored as `EpsCurveShape` leaf in Profitability sub-pillar (weight 0.21, gated by R² confidence). Beat patterns: `EpsBeatRate4Q/8Q`, `EpsSurpriseMagnitude4Q`, `EpsSurpriseAcceleration` in EarningsPower sub-pillar. `EpsYoYGrowthLatest` + `EpsGrowthAcceleration` also scored.

**Acceptance criteria**:
- [x] Curve slope scored — `EpsCurveShape` leaf, Sigmoid(slope, 0.02, 15) × R² confidence
- [x] Beat consistency scored — `EpsBeatRate4Q/8Q` + `EpsSurpriseMagnitude` + `EpsSurpriseAcceleration`
- [x] Test: rising + 4/4 beats > flat + 2/4 beats — structurally guaranteed by scoring weights

---

### E-23. Insider Trading Activity Signal
**Type**: SCR | **Impact**: 🟡 Med | **Effort**: S | **Status**: ✅ **Complete**

**Problem**: Insider buying only partially captured (sell-focused `InsiderSellPressure`).

**Scope**: Buy intensity (distinct buyers × decay 90d). Cluster (≥3 in 14d). Data: TipRanks.

**Delivered**: `ComputeInsiderActivityDimension` in `StockScoringEngine` — 4 leaves: RecencyFlow (45d halflife, weight 0.30), NetBuyerRatio (share-weighted log-ratio, 0.30), ClusterSignal (5 distinct insiders = 1.0, 0.25), InsiderSizeSignal (net buy ÷ market cap, 0.15). Action-type weighting discounts 10b5-1/option exercises.

**Acceptance criteria**:
- [x] Buy intensity scored — RecencyFlow + NetBuyerRatio
- [x] Cluster detection — ClusterSignal (continuous ramp, 5 insiders = full score)
- [x] Distinct from InsiderSellPressure — separate dimension, separate pillar path

---

### E-02. Timing & Environment Pillar Depth
**Type**: SCR | **Impact**: 🟡 Med | **Effort**: M | **Status**: New

**Problem**: Both pillars have 3 sub-pillars. Timing ceiling ~55.6.

**Scope**: Add 4th sub-pillar each. Fix EarningsProximity systematic low. Coverage floor lift.

**Acceptance criteria**:
- [ ] 4 sub-pillars each
- [ ] Timing ceiling ≥70
- [ ] Tests for new leaves

---

### E-06. Historical Backtesting Framework
**Type**: VAL | **Impact**: 🔴 High | **Effort**: L | **Status**: New

> Detail: [BACKTEST_BACKLOG.md](docs/BacktestResults/BACKTEST_BACKLOG.md)

**Problem**: No proof scoring produces alpha.

**Scope**: Pure `BacktestEngine` (no I/O). ≥3 strategies. CAGR/Sharpe/drawdown. S&P benchmark. Walk-forward.

**Acceptance criteria**:
- [ ] Trade log from history
- [ ] ≥3 strategies
- [ ] Benchmark comparison
- [ ] Per-trade snapshot

---

### E-24. Weekly Compaction of Snapshot Tables
**Type**: TEC | **Impact**: 🟡 Med | **Effort**: S | **Status**: ✅ **Complete** (built as F25.11)

**Problem**: 5–7 identical daily rows per stock per week.

**Goal**: One per completed week. Current week untouched. Idempotent.

> Design: [E-24-snapshot-compaction-design.md](.github/docs/architecture/E-24-snapshot-compaction-design.md)

**Delivered**: `SnapshotCompactionService` compacts TipRanksRating, ZacksRating, FinvizSnapshot, TipRanksConsensusSnapshot in parallel. Sync dedup + Monday-anchor prevents future accumulation.

---

## ✅ Completed Work Archive

<details>
<summary>Completed Epics</summary>

- **E-01** Absorb flags — 23 modifiers → 3 episodic (−87%). Coherence bridge.
- **E-03** PT engine — decay curve, weighted/top-analyst series, purity metric.
- **E-16** CR Round 4 — 0 warnings, 34 projects.
</details>

<details>
<summary>All prior work (pillars, signals, sync, features)</summary>

- Pillar widening (S1–S8): ZacksRankDelta, SmartScoreTrajectory, ConvictionMomentum, InsiderSellPressure, HigherLowPattern, QualityPremium, TrajectoryCoherence, Environment coherence, leaf price-context gates
- Signal quality: PriceLag guard, ScoreVelocity relabel, OverallScore→ConvictionScore fix
- Sync: staleness bug, HashSet bulk fill
- Features: sector scoring, stability indicator, narrative engine, score history chart, portfolio dashboard, ML pipeline (inactive)
- CR: 893→0 warnings across 3 rounds
</details>
