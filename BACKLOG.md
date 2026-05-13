# BullMonitor Backlog

> Single source of truth for all future work. See [ROADMAP.md](ROADMAP.md) for methodology, vision, and ground rules.

---

## 📊 Epic Summary

| ID | Title | Type | Impact | Effort | Risk | Status | Dependencies |
|---|---|---|---|---|---|---|---|
| **E-01** | Absorb flags & signals into engine leaves | SCR | 🔴 High | L | Med | ✅ Done | — |
| **E-02** | Timing & Environment pillar depth | SCR | 🔴 High | M | Low | New | E-01 |
| **E-03** | PT development — single source of truth | SCR | 🟡 Med | M | Low | ✅ Done | — |
| **E-04** | Better alternatives — multi-factor comparison | SCR | 🟡 Med | M | Low | New | E-01, E-02 |
| **E-06** | Historical backtesting framework | VAL | 🔴 High | L | Med | New | ≥6mo history | → [BACKTEST_BACKLOG.md](docs/BacktestResults/BACKTEST_BACKLOG.md) |
| **E-07** | ML model training & validation | VAL | 🔴 High | XL | High | Blocked (F1 ≈ 0) | E-06 | → [ML_BACKLOG.md](docs/ML/ML_BACKLOG.md) |
| **E-09** | Watchlist with entry targets | FUN | 🟡 Med | S | Low | New | — |
| **E-10** | Price alert / notification integration | FUN | 🟡 Med | M | Med | New | — |
| **E-11** | Stop-loss / profit protection reminders | FUN | 🟡 Med | S | Low | New | — |
| **E-12** | Peer comparison within sector | FUN | 🟡 Med | M | Low | New | — |
| **E-13** | Entry timing optimiser | FUN | 🟡 Med | M | Med | New | E-02 |
| **E-14** | Portfolio correlation guard | FUN | 🟢 Low | S | Low | New | — |
| **E-15** | Dip investigation engine | FUN | 🟡 Med | L | Med | New | E-02 |
| **E-16** | Codebase cleaning (CR-2 → CR-6) | TEC | 🟡 Med | L | Low | In Progress | — |
| **E-17** | I/O & query pattern audit | ARC | 🟡 Med | M | Low | New | E-16 (CR-3) |
| **E-18** | Service boundary separation — API / Worker split | ARC | 🟡 Med | L | Med | New | — |
| **E-19** | News / text interpretation (NLP) | SCR | 🟡 Med | XL | High | New | E-02 |
| **E-21** | Orleans / actor-based architecture | ARC | 🟢 Low | XL | High | New | E-18 |
| **E-22** | EPS curve & beat pattern scoring | SCR | 🔴 High | M | Low | New | — |
| **E-23** | Insider trading activity signal | SCR | 🟡 Med | S | Low | New | — |
| **E-24** | Weekly compaction of snapshot tables | TEC | 🟡 Med | S | Low | New | — |

### Parked

| ID | Title | Reason | Revisit when |
|---|---|---|---|
| ~~E-05~~ | Foundation score calibration | Absorbed into E-01 | — |
| ~~E-08~~ | Sector preference scoring | Confirmation bias risk. May return as sector comparison (informational, not a score modifier). | After E-12 (peer comparison) |
| **E-20** | Real-time price monitoring | No use case at current EOD decision horizon | Sell-signal automation or intraday stop-loss |

---

## 📋 Recommended Execution Order

| # | Epic | Rationale |
|---|---|---|
| 1 | **E-01** Absorb flags into engine | Simplifies engine, reduces #1 complexity hotspot, prerequisite for E-02/E-04. Includes Foundation calibration (ex E-05). |
| 2 | **E-03** PT false-positive guard | Quick win while in scoring code. Fixes known false signal. |
| 3 | **E-22** EPS curve & beat pattern | High-value signal, data exists, no deps. Do while scoring brain is loaded. |
| 4 | **E-23** Insider buy signal | Small, same scoring area. Completes insider picture. |
| 5 | **E-02** Timing & Environment depth | Biggest remaining ceiling problem. Needs E-01 done. |
| — | **E-16** CR-2–6 | Interleave throughout. Force dedicated pass before backtesting. |
| 6 | **E-06** Backtesting | **Gate**: nothing after here is credible without proof. |
| 7 | **E-04** Better alternatives | Backtest reveals if swap logic works. Fix after you can measure. |
| 8 | **E-07** ML training | Stable scoring + backtest validation required. |
| 9 | **E-09** Watchlist | Small, independent, high daily-use value. |
| 10 | **E-11** Stop-loss reminders | Builds on portfolio layer. Small. |
| 11 | **E-10** Notifications | Higher value once watchlist + stop-loss exist. |
| 12 | **E-14** Portfolio correlation | Small, defensive. |
| 13 | **E-12** Peer comparison | Nice-to-have, data exists. |
| 14 | **E-13** Entry timing | Needs E-02. Medium complexity. |
| 15 | **E-15** Dip investigation | Research-heavy. |
| 16 | **E-17** I/O audit | When scaling matters. |
| 17 | **E-18** Service boundaries | Architectural principle work. |
| 18 | **E-19** NLP/news | Long-term research. |
| 19 | **E-21** Orleans | Exploration / developer satisfaction. |

