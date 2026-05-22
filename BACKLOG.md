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
| 1 | **E-25** Performance overhaul | System is unusably slow. Nothing else matters. |
| 2 | **E-26** Dashboard redesign | Once fast, fix what's shown. |
| 3 | **E-22** EPS curve & beat pattern | Quick scoring win. Data exists. |
| 4 | **E-23** Insider buy signal | Small, same scoring area. |
| 5 | **E-27** Strategic gap signals | New alpha after foundation is solid. |
| 6 | **E-02** Timing & Environment depth | Pillar ceiling problem. |
| 7 | **E-06** Backtesting | Gate: proves everything works. |
| 8 | **E-24** Compaction | Housekeeping. |

---

## 📝 Epic Details

---

### E-25. Performance & Scalability Overhaul 🔥
**Type**: TEC | **Impact**: 🔴 High | **Effort**: L | **Status**: **Next**

**Problem**: Everything is slow — page loads (5–15s during sync), sync itself (~45min sequential), scoring/recalculation (blocks API), snapshot compaction (not yet parallel). The entire pipeline from data ingestion to user-facing response needs optimization.

**Goal**: Sub-2s page loads. Sync under 10min. Recalculation doesn't block reads. Compaction runs in seconds not minutes. Every stage of the pipeline measured and improved.

**Approach**: Profile first, then fix. Measure after each change. Rewrite entire services/queries if the bottleneck demands it.

#### Features

| ID | Feature | Description | Effort |
|---|---|---|---|
| **F25.1** | Profile & baseline | OpenTelemetry on API + sync + scoring + compaction. p50/p95. Top-5 slow queries. Top-5 slow sync steps. | S |
| **F25.2** | Query projections | `.Include()` → `.Select()`. Priority: `StockAnalysisQuery`, `GetRankedStocks`. | M |
| **F25.3** | Caching layer | `IMemoryCache` for scored results. Invalidate on sync/recalc completion. | S |
| **F25.4** | API/Worker split | Read-only API + SyncWorker process. Aspire orchestration. Recalc runs in worker, never blocks API. | L |
| **F25.5** | Index audit | Covering indexes for hot queries. Measure before/after. | S |
| **F25.6** | Parallel sync | SemaphoreSlim degree=4–8. Batch provider calls. Target: 45min → 10min. | M |
| **F25.7** | Frontend parallel + skeleton | `forkJoin` all calls. Shimmer loading. | S |
| **F25.8** | EF pooling | `AddDbContextPool`. Command timeout audit. | S |
| **F25.9** | Pagination | Server page size 25. Virtual scroll. | S |
| **F25.10** | Scoring hot-path | Pre-materialise EDGAR. Eliminate per-stock scans. Batch recalculation. | M |
| **F25.11** | Compact optimisation | Parallel compaction per table. Bulk DELETE instead of row-by-row. Target: minutes → seconds. | S |
| **F25.12** | Sync deduplication | Skip writes when snapshot is identical to previous day. Reduces DB I/O by ~70%. | S |

#### Execution flow
```
F25.1 (profile everything) → F25.5 (indexes) → F25.2 (projections) → F25.3 (caching)
    → F25.4 (API/Worker split) → F25.6 (parallel sync) → F25.12 (dedup)
F25.7 (frontend) — start in parallel with backend
F25.10 (scoring) + F25.11 (compact) — after split is done
F25.8, F25.9 — as profiling dictates
```

**Acceptance criteria**:
- [ ] Dashboard p95 < 2s
- [ ] API unaffected during sync/recalc
- [ ] Sync < 10min (from ~45min)
- [ ] Recalculation doesn't block reads
- [ ] Compaction runs in < 30s
- [ ] No N+1 in top-10 endpoints
- [ ] Cache with invalidation
- [ ] Progressive frontend loading

---

### E-26. Dashboard Redesign — Clarity & Correctness
**Type**: UX | **Impact**: 🔴 High | **Effort**: M | **Status**: New

**Problem**: Incorrect/stale info, dead elements, overlapping views. Doesn't answer Q1/Q2/Q3 clearly.

**Goal**: Each tab = ONE question. 5-second time-to-insight.

#### Features

| ID | Feature | Effort |
|---|---|---|
| **F26.1** | Dead code cleanup (component.ts) | S |
| **F26.2** | Tab consolidation (max 4) | S |
| **F26.3** | Data correctness audit | M |
| **F26.4** | Q1 — "What to Buy" (top-15 + leaves + sparkline) | M |
| **F26.5** | Q2 — "Deteriorating" (score drops + leaf decay) | M |
| **F26.6** | Q3 — "Track Record" (4-week outcome + hit-rate) | M |
| **F26.7** | Command cards (3 max: Pick, Mover, Alert) | S |
| **F26.8** | Score breakdown drawer | M |
| **F26.9** | Mobile responsive (375px) | S |
| **F26.10** | Freshness indicator | S |

**Principles**: One tab = one question. Top 15 not 500. Show the WHY. Freshness visible.

**Acceptance criteria**:
- [ ] Zero dead code
- [ ] Max 4 tabs, each distinct
- [ ] All values correct
- [ ] Freshness always visible
- [ ] Mobile-usable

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
**Type**: SCR | **Impact**: 🔴 High | **Effort**: M | **Status**: New

**Problem**: Engine doesn't model EPS growth curve shape or consistent beat patterns.

**Scope**: OLS slope (8 quarters). Shape scoring. Beat count overlay. Data: EDGAR.

**Acceptance criteria**:
- [ ] Curve slope scored
- [ ] Beat consistency scored
- [ ] Test: rising + 4/4 beats > flat + 2/4 beats

---

### E-23. Insider Trading Activity Signal
**Type**: SCR | **Impact**: 🟡 Med | **Effort**: S | **Status**: New

**Problem**: Insider buying only partially captured (sell-focused `InsiderSellPressure`).

**Scope**: Buy intensity (distinct buyers × decay 90d). Cluster (≥3 in 14d). Data: TipRanks.

**Acceptance criteria**:
- [ ] Buy intensity scored
- [ ] Cluster detection
- [ ] Distinct from InsiderSellPressure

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
**Type**: TEC | **Impact**: 🟡 Med | **Effort**: S | **Status**: New

**Problem**: 5–7 identical daily rows per stock per week.

**Goal**: One per completed week. Current week untouched. Idempotent.

> Design: [E-24-snapshot-compaction-design.md](.github/docs/architecture/E-24-snapshot-compaction-design.md)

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