---

## 📝 Epic Details

### E-01. Absorb Flags & Signals into Engine Leaves ✅
**Type**: SCR | **Impact**: High | **Effort**: L | **Risk**: Med | **Status**: ✅ Done

**Completed**: 23 modifiers → 3 episodic (−87%). Coherence bridge replaces 5 cross-pillar modifiers with continuous ×[0.70, 1.15] multiplier. 7 redundant/duplicate modifiers removed. Foundation calibration: ValuationFloor weight already resolved by architecture (no change needed).

**What changed**:
- **Removed (7)**: TimingEdgeExpired, WeakFoundation, LosingRecognition (formula handles), InsiderCluster, DistributionDays (already leaves), PostEarningsCatalyst (intersection of existing leaves), AnalystCeiling (AnalystUpside leaf handles)
- **Absorbed into CoherenceBridge (5)**: SqueezeSetup, TrendConfirmed, OverextensionRisk, MomentumDivergence, HostileEnvironment — now a single continuous multiplier applied multiplicatively before episodic additive modifiers
- **Kept (3)**: FoundationRising, EarningsDue, FoundationFalling — genuinely episodic, time-bound events
- **Tests**: 6 unit tests covering removal, bridge absorption, and episodic modifier behaviour

---

### E-02. Timing & Environment Pillar Depth
**Type**: SCR | **Impact**: High | **Effort**: M | **Risk**: Low | **Status**: New

**Problem**: Timing and Environment have only 3 sub-pillars each (vs 4 for Foundation/Trajectory). Timing ceiling is ~55.6 in practice. Compresses discriminating power.

**Scope sketch**:
- Audit null-frequency vs curve-cap for each leaf.
- Add 4th sub-pillar candidates: ML timing signal (DrawdownRisk/CatalystProbability) for Timing; macro/sector relative strength for Environment.
- Review EarningsProximity — 90-day estimate may systematically produce low scores when earnings are far away.
- Consider coverage-based floor lift when all sub-pillars agree.

**Acceptance criteria**:
- [ ] Both pillars have 4 sub-pillars
- [ ] Timing ceiling reaches ≥70 for top stocks
- [ ] Tests cover new leaves

---

### E-03. PT Development — Single Source of Truth
**Type**: SCR | **Impact**: Med | **Effort**: M *(upgraded from S — scope widened)* | **Risk**: Low | **Status**: ✅ Done

**Problem**: Price target development percentage is inflated by price drops (denominator effect). Additionally, PT consensus is computed in multiple places with different logic. Neither feeds the scoring engine directly. Same-analyst PT changes are not tracked — an analyst revising $100→$120→$140 shows as three unrelated events.

**Goal**: Build a unified price target computation engine that produces multiple time series:
1. **Raw consensus PT** (current TipRanks aggregate — unchanged)
2. **Weighted PT** (quality × recency weighted using individual analyst ratings)
3. **Top-analyst PT** (best-analyst subset from TipRanks `BestAnalyst*` fields)

All three become the single source of truth for scoring, detail panels, and charts.

**Design decisions** (confirmed):
- **All analysts included** in weighted PT (poor-coverage stocks would have no data otherwise). TopAnalyst is a separate series.
- **Decay curve**: Smooth sigmoid fitted approximately through (30d → −45%, 60d → −75%, 90d → 0%). These are approximate guide points, not fixed constraints. The function should produce a natural-looking decay.
- **Analyst quality weighting**: Existing `ComputeAnalystQualityScore(successRate, avgReturn)` already produces 0–100. Weight = QualityScore × DecayWeight(age).
- **Same-analyst interpolation**: When analyst A changes PT from $120→$110 within 10 days, intermediate days interpolate linearly ($118 at d+2, $113 at d+7). This models gradual market digestion of revised targets. Only the latest PT per analyst contributes to the weighted average on any given day.
- **Data requirement**: For a graph at period X, data from X−90 days is needed (decay lead-in).
- **Metadata**: Raw and TopAnalyst series include analyst count. Weighted series includes a quality/coverage confidence metric — higher when more high-quality analysts cover the stock.
- **PT Revision Purity**: `actualPtChange / totalGapChange` — near 1.0 = genuine revision, near 0.0 = denominator effect. Used to discount PT-based scoring leaves when gap is price-driven.

**Implementation steps**:
1. **`PriceTargetDecay.Weight(int ageDays)`** — smooth decay function (sigmoid/exponential blend). Pure static, unit-testable.
2. **`PriceTargetEngine.ComputeWeightedTarget(IReadOnlyList<TipRanksAnalystRating> ratings, DateOnly referenceDate)`** — groups by analyst, takes latest PT per analyst, applies quality × decay weighting, handles same-analyst interpolation.
3. **`PriceTargetEngine.ComputeTimeSeries(IReadOnlyList<TipRanksAnalystRating> ratings, DateOnly start, DateOnly end)`** — produces daily Raw/Weighted/TopAnalyst time series with metadata.
4. **Wire into scoring**: Replace hardcoded `AnalystPriceTarget` usage in ModifierContext and EstimateRevisions with unified computation.
5. **Wire into frontend**: Detail panel consumes the 3-series response. Show coverage confidence indicator when analyst count is low.

**Acceptance criteria**:
- [x] Single `PriceTargetEngine` used by scoring engine and detail panels
- [x] Decay function with smooth sigmoid, unit-tested against approximate guide points
- [x] Same-analyst PT changes interpolated linearly within 10-day window
- [x] Three time series: Raw, Weighted, TopAnalyst — each with metadata
- [x] Quality/coverage confidence metric on weighted series
- [x] PT-based scoring leaves discounted when purity < 0.5
- [x] At least 3 unit tests: decay curve shape, same-analyst interpolation, weighted vs raw divergence

---

### E-04. Better Alternatives — Multi-Factor Comparison
**Type**: SCR | **Impact**: Med | **Effort**: M | **Risk**: Low | **Status**: New

**Problem**: `ProactiveSwitchOpportunities` leans almost entirely on `velocity28d`. A stock with one good week looks like a great swap.

**Scope sketch**:
- Redesign comparison: score level gap + velocity difference + foundation floor + sector match.
- "Swap confidence" score requiring candidate to be better on ≥2 of 3 axes (level, velocity, stability).
- Trace `netBenefit` / `reason` computation and redesign.

**Acceptance criteria**:
- [ ] Comparison uses ≥3 factors
- [ ] Swap confidence requires multi-axis superiority
- [ ] Tests for edge cases (velocity spike without foundation)

---

### ~~E-05. Foundation Score Calibration~~ → Absorbed into E-01

---

### E-06. Historical Backtesting Framework
**Type**: VAL | **Impact**: High | **Effort**: L | **Risk**: Med | **Status**: New

> **Full detail**: [docs/BacktestResults/BACKTEST_BACKLOG.md](docs/BacktestResults/BACKTEST_BACKLOG.md)

**Problem**: No empirical proof that the scoring engine produces alpha. No systematic way to verify whether following the engine's advice would have been profitable. Also required as validation harness before trusting ML contributions (E-07).

**Goal**: Prove (or disprove) that the scoring system itself generates value. Separately: provide the validation infrastructure ML needs.

**Design decisions** (from interview):
- Entry signal = **ConvictionScore crossing a threshold**, not Diamond/StrongBuy labels (those are syntactic sugar, not decision drivers).
- Multiple strategies tested side-by-side: pure quantitative (score ≥ X), top-N shortlist, pillar-filtered (e.g. Foundation ≥ 60 + Trajectory ≥ 60).
- The "qualification panel" (why a stock qualifies — requirements vs actual scores) is the real decision tool. Consider surfacing per-trade qualification snapshots in backtest results.

**Scope sketch**:
- `BacktestEngine` (pure, no I/O): accepts score history + price history, applies entry/exit rules, produces trade log.
- Entry strategies: score threshold, top-N ranked, pillar-floor combinations.
- Exit rules: thesis-broken, score < floor, stop-loss, time-based.
- Metrics: CAGR, Sharpe ratio, max drawdown, win rate, avg holding period.
- `GET /api/analysis/backtest?strategy=threshold-75&period=12m` endpoint.
- Compare against S&P 500 buy-and-hold.
- Walk-forward validation: train 1–6, test 7–12, slide forward.
- Per-trade snapshots: capture pillar scores at entry + exit for post-analysis.

**Acceptance criteria**:
- [ ] BacktestEngine produces trade log from historical data
- [ ] ≥3 entry strategies testable (threshold, top-N, pillar-floor)
- [ ] Per-trade qualification snapshot captured
- [ ] Metrics endpoint returns CAGR + Sharpe + drawdown
- [ ] Benchmark comparison included
- [ ] Results usable as ML validation harness (E-07 can plug in)

---

### E-07. ML Model Training & Validation
**Type**: VAL | **Impact**: High | **Effort**: XL | **Risk**: High | **Status**: Blocked (F1 ≈ 0 — models unusable)

> **Full detail**: [docs/ML/ML_BACKLOG.md](docs/ML/ML_BACKLOG.md)

**Blocker — May 2026 Retrain Analysis**:
All models were retrained (except explosive gains). The conclusion is that **ML currently provides near-zero practical value**:

1. **F1 scores are catastrophically low** — the best outperformer model (AUC 0.771) has F1 = 0.0025, meaning it predicts "negative" for virtually every stock. The models exploit class imbalance (pos% 0.2–3.8%) rather than learning signal. A model that never predicts a positive outcome is useless for stock picking.
2. **AUC is misleading** — with 96–99% negatives, AUC inflates from the massive true-negative pool. PR-AUC (precision-recall) would be the honest metric and is likely very low.
3. **The few models that fire are marginal** — drawdown_risk (F1 0.099), conviction_decay (F1 0.052), streaks (F1 0.04) at least produce some positives but with likely very low precision.
4. **No live validation loop** exists to prove whether positive predictions translate into actual returns.

**ML was removed from the scoring engine** to stop injecting noise. The infrastructure (pipeline, features, registry, contributors) is preserved for when the blockers are resolved.

**Unblock conditions**:
- [ ] Fix class imbalance (SMOTE, upweighting, lower thresholds to 10–20% pos%, or switch to ranking objective)
- [ ] Add PR-AUC to sidecar metrics as primary quality gate instead of ROC-AUC
- [ ] Add live validation loop: track predictions vs outcomes over rolling 28d windows
- [ ] E-06 backtesting framework in place to validate ML contribution empirically
- [ ] At least one model achieves F1 ≥ 0.10 AND PR-AUC ≥ 0.15 before re-integration

---

### ~~E-08. Sector/Industry Preference Scoring~~ → Parked

Dropped: confirmation bias risk — engine should see what you don't. May return as informational sector comparison (not a score modifier) after E-12.

---

### E-09.
**Type**: FUN | **Impact**: Med | **Effort**: S | **Risk**: Low | **Status**: New

"I want MU but only below $100." Store target price per symbol, alert when price crosses down.

---

### E-10. Price Alert / Notification Integration
**Type**: FUN | **Impact**: Med | **Effort**: M | **Risk**: Med | **Status**: New

When SellAnalysis flips to "Sell" or `SellConviction` hits High, push notification (SignalR or email).

---

### E-11. Stop-Loss / Profit Protection Reminders
**Type**: FUN | **Impact**: Med | **Effort**: S | **Risk**: Low | **Status**: New

Surface reminders when a held position drops below configurable % from peak. Advisory only.

---

### E-12. Peer Comparison Within Sector
**Type**: FUN | **Impact**: Med | **Effort**: M | **Risk**: Low | **Status**: New

Side-by-side comparison of a stock against sector peers on all four pillars. Radar overlay.

---

### E-13. Entry Timing Optimiser
**Type**: FUN | **Impact**: Med | **Effort**: M | **Risk**: Med | **Status**: New

Suggest optimal entry based on technical signals (RSI oversold, higher-low, accumulation phase). Advisory.

---

### E-14. Portfolio Correlation Guard
**Type**: FUN | **Impact**: Low | **Effort**: S | **Risk**: Low | **Status**: New

Warn when adding a stock highly correlated with existing holdings. Concentration risk guard.

---

### E-15. Dip Investigation Engine
**Type**: FUN | **Impact**: Med | **Effort**: L | **Risk**: Med | **Status**: New

Classify dips: sector rotation, earnings miss, macro event, or idiosyncratic. "Buy the dip" vs "avoid the knife."

---

### E-16. Codebase Cleaning (CR-2 → CR-6)
**Type**: TEC | **Impact**: Med | **Effort**: L | **Risk**: Low | **Status**: In Progress

CR-0 and CR-1 complete (893→189 warnings). Remaining:
- **CR-2**: Extract utility duplications (OlsSlope, ParseDate, ConsensusHelper)
- **CR-3**: Decompose god classes (StockAnalysisService → 4 services)
- **CR-4**: Complexity hotspots (top 10, target CC < 25)
- **CR-5**: Remaining warnings (S6580, S3358, S1199, CS8669)
- **CR-6**: Verify & document

Current: 189 warnings. Target: < 100.

---

### E-17. I/O & Query Pattern Audit
**Type**: ARC | **Impact**: Med | **Effort**: M | **Risk**: Low | **Status**: New

Trace recalculation DB patterns, over-fetching, batch write opportunities. Profile EF SQL.

---

### E-18. Service Boundary Separation — API / Worker Split
**Type**: ARC | **Impact**: 🟡 Med | **Effort**: L | **Risk**: Med | **Status**: New

**Problem**: The single `BullMonitor.Api` process runs portal reads, sync orchestration, and ML training on the same thread pool, memory space, and DB connection pool. ML training (159K+ rows, LightGBM tree building) saturates CPU and memory, causing portal HTTP requests to queue and stock detail pages to take 5-10+ seconds. Sync parallelism (6 concurrent Zacks/Finviz requests) further competes for DB connections.

**Goal**: Split into two processes — a read-only **API** for the portal and a **Worker** for sync + ML training — so they don't compete for resources. The current monolith should continue to work as a single process during development; the split is an operational change, not a rewrite.

**Design decisions**:
- **Two processes, not three**: Sync and ML training don't run simultaneously (both manually triggered), so separating them adds complexity without benefit. A third process only makes sense with automated scheduling.
- **No MediatR**: Use the existing `BullMonitor.Application.Mediator` pattern for in-process communication. For cross-process triggers (API telling Worker to sync), use a minimal HTTP trigger endpoint on the Worker or a shared `Channel<T>` / queue.
- **No service bus yet**: Start with HTTP triggers between API and Worker. Upgrade to Azure Service Bus / MassTransit only if physical deployment to separate machines is needed.
- **Aspire orchestration**: Both services registered in `BullMonitor.AppHost` for local dev with shared dashboard, health checks, and tracing.
- **Database**: Shared SQL Server connection string. Worker uses heavier batched writes; API uses read-optimised queries. No separate read replica needed at current scale.

**Current endpoint classification**:

| Boundary | Endpoint Group | Endpoints | Notes |
|---|---|---|---|
| **Portal (API)** | `/api/analysis/*` | 10 GET | Read-only scoring, leaderboard, conviction picks |
| | `/api/stocks/*` | 4 GET | Stock lookup |
| | `/api/portfolio/*` | 9 GET/POST/DELETE | Portfolio management (read + write, but lightweight) |
| | `/api/refs/*` | 2 GET | Reference data |
| | `/api/rates/*` | 2 GET | Exchange rates |
| | `/api/macro/*` | 1 GET | Macro regime |
| | `/api/ml/models` | 1 GET | Model listing (read-only) |
| | `/api/ml/predict/{ticker}` | 1 GET | Inference (uses loaded model.zip, fast) |
| | `/api/ml/status` | 1 GET | Model status |
| **Worker** | `/api/sync/*` | 16 POST + 1 GET | All sync triggers + progress |
| | `/api/ml/train*` | 3 POST | ML training triggers + status |
| | `/api/seed/*` | 1 POST | Database seeding |

**Sub-stories**:

| ID | Title | Effort | Description |
|---|---|---|---|
| **E-18.1** | Create `BullMonitor.Worker` project | S | New `WebApplication` project with minimal API. References: `Services.Stock`, `ML`, `Data.EF`. Runs on separate port (e.g. 5002). Registers `SyncEndpoints`, `MlEndpoints` (train), `SeedEndpoints`. |
| **E-18.2** | Trim `BullMonitor.Api` | S | Remove sync/ML-training service registrations and endpoints from Api. Keep ML model loading for inference (`MlForwardMomentumContributor` etc). Remove `StartupSyncService`. |
| **E-18.3** | Aspire AppHost orchestration | S | Register both Api and Worker in `BullMonitor.AppHost`. Shared SQL Server connection. Health checks on both. Aspire dashboard shows both services. |
| **E-18.4** | Frontend proxy routing | S | Angular `proxy.conf.json` routes `/api/sync/*` and `/api/ml/train*` to Worker port. Or: Worker exposes its own CORS origin. |
| **E-18.5** | Sync progress from Worker | XS | Frontend sync progress panel calls Worker's `/api/sync/progress` instead of Api. Or: Api proxies to Worker. |
| **E-18.6** | ML training session from Worker | XS | `MlTrainingSession` singleton moves to Worker. Frontend ML admin page calls Worker for train-all/train-status. |

**Prerequisites**:
- None blocking. Current architecture is already clean: stateless singletons, `IFactory<DbContext>`, no scoped dependencies. The split is a DI registration + hosting change, not a refactor.

**What this does NOT include** (deferred):
- Automated sync scheduling (background `PeriodicTimer`) — separate story
- Service bus / message queue between Api and Worker — only if needed for deployment topology
- Redis cache invalidation across processes — separate story (currently in-memory `IDistributedCache`)
- Read replica / separate DB — not needed at current scale

**Acceptance criteria**:
- [ ] Worker process runs sync and ML training independently
- [ ] Api process serves portal reads without CPU/memory competition from sync/ML
- [ ] Stock detail page response time < 1s during ML training on Worker
- [ ] Both services visible in Aspire dashboard with health checks
- [ ] Frontend continues to work with both services running
- [ ] Single-process fallback: Api can still run everything (for simple dev setups)

---

### E-19. News / Text Interpretation (NLP)
**Type**: SCR | **Impact**: Med | **Effort**: XL | **Risk**: High | **Status**: New

Parse earnings calls, news, SEC filings for sentiment. Significant research effort.

---

### E-20. Real-Time Price Monitoring → Parked

On hold. EOD is the current decision horizon. Revisit if sell-signal automation or intraday stop-loss becomes a use case. Could help protect held positions with timely sell alerts.

---

### E-21. Orleans / Actor-Based Architecture
**Type**: ARC | **Impact**: Low | **Effort**: XL | **Risk**: High | **Status**: New

**Problem**: Batch recompute works today but is architecturally rigid. An actor model (each stock as a grain) enables reactive recalculation when new data arrives, natural state encapsulation, and distributed processing.

**Honest motivation**: Also about developer satisfaction and exploring modern distributed patterns. That's a valid reason for a personal project.

**Scope sketch**:
- Model each stock as an Orleans grain with its own scoring lifecycle.
- Event-driven: new TipRanks data → grain wakes up → recalculates → persists.
- Supervisor grain for portfolio-wide operations (correlation, ranking).
- Requires E-18 service boundaries first.

---

### E-22. Generic Rising EPS Curve & Beat Pattern
**Type**: SCR | **Impact**: High | **Effort**: M | **Risk**: Low | **Status**: New

**Problem**: The engine doesn't explicitly model the shape of the EPS growth curve or reward consistent beat patterns. A stock with a smooth upward EPS curve + repeated beats is fundamentally different from one with volatile/flat earnings.

**Scope sketch**:
- Compute EPS trajectory slope over last 8 quarters (OLS or exponential fit).
- Score the curve shape: smooth upward = high, volatile = medium, flat/declining = low.
- Overlay beat pattern: count of beats in last 4–8 quarters. Consistent beats on a rising curve = strong signal.
- Feed into Foundation or Trajectory pillar (or bridge between them).
- Data source: EDGAR quarterly EPS already synced.

**Acceptance criteria**:
- [ ] EPS curve slope computed and scored
- [ ] Beat consistency scored
- [ ] Combined signal feeds into scoring engine
- [ ] Test: rising EPS + 4/4 beats scores > flat EPS + 2/4 beats

---

### E-23. Insider Trading Activity Signal
**Type**: SCR | **Impact**: Med | **Effort**: S | **Risk**: Low | **Status**: New

**Problem**: Insider buying (especially cluster buys from multiple executives) is a strong bullish signal that the engine currently only partially captures via `InsiderSellPressure` (which is sell-focused). Buying activity deserves its own positive signal.

**Scope sketch**:
- Compute insider buy intensity: count of distinct buyers × recency decay over 90d.
- Cluster detection: ≥3 insiders buying within 14 days = "cluster buy" bonus.
- Feed as positive signal (separate from the existing sell-pressure leaf which is negative).
- Data source: TipRanks insider data already synced.

**Acceptance criteria**:
- [ ] Insider buy intensity scored
- [ ] Cluster buy detection implemented
- [ ] Distinct from existing InsiderSellPressure (not double-counted)

---

### E-24. Weekly Compaction of Snapshot Tables
**Type**: TEC | **Impact**: Med | **Effort**: S | **Risk**: Low | **Status**: New

**Problem**: `TipRanksRating` and `ZacksRating` snapshots are stored daily (when synced), but within a single week the values barely change. For historical weeks this creates 5–7 near-identical rows per stock per week with no analytical value. It clutters the database and makes weekly-granularity queries more complex than necessary.

**Proposal**: For each completed week (Monday–Sunday), keep only the first record of that week and set its date to the Monday. Drop the rest. The current (running) week is never compacted — all daily records are preserved until the week completes.

**Tradeoff acknowledged**: Setting the date to Monday when the actual first record was e.g. Wednesday is a small temporal lie (max 4 days). This is negligible for weekly analysis and the query cleanliness benefit outweighs it.

**Scope sketch**:
- Compaction job: runs once per week (e.g. Monday morning) for the *previous* week only.
- For each stock in the previous week: find the earliest snapshot, update its date to Monday, delete the rest.
- Never touches the current week.
- Run as a one-time migration for all historical weeks, then scheduled weekly going forward.
- Consider adding a `IsCompacted` flag or audit log so the operation is idempotent.

**Tables affected**:
- `TipRanksRating` (daily snapshots)
- `ZacksRating` (daily snapshots, when synced)

**Implementation approach**:

The approach follows the existing QueryService pattern — no raw SQL, no EF bulk hacks. Both `TipRanksRating` and `ZacksRating` get the same treatment.

**Step 1 — QueryService: discover weeks with work**

Add to `TipRanksQueryService` and `ZacksQueryService`:

```csharp
Task<List<DateOnly>> GetNonMondayDatesExcludingCurrentWeek(CancellationToken cancellationToken);
```

Returns `SELECT DISTINCT Date FROM [Table] WHERE DATEPART(dw, Date) != 2 AND Date < @thisMonday`.
Lightweight call — just dates, no joins. The result tells us which weeks have rows to compact.
Group the dates by ISO week to get the set of mondays that need processing.

**Step 2 — QueryService: get compactable records for a week**

```csharp
Task<List<CompactionCandidate>> GetCompactionCandidates(
    DateOnly weekMonday, CancellationToken cancellationToken);
```

Where `CompactionCandidate` is:
```csharp
record CompactionCandidate(int StockId, List<(Guid Id, DateOnly Date)> Records);
```

Query: all records in `[monday, monday+7)`, grouped by StockId, **but only groups that have at least one non-Monday date**. Return the Id + Date pairs per stock.

**Step 3 — CompactionService: simple decision tree**

For each `CompactionCandidate` (per stock per week):
1. If any record is already on Monday → **keep that one**, delete all others.
2. If none is on Monday → **update the earliest record's Date to Monday**, delete all others.

This is a straightforward EF operation per week: load the Ids, call `Remove` on the extras, `Update` the keeper if needed, `SaveChanges` once per week batch.

**Step 4 — Orchestration**

`SnapshotCompactionService` in `BullMonitor.Services.Stock`:
- `CompactAll(CancellationToken)` — calls Step 1 to discover weeks, then loops Step 2 + Step 3 per week.
- `CompactPreviousWeek(CancellationToken)` — shortcut: only processes last week's Monday.

Endpoints in SyncWorker:
- `POST /sync/compact-snapshots` — fires `CompactPreviousWeek`.
- `POST /sync/compact-snapshots/all` — fires `CompactAll` (one-time historical cleanup).

**Design notes**:
- No auto-schedule initially. Trigger manually or via GitHub Actions cron.
- Idempotent: Step 1 returns nothing when all dates are already Monday → no-op.
- Logs rows deleted/updated per table per week for audit.
- Current week is excluded at the query level (Step 1 filter: `Date < @thisMonday`).
- We continue syncing daily — compaction is a retroactive storage optimization only.

**Why this approach over raw SQL**:
- Stays within QueryService conventions (testable, consistent with codebase).
- Step 1 is cheap (distinct dates only), Step 2 loads only the compactable subset.
- EF delete/update for a single week is a small batch (~stocks × ~5 rows = manageable).
- No raw SQL maintenance burden, no bypassing change tracking for a non-performance-critical job.

**Acceptance criteria**:
- [ ] Compaction job implemented for completed weeks only
- [ ] Historical one-time compaction runs successfully
- [ ] Current week is never touched
- [ ] Weekly granularity queries become simpler (GROUP BY week → direct Monday lookup)
- [ ] No data loss for the running week
- [ ] Dry-run mode available for initial validation
- [ ] Rows-deleted logged per table per week

---

## ✅ Completed Work Archive

<details>
<summary>Cleaning Routine — CR-0 & CR-1 (893→189 warnings)</summary>

- CR-0: Baseline analysis — 893 warnings, 134 structural, 15+ duplicated methods, 14 UseRingEngine refs
- CR-1: Dead code removal across 3 rounds:
  - Round 1 (893→777): FMP entity/service/DI removal, UseRingEngine cleanup, complexity decomposition
  - Round 2 (777→235): Wrapper inlining, unused locals, noise suppressions, DropFmpAndYahooRatings migration
  - Round 3 (235→189): Intentional pattern suppressions, .editorconfig tuning
- Legacy StockScoreHistory fields dropped (OverallScore, MomentumScore, FundamentalScore, GrowthScore, FoundationScore, OpportunityScore)
- DropLegacyScoreHistoryColumns migration generated
- Frontend aligned: ScoreHistoryPoint, sparkline, history chart all use convictionScore
</details>

<details>
<summary>Pillar Band Widening Sprint (S1–S8) ✅</summary>

- S1: ZacksRankDelta + SmartScoreTrajectory leaves
- S2: ConvictionMomentum leaf (best-analyst Buy% delta)
- S3: InsiderSellPressure leaf
- S4: HigherLowPattern leaf
- S5: ApplyQualityPremium (Foundation ceiling lift)
- S6: ApplyTrajectoryCoherence (Trajectory floor drop)
- S7: Environment cross-signal coherence modifier
- S8: Leaf-level price context gates (FreshCatalysts, SentimentShift, InstitutionalRecognition, EstimateRevisions)
</details>

<details>
<summary>Signal Quality & Trustworthiness (Q0a–Q0c) ✅</summary>

- Q0a: PriceLag context guard (IsActivelyDeclining gate)
- Q0b: ScoreVelocity28d relabelling + minimum-age gate
- Q0c: Fixed OverallScore vs ConvictionScore field mismatch (EffectiveScore helper, all callers migrated)
</details>

<details>
<summary>Sync Performance (Q1–Q3) ✅</summary>

- Q1: Future-date staleness bug fixed (AddDays +1 → 0)
- Q2: Sync worker split — dropped (Q1 was the real fix)
- Q3: O(N×M) LINQ → HashSet in BulkFillFromPolygon
</details>

<details>
<summary>Features Delivered ✅</summary>

- Sector-relative scoring (SectorPercentile)
- Score stability indicator (ScoreStability 0–100)
- Earnings watch panel (DaysUntilEarnings + EpsBeatStreak endpoint)
- Multi-currency P&L (USD/EUR with FX effect)
- StockNarrativeEngine (replaced empty Strengths/Warnings panel)
- Score history chart (6 toggleable series, ConvictionScore primary)
- Portfolio dashboard (sell alerts, replacement counts, P&L)
- ML pipeline scaffolding (9 contributors, 20+ strategies, walk-forward trainers)
</details>

<details>
<summary>Architecture Analysis (#16) — Partially Complete</summary>

- Phase 0 (tooling): ✅ Complete
- Phase A (static analysis): ✅ Mostly complete (dependency graph still open)
- Phase B (I/O audit): Open → tracked as E-17
- Phase C (recommendations): Open → tracked as E-17
</details>
