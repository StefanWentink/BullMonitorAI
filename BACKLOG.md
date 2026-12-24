# BullMonitor Backlog

> Single source of truth for all future work. See [ROADMAP.md](ROADMAP.md) for methodology, vision, and ground rules.

## SignalForge rebuild

Signal Forge is a parallel rebuild; see the [plan and architectural boundaries](docs/architecture/SIGNALFORGE-PLAN.md). The epics below track new work. Existing BullMonitor epics and statuses remain below as historical and operational context; they are not automatically SignalForge commitments, and their priority has not been changed without a decision.

**Gathering restart:** the [detailed M0-M8 execution plan](docs/architecture/SIGNALFORGE-PLAN.md#gathering-execution-contract-and-milestones) defines source, identity, sync, evidence and user-confirmation gates. This is a fresh start informed by BullMonitor, not a commitment to reproduce its scoring. A normal sync plans against validated local coverage and skips completed partitions before requesting content; correction checks or unavoidable bulk overlap require the explicit policies in that plan. No scoring is included in M0-M8.

| ID | Epic | Type | Status | Dependencies |
|---|---|---|---|---|
| **SF-00** | Data safety, inventory and product decisions | ARC | In Progress | — |
| **SF-01** | Dataset discovery and authorized probes | VAL | In Progress | SF-00 inventory |
| **SF-02** | Isolated Aspire data-laboratory slice | ARC | In Progress | SF-00 safety; SF-01 source selection |
| **SF-03** | Point-in-time research foundation | VAL | New | SF-02 |
| **SF-04** | Baselines and scoring experiments | SCR/VAL | New | SF-03; investment objective |
| **SF-05** | Portal, portfolio and responsible AI | FUN/UX | New | SF-02; scoring-dependent features require SF-04 |
| **SF-06** | Parallel operation and migration | ARC | New | SF-00 through SF-05 as applicable |

### SF-00 — Data safety, inventory and product decisions

**Goal:** Protect accumulated data and make ownership explicit before new writers exist.

- [~] Inventory databases, important tables, identities, portfolios, source provenance, current writers and historical availability limitations. The [legacy inventory](docs/architecture/SIGNALFORGE-LEGACY-INVENTORY.md) now includes approved aggregate-only counts and date ranges from the local database; gaps, provenance, restored-copy inspection and full writer inventory remain open.
- [~] Establish M0 baseline: Release solution build passed with existing ASPIRE010 warning and all 29 infrastructure tests passed on 23 December 2026. Debug outputs were locked by the already-running SignalForge hosts, which were left untouched. A subsequent read-only check of the configured local SignalForge target found the current Windows login is db_owner and sysadmin, and no SignalForge full backup in SQL Server backup history; external backups and isolated restore are unverified. Live verification of revised FINRA worker behavior and least-privilege access remain open.
- [ ] Demonstrate backup and restore on an isolated copy; define least-privilege legacy reads and independent SignalForge write/migration ownership. AppHost automatic migrations are disabled and runtime registration rejects a catalog other than `SignalForge`; neither establishes physical isolation or recovery.
- [ ] Record decisions on investment objective and horizon, audience, universe, data budget and deployment. The user selected the existing SQL Server instance with a separate SignalForge database; credentials, an isolated-test target policy and recovery policy remain open.
- [x] Document known stale-data and potential historical look-ahead risks without treating their unmeasured impact as established.

### SF-01 — Dataset discovery and authorized probes

**Goal:** Select useful, diverse data based on evidence, not assumed free access.

- [ ] Compare candidate prices, fundamentals, insider, institutional, short, macro, analyst and event datasets against history, point-in-time availability, coverage, cost, terms, storage and AI rights. The [source catalogue](docs/architecture/SIGNALFORGE-DATA-SOURCE-CATALOG.md) and [price/fundamentals findings](docs/architecture/SIGNALFORGE-PRICE-FUNDAMENTAL-PROBES.md) include limited account samples; broader entitlement, coverage and terms remain open.
- [ ] Run authorized SignalForge price probes against a selected account, including historical depth, adjustments, gaps and date mapping; verify account entitlement and terms. Prioritize currently listed stocks; label survivor-only historical studies as biased.
- [ ] Run authorized SignalForge fundamentals probes, retaining filing identity and demonstrable availability; SEC access from the investigation web environment returned 403.
- [ ] Probe issuer/security identifiers and corporate actions on current, renamed and multiple-share-class examples; determine date-valid mapping and total-return limitations.
- [ ] Broaden FRED/ALFRED vintage and FINRA daily short-sale samples, and probe SEC insider samples; separately establish historical listed short-interest and 13F coverage and publication lags. One GDP vintage was compared and SignalForge has performed a FINRA test import; broader historical completeness and corrections remain unverified.
- [ ] Complete provider selection and terms review, including retention, redistribution and AI rights; the Alpha Vantage account and public demo responses are samples, not proof of broad entitlement or historical coverage.
- [ ] Identify which historical legacy data can be used, with known limitations and retention rights. A user-approved live aggregate inspection measured selected tables and dates; coverage gaps, provenance, quality and rights remain unverified.
- [~] Correct SignalForge FINRA handling of ambiguous 403/404 responses: the first ambiguous date now fails the job with date and status instead of being called a holiday. Client tests pass. Still open: trusted market calendar, explicit per-date coverage, access diagnostics, corrections, and end-to-end worker verification. Old completed jobs remain provisional.
- [ ] Complete the authorized account probes and coverage comparison in the [catalogue](docs/architecture/SIGNALFORGE-DATA-SOURCE-CATALOG.md). TipRanks is excluded from new source selection by user decision; do not probe it.
- [ ] Follow up [candidate usability checks](docs/architecture/SIGNALFORGE-DATA-SOURCE-CATALOG.md#follow-up-usability-checks-23-december-2026): reconcile successful Massive grouped-day samples with the target universe; validate Alpha Vantage bulk earnings calendar and quotas; clarify Trading Tools automated collection rights and sample discrepancies; obtain a user-owned SimFin account to test advertised delayed bulk; verify SEC access with an honest identifying contact. FMP requests encountered 402 on some endpoints. No provider is selected solely on initial discovery.
- [ ] Explore [alternative data candidates](docs/architecture/SIGNALFORGE-DATA-SOURCE-CATALOG.md#alternative-data-news-activity-and-real-world-signals-23-december-2026): evaluate Wikipedia attention, clinical-trial changes, product recalls, federal awards and news metadata on small, unambiguously mapped samples, measuring actual release dates, terms, coverage and incremental predictive value before scoring. GDELT and USAspending sample requests were unavailable in the research environment.

### SF-02 — Isolated Aspire data-laboratory slice

**Goal:** Prove the architecture end to end without changing legacy data.

A separate solution contains the application, infrastructure, portal API/static research prototype, Aspire AppHost and infrastructure tests. The user confirmed the portal starts in Visual Studio. SQL Server EF models and generated migrations exist for jobs, a shared source registry (`DataSources`), shared retrieval provenance (`Retrievals`: origin, retrieved/published time, content hash, length, record count, job), FINRA files and snapshot coverage; offline SQL generation and infrastructure tests cover these models. A prior local SQL Server `SignalForge` run (separate from BullMonitor) verified a 59-day FINRA import, cancellation, duplicate rejection, an all-403 failure guard and restart recovery; this is historical evidence, not current stored data. After the user's clean-slate decision, `SignalForge` was initialized with the existing schema. On 24 December a user-run FINRA job imported five files; read-only counts before and after the additive reference migration both showed five files, 61,716 volume rows and one job. Four migrations are applied. The new issuer, security, listing and classification tables are present but empty; no real reference import has run. No BullMonitor database was touched. The worker and portal sync page (`/sync.html`) support durable FINRA jobs and progress. No calculation host exists, FINRA is the only source, and corrections/versioning and authorization are not done. The installed Aspire CLI is 17.0.2 while the AppHost SDK remains 13.6.5; ASPIRE010 is non-blocking for observed startup but CLI-bundle-dependent features remain unavailable. The SQL provider dependency audit reports no vulnerable SignalForge packages after pinning a patched transitive dependency.

- [ ] Multi-source scope: collect broadly with long history first and let analysis decide value. Each source is an independent adapter (own parser, tables, tests) on the shared job/retrieval layer; store raw content so parsers can be re-run; keep corrections as new rows; read the legacy BullMonitor data read-only as a labelled, unreliable-date source. Candidate areas include legacy import, prices, SEC fundamentals, FRED, identity/corporate actions, insiders, 13F and true short interest; implementation order and providers remain subject to coverage and rights evidence.
- [ ] Decide raw-content storage (database vs file/blob store), size and retention. The existing FINRA downloader does not retain raw files.
- [ ] Execute gathering milestones M0-M8 in the [plan](docs/architecture/SIGNALFORGE-PLAN.md#gathering-execution-contract-and-milestones), recording evidence, measured runtime, coverage and user checkpoints rather than treating a source probe as a production integration.
- [~] Model time-valid issuer/security identifiers and sector/industry classification with source, confidence and ambiguity review; select the taxonomy and eligible universe at user checkpoint U1. The additive reference migration is applied: issuers, securities, source-attributed issuer/security links, listings and identifiers, versioned classification schemes and nodes, and issuer-classification evidence have independent identities and nullable unknown effective dates. A SQL integration test round-trips synthetic share classes and a classification hierarchy inside a rolled-back transaction. The read-only stock reference page shows up to 50 securities, their sourced listing, issuer and classification evidence, unknown dates and review status; it explicitly warns when results are truncated. SQL tests read synthetic evidence in a rolled-back transaction, and a live API smoke test confirmed the empty state. All reference tables remain empty: source selection, rights, real import, confidence representation, historical coverage, pagination, conflict handling and linkage to FINRA remain open. The offline ticker resolver is not yet connected to persistence. [Reference-source probes](docs/architecture/SIGNALFORGE-DATA-SOURCE-CATALOG.md#m1-reference-universe-and-classification-probes-23-december-2026) include a complete typed listing response and multi-class examples; full coverage and operational integration remain open.
- [~] Build and test a freshness- and coverage-aware sync planner with partition claims. A FINRA-specific read-only API and portal preview show locally stored versus missing weekdays. A pre-reset SignalForge SQL-backed request returned 58 stored and one missing weekday for 1 October-22 December 2026; those rows are no longer in the clean-slate database. Browser interaction remains unverified. Offline tests cover preview and actual worker no-refetch, gap, cancellation and failure behavior. The snapshot planner has a SQL-backed read path and application plan service; a read-only `POST /api/sync/snapshot-plan` portal endpoint accepts up to 128 exact scopes, reports malformed/duplicate scopes as validation errors before reading coverage, and performs no writes, claims or provider calls. The sync page provides a diagnostic for one manually entered exact scope, displays the action, reason and next eligible time, and warns that unknown scopes may appear never checked. Node tests cover the form behavior, and a local HTTP smoke check served the page/script and received the expected `NeverChecked` response from the SQL-backed API for a unique fictitious scope. The user confirmed the diagnostic works in the browser. This is not a source catalogue or execution control; authorization remains unimplemented, so keep it within a trusted local environment. A serializable SQL Server claim operation locks and rereads the exact scope before recording a unique expiring claim. Hash matches are verified against stored scope components and read failures propagate. The lease migration is applied locally, and the coverage table remains empty. A token-owned outcome writer now persists validated/failure statuses and clears an unexpired claim only after exact-scope and ownership checks; failures preserve prior success timing. No worker/provider integration, lease renewal, or cadence selection exists. The opt-in SQL Server integration test passed against the local SignalForge database: two racing claims yielded one owner and one waiter, validated outcome persisted, stale owner write was rejected, and a repeat fresh check skipped. It removed its exact generated scope; the coverage table was confirmed empty afterward. Expired claims are reclaimed only on later access, so this still does not authorize provider fetching. Next connect the claim/outcome lifecycle to a controlled sync execution path, then demonstrate two source shapes, budgets and remaining acceptance cases. FINRA preview is not a quarterly-data freshness scheduler; pre-reset files were provisional and holidays remain unknown.
- [ ] Create only the necessary new `SignalForge.*` projects and Aspire hosts for sync, calculation and portal, with inward dependency boundaries and architecture tests; investigate the remaining Aspire configuration warning.
- [ ] Review the local `SignalForge` database credentials, least-privilege permissions, backup/restore, job recovery and source retention before operational use. The database now contains imported FINRA data; recovery is not verified. Never point SignalForge writers at BullMonitor.
- [ ] Align the EF command-line tools with the 10.0.14 runtime and retain the verified migration history; apply future migrations only after checking the explicit target and passing the database safety gates.
- [~] Implement FINRA acquisition, correction/version handling and isolated durable import with provenance, idempotency, cancellation and explicit failure/recovery. Done: download, import, idempotent skip, cancellation, failure guard; zero-row responses, invalid UTF-8 and volumes not exactly representable in the storage columns are rejected rather than committed. Preview and worker share the same eligibility rule, and offline tests confirm the worker rechecks storage and time after preview. They defer missing dates until the 6 p.m. Eastern scheduled check; the current job terminates with an explicit reason and needs manual resubmission, not automatic rescheduling. The user observed five successful imports followed by a `Failed`/`BeforePublicationCheck` result for the not-yet-due sixth date: the status is misleading and needs a distinct waiting state and durable resumption. This recheck is not an atomic claim. A pre-reset read-only count reconciliation found 58 files, none declared empty and no stored row-count mismatches; this did not verify their contents, and those files are not present in the current clean-slate database. Open: durable waiting, calendar, corrections/revisions (a changed file for an already imported date is currently skipped), raw content retention and end-to-end verification.
- [~] Design and implement durable provider-neutral job status and progress through the portal API and separate worker. Done: submit/list/get/cancel API, separate application query and command contracts, restart recovery, basic polling sync page. Open: authorization, push updates (SSE/SignalR), multiple worker instances (single worker assumed), more sources.
- [ ] Deepen the legacy audit using least-privilege read-only credentials, preferably against an isolated restore. Initial user-approved SELECT-only aggregates used the administrator login; no portfolio details were queried. Write new data only to an independently owned isolated development store.
- [ ] Display source health, coverage and gaps in a minimal portal and execute a reproducible initial baseline where data permits.
- [ ] Copy any reused implementation into SignalForge, documenting origin, dependency and licensing review; test the copied behavior independently.

### SF-03 — Point-in-time research foundation

**Goal:** Make historical datasets and experiments reproducible and honest about uncertainty.

- [ ] Model identity, publication/availability dates, revisions, corporate actions, calendar and missingness; exclude or separately report records with unknown availability.
- [ ] Version datasets, feature definitions and configurations; test that future data cannot enter a past decision and repeated runs reproduce results.
- [ ] Record universe and delisting limitations, and validate data quality against source samples.

### SF-04 — Baselines and scoring experiments

**Goal:** Design a new model from verified data rather than copying old weights.

- [ ] Agree the decision question, horizon and universe; establish market/universe and simple strategy baselines.
- [ ] Add independent data categories incrementally; compare chronological out-of-sample results with transaction costs, downside, uncertainty and coverage.
- [ ] Document negative results and protect a held-out evaluation from repeated tuning; make scores explainable and versioned.

### SF-05 — Portal, portfolio and responsible AI

**Goal:** Deliver useful decisions with visible evidence and uncertainty.

- [ ] Design versioned use-case APIs and portal views for data health, research, stock inputs, provenance and coverage; keep business rules on the backend.
- [ ] Introduce portfolio and AI workflows only after their data, permissions, evaluation and failure behavior are defined.
- [ ] Verify accessibility and trace a displayed result to its inputs and model version.

### SF-06 — Parallel operation and migration

**Goal:** Transition without data loss or a forced cutover.

- [ ] Reconcile old and new records and run selected workflows in parallel; document differing definitions.
- [ ] Define and test resumable migration, restore and rollback; secure user approval before cutover or retirement.
- [ ] Retain historical data and legacy services until the agreed verification and cutover criteria are met.

---

## 📊 Epic Summary — BullMonitor legacy

| ID | Title | Type | Impact | Effort | Status | Dependencies |
|---|---|---|---|---|---|---|
| **E-25** | Performance & scalability overhaul | TEC | 🔴 High | L | **Done** | — |
| **E-29** | Risk gate ("Safety check") on top picks | SCR/UX | 🔴 High | S | **In Progress** | — |
| VAL | 🔴 High | S | Done | E-06 |
| **E-31**
| **E-32** | Portfolio risk: sector cap + ATR stop suggestion | SCR | 🟡 Med | M | New | E-29 |
| **E-33** | Leaf redundancy / correlation matrix | VAL | 🟠 Med | S | ✅ Complete | E-06 |
| **E-3X** | Proof-of-concept: Six candidate alpha ideas | VAL | 🟠 Med | S | ✅ Complete | E-31 |
| **E-3Y** | ML model quality fixes (class weighting, model gating) | VAL | 🔴 High | S | **In Progress** | E-07 |
| **E-26** | Dashboard redesign
| **E-27** | Strategic gap signals — new alpha sources | SCR | 🔴 High | XL | **Done** (8/10; 2 blocked on external APIs) | E-25, E-26 |
| **E-22** | EPS curve & beat pattern scoring | SCR | 🔴 High | M | ✅ **Done** | — |
| **E-23** | Insider trading activity signal | SCR | 🟡 Med | S | ✅ **Done** | — |
| **E-02** | Timing & Environment pillar depth | SCR | 🟡 Med | M | New | — |
| **E-06** | Historical backtesting framework | VAL | 🔴 High | L | **In Progress** — framework validated, data accumulation phase | ≥6mo history |
| **E-24** | Weekly compaction of snapshot tables | TEC | 🟡 Med | S | New | — |
| **E-28** | Backend-first logic — eliminate FE business rule duplication | TEC | 🟡 Med | M | New | — |

### Parked (revisit later or absorbed)

| ID | Title | Reason |
|---|---|---|
| E-04 | Better alternatives | Depends on E-06 backtest proof. Low urgency. |
| E-07 | ML training | Blocked (F1≈0). Revisit after E-06. See [ML_BACKLOG.md](docs/ML/ML_BACKLOG.md). |
| E-09 | Watchlist with entry targets | Nice-to-have. After core is fast + correct. |
| E-10 | Notifications | After E-26 proves what alerts matter. |
| E-11 | Stop-loss reminders | Folded into E-32 (ATR stop suggestion). |
| E-13 | Entry timing optimiser | Speculative. After E-06 proves alpha. |
| E-14 | Portfolio correlation guard | Folded into E-32 (sector cap). |
| E-15 | Dip investigation engine | Research-heavy. After E-27. |

Dropped: E-20 (real-time prices, no use case at EOD horizon), E-21 (Orleans, unclear benefit). Done/absorbed: E-01, E-03, E-12, E-16, E-17, E-18, E-19.

---

## 📋 Execution Order — BullMonitor legacy

This is the previous BullMonitor order, retained for context. SignalForge sequencing and dependencies are listed above; legacy reprioritization remains an open decision.

| # | Epic | Rationale |
|---|---|---|
| 1 | **E-29** Risk gate | Goal is max ROI with minimal drawdown. Cheap, inputs already ingested. **Now.** |
| 2 | **E-30** Downside metrics | Can't claim risk minimisation without measuring it. |
| 3 | **E-31** Out-of-sample vs baseline | Reported +25% 30d excess is implausibly high; verify. |
| 4 | **E-26** Dashboard redesign | Fix what's shown. |
| 5 | **E-32** Portfolio risk | Sector cap + stop suggestion. |
| 6 | **E-33** Redundancy matrix | Avoid counting one signal many times. |
| 7 | **E-02** Timing & Environment depth | Pillar ceiling problem. |
| 8 | **E-06** Backtesting | Gate: proves everything works. |

Completed epics (E-22, E-23, E-24, E-25, E-27) are kept below for reference.

---

## 📝 Epic Details

---

### E-29. Risk Gate ("Safety check") on Top Picks
**Type**: SCR/UX | **Impact**: 🔴 High | **Effort**: S | **Status**: **In Progress**

**Problem**: Beta, ATR, IV and short interest are score inputs, so a strong signal can outvote risk and a volatile or about-to-report stock still reaches the top picks.

**Goal**: Every pick gets a plain-language safety verdict: 🟢 Go / 🟡 Caution / 🔴 Avoid, with human-readable reasons (e.g. "Reports earnings in 5 days"). Gate is separate from the score and never blended into it.

**Checks** (all from existing data): earnings inside holding window, high ATR%, high beta, low liquidity / small market cap, price below 200-day SMA.

**Acceptance criteria**:
- [x] Pure, unit-tested gate evaluator with configurable thresholds
- [x] Verdict + reasons exposed on pick contract (5-step `Level` + `Label`, verdict, flags)
- [x] Reasons written for non-experts (no jargon)
- [x] Avoid-verdict picks demoted below Go/Caution picks (Best Bet only)
- [x] Dashboard: `bm-risk-meter` (5 segments + label + reason chips) on the Best Bet card
- [x] Extend gate to ranked list / leaders endpoints + compact meter column and "Hide very risky" toggle (Top Picks cards + leaders table)
- [ ] Reasons with numbers in stock-detail drawer (with F26.8)
- [x] Tune thresholds once E-30 reports drawdown per level — **decision: keep current thresholds and level formula** (see E-30 findings; re-check as history grows)

---

### E-30. Downside Metrics in Backtest
**Type**: VAL | **Impact**: 🔴 High | **Effort**: S | **Status**: Done (analysis continues weekly)

Backtest reports only excess return and hit rate. Add: worst pick, P10 30d return, max drawdown within holding period, Sharpe/Sortino-style return per unit of risk. Report gated vs ungated picks (validates E-29).

**Delivered**: downside table, gated vs avoided comparison, per-check fired/not-fired table, in-memory threshold sweep (Avoid-only and level 2+ exclusion, first/second-half spread), experimental weighted-level variants. Output: `Docs/BacktestResults/ConvictionScore.md`.

**Findings** (ConvictionScore, top 20 weekly, 28 weeks, 499 picks, all-source overlap since ~1 Apr 2026):
- Allowed (levels 1-3) vs avoided (4-5): +6.5% vs +1.3% avg 30d return, P10 -14.7% vs -23.0%, lower drawdown and loss rate. The gate helps overall.
- Not stable: spread is +10% in the first half and about -1.7% in the second half, for every threshold variant tried. Overall result is driven by the first half.
- Per-check: Market (beta) and Swings separate downside best; Earnings, Liquidity, Size and Trend less so. Size (16 picks) and Trend (1 pick) samples are too small. Checks are correlated, so this is descriptive, not causal.
- Level formula (strongest flag intensity + 0.05 per extra flag) is hand-designed, not learned. Down-weighting Earnings/Size/Liquidity/Trend (0.6 and 0.3) gave equal or worse spread and did not fix the second half.
- Longer history is not possible yet: Finviz snapshots start ~1 Apr 2026 (see `DataAvailability`); Beta, market cap and volume are only in Finviz.

**Decision**: no threshold or weight changes. Re-run weekly; revisit when the sample has roughly doubled and the second-half spread is stable.

---

### E-31. Out-of-Sample Backtest vs Naive Baseline
**Type**: VAL | **Impact**: 🔴 High | **Effort**: M | **Status**: In Progress

Reported +25% 30d excess / 86% hit rate is suspiciously high. Verify: non-overlapping windows only, walk-forward hold-out never used to tune weights, point-in-time data (see Scoring V3 Phase 0 fixes), survivorship, transaction costs. Compare to baselines (top RS rating, SPY). If ConvictionScore does not clearly beat baseline, simplify.

**Delivered**: validation section in each scenario report (non-overlapping weeks across 5 start offsets, 0.3% round-trip cost, t-stat), naive baseline `TopN_ByTrendMomentum_Baseline`.

**Findings** (28 weeks since ~1 Apr 2026, top 20 weekly, 30d excess vs universe median):
- The +25% claim does not hold. Honest figure: ConvictionScore +4.7% avg, +3.8% median, 59% hit rate, +4.4% after costs, positive at all 5 start offsets (+2.1% to +7.5%).
- Significance: t=2.06 on all weeks, but only 0.89 on independent (non-overlapping) weeks (5 data points). Promising, not proven. One market regime.
- Baselines are weak: top RS rating is mostly tied scores (lottery, -5.0%); stretched-above-200d-average momentum -5.7%, avg worst drawdown -23%. Beating them proves little.

**Open**:
- [x] Equal-weight comparison: already covered. Excess is measured against the universe median each week, which is the equal-weight "buy everything" baseline.
- [x] Point-in-time review. Found one look-ahead leak: EDGAR rows are filtered by fiscal period end, but filings are published 45-90 days later. The backtest now applies a filing lag (45d quarterly, 90d annual) in `BacktestQueryService.ApplyEdgarFilingLag`. Other sources are filtered by snapshot date and look correct. Production is unaffected (it always uses today).
- [x] Re-run `TopN_ByConvictionScore` after the lag fix (3 Nov 2026): **+5.33% avg, +4.13% median 30d excess, 59.9% hit, +5.03% after costs, positive at all offsets (+2.7% to +7.1%)**. t=2.23 on overlapping weeks, 0.95 on independent weeks (5 points). The result did not drop as expected, it rose slightly. Only 25 weeks have data now (was 28), because the earliest weeks lack lagged EDGAR rows, so this is not a like-for-like sample. Conclusion: EDGAR look-ahead was not what drove the edge; evidence is still promising but unproven. Trend-momentum baseline unchanged at -5.7% (its EDGAR use is nil).
- [ ] Not fixable from here: survivorship (only currently active stocks are in the universe; delisted names are missing) and short history. Treat results as an upper bound.
- [ ] Re-check independent-week t-stat as weeks accumulate (target > 2)

---

### E-32. Portfolio Risk: Sector Cap + ATR Stop Suggestion
**Type**: SCR | **Impact**: 🟡 Med | **Effort**: M | **Status**: Done (first version)

Max N picks per sector in top list. Suggested stop-loss level from ATR per pick. Absorbs old E-11 and E-14.

**Delivered**: `RiskAssessment.SuggestedStopPrice/Percent` (price minus 2x ATR14, null when unknown), shown on Top Picks cards. "Max 3 per sector" toggle on Top Picks (keeps the highest ranked 3 per sector).
**Open**: validate the 2x ATR multiple in the backtest (how often would the stop have been hit vs. the loss avoided); portfolio-level sector concentration warning for held positions.

---

### E-33. Leaf Redundancy / Correlation Matrix
**Status**: ✅ Complete (analysis done, de-duplication tested and rejected)

Correlation matrix across ~170 leaves to detect one underlying signal being weighted several times (consensus and short-interest variants). Feeds weight cleanup.

**Delivered**: `LeafCorrelationScenarios.LeafCorrelationMatrix` (8 Mondays, every 2nd week, Pearson on leaf scores, pairs with >= 200 shared observations). Writes `docs/BacktestResults/LeafAnalysis/leaf_correlation.md` with pairs at |r| >= 0.80, combined weight, and the leaves that appear in the most strong pairs. Analysis only; changes no weights.
**Open**: [x] run it and review (3 Nov 2026); [ ] decide per cluster whether to merge leaves or lower weights (check against leaf quintile results first; do not cut a leaf that predicts well just because it is correlated).

**Findings** (22,974 stock-weeks, 14,232 pairs, 41 with |r| >= 0.80; weights below are within-sub-pillar weights, not global):
- **Exact duplicates (r = 1.00) across pillars, both sides carry weight**: `RsRating` (RelativePositioning 0.16 + SignalMomentum 0.17), `Perf6MRanking` = `PerfHalfYear` (0.20 + 0.22), `PerfRanking` = `PerfQuarter` (0.24 + 0.19), `IncomeQuality` (Foundation 0.08 + RelativePositioning 0.19), `EpsBeatRate8Q` = `EarningsConsistency` (0.04 + 0.23).
- **Largest cluster: price momentum counted in three pillars.** `PerfRanking`, `Perf6MRanking`, `PerfQuarter`, `PerfHalfYear` and `PriceVsSma200` correlate 0.83 to 1.00 and carry about 0.2 each in RelativePositioning, SignalMomentum and CurrentSignal. One idea is paid for about five times. Notable because the plain trend-momentum baseline lost -5.7% in E-31.
- **Strong but not identical (0.90 to 0.95), both weighted**: `CallDominance` vs `PutCallRatio` (0.45 + 0.45), `ObvSlopeNorm` vs `UpVolumeDominance` (0.25 + 0.30), `CurrentRatio` vs `QuickRatio` (0.22 + 0.38), `AllBuyDominance` vs `BestBuyDominance`, `AllSellAbsence` vs `BestSellAbsence`.
- **Zero-weight pairs** (margins, ROA/ROCE, insider variants, PT upside variants): harmless, no action.
- **De-duplication experiment** (proxy, `MomentumDeduplicationScenarios`): Top 20 current +5.16% avg 30d, +3.88% median, 58.3% hit vs variant +5.19%, +3.96%, 58.9%. Equal within noise.
- **De-duplication in the real engine (3 Nov 2026)**: zeroed the exact r=1.00 duplicates (`RsRating`, `Perf6MRanking`, `PerfRanking` in RelativePositioning; Foundation `IncomeQuality`, `EpsBeatRate8Q`) and reran `TopN_ByConvictionScore`. Before vs after: avg 30d +5.33% vs +5.28%, median +4.13% vs +3.77%, hit 59.9% vs 57.5%, after costs +5.03% vs +5.02%, t overlapping 2.23 vs 2.09, t independent 0.95 vs 0.89. Slightly worse on every metric, so **reverted; weights unchanged**. Duplication is real but removing it gives no gain and would force a score-history re-snapshot.
- **Not decided**: duplicates are redundant by construction,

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
**Type**: UX | **Impact**: 🔴 High | **Effort**: M | **Status**: **In Progress** — Signal Surge delivered; F26.8 (score breakdown drawer) postponed

**Problem**: Incorrect/stale info, dead elements, overlapping views. Doesn't answer Q1/Q2/Q3 clearly.

**Goal**: Each tab = ONE question. 5-second time-to-insight.

> **Cross-ref**: F26.11 (frontend parallel + skeleton) originated from E-25 performance work. Requires the `/api/analysis/ranked-fast` endpoint built in E-25.

#### Features

| ID | Feature | Effort | Status |
|---|---|---|---|
| **F26.1** | Dead code cleanup (component.ts) | S | ✅ |
| **F26.2** | Tab consolidation (max 4) | S | ✅ |
| **F26.3** | Data correctness audit | M | ✅ |
| **F26.4** | Q1 — "What to Buy" (top-15 + leaves + sparkline) | M | ✅ |
| ~~F26.5~~ | ~~Q2 — "Deteriorating" (score drops + leaf decay)~~ | ~~M~~ | Dropped — sell signals only on portfolio positions |
| **F26.6** | Q3 — "Track Record" (4-week outcome + hit-rate) | M | ✅ |
| **F26.7** | Command cards (3 max: Pick, Mover, Alert) | S | ✅ |
| **F26.8** | Score breakdown drawer | M | Postponed |
| **F26.9** | Mobile responsive (375px) | S | ✅ |
| **F26.10** | Freshness indicator | S | ✅ |
| **F26.11** | Frontend parallel + skeleton (`forkJoin`, shimmer loading, switch to `/ranked-fast`) | S | ✅ |
| **F26.12** | Detail page: header redesign (7d/28d trends, velocity, Zacks/Smart arrows, P/E, Rev Growth) | S | ✅ |
| **F26.13** | Detail page: information hierarchy reorder (Position → Narrative → Charts) | S | ✅ |
| **F26.14** | Detail page: key charts grid (EPS, Consensus, Insider, Ratings) with individual @defer | M | ✅ |
| **F26.15** | Detail page: trend histories (P/E, Short Interest, Dividend over 6 months) | M | ✅ |
| **F26.16** | Detail page: Zacks chart Y-axis inversion (rank 1 = top) | S | ✅ |
| **F26.17** | Detail page: narrative compact chips with pillar score badges | S | ✅ |
| **F26.18** | Detail page: Four-Pillar + Provider Data collapsed by default | S | ✅ |
| **F26.19** | Signal Surge — evidence-backed short-term surge signals, evidence-proportional weighting | M | ✅ |

**Signal Surge delivered (F26.19)**: Backtest-validated signal set: `EpsBeatStreak`, `SmartScoreDelta`, `InvestorHoldingChange7d`, `BestAnalystBuyCountDelta`, `HasActiveBuyback`, `ZacksRankDelta`, `PtRaiseRatio30D`, `BuzzRatio`. Evidence-proportional weights (Q1 8w basis). Replaced inverse signals (`analystUpsidePercent` level, `breakoutSignalCount`). New backend fields: `HasActiveBuyback` + `PtRaiseRatio30D`. See [ADR-002](.github/docs/architecture/ADR-002-signal-surge-weight-revision-2026-06.md).

**Principles**: One tab = one question. Top 15 not 500. Show the WHY. Freshness visible.

**Acceptance criteria**:
- [ ] Zero dead code
- [ ] Max 4 tabs, each distinct
- [ ] All values correct
- [x] Freshness always visible
- [ ] Mobile-usable
- [x] Detail page loads progressively (skeleton → data → deferred charts)
- [x] Key "over time" trends visible at a glance (P/E, short interest, ratings)
- [x] Signal Surge uses only backtest-validated signals

---

### E-27. Strategic Gap Signals — New Alpha Sources 🧠
**Type**: SCR | **Impact**: 🔴 High | **Effort**: XL | **Status**: **Done** (8/10 features; F27.5 & F27.7 blocked on external APIs)

**Problem**: System excels at "what analysts think" but blind to: smart money actions (options), management confidence (tone shifts), macro regime alignment, and volume-based institutional accumulation.

**Goal**: Add proven signals from Strategic Gap Analysis (Jul 2025). Each feature independent.

> **Copilot startup context**: Implements the "What BullMonitor Is Missing" research. Current data: TipRanks (analysts, insiders, news, sentiment, SmartScore), Zacks (rank, EPS), EDGAR (financials, Piotroski), FINRA (short interest), Finviz (technicals, valuation), Polygon (prices), Fred (yield curve, VIX, fed funds). Gap: no sentiment velocity tracking, no macro conditioning, no volume accumulation signal, no options flow, no earnings call NLP, no peer contagion, no thesis-based sell signals. Academic backing documented per feature below.

#### Features

| ID | Feature | Signal | Data status | Effort |
|---|---|---|---|---|
| **F27.1** | Sentiment velocity (14D) | `SentimentScore` delta = acceleration | ✅ Already synced | S ✅ |
| **F27.2** | Sector-relative strength | Stock 20D return − sector median | ✅ Finviz + prices | S ✅ |
| **F27.9** | Buzz-sentiment divergence | High buzz + neutral sentiment = pre-breakout | ✅ Already synced | S ✅ |
| **F27.3** | Volume accumulation (20D) | Net up-day vol, normalised 0–100 | ✅ StockPrice.Volume stored | M ✅ |
| **F27.6** | Sell signal / thesis tracker | Top-3 leaves at buy → alert on degradation | ✅ ScoreHistory | M ✅ |
| **F27.10** | Pre-earnings volume anomaly | Abnormal vol 3–5d before earnings | ✅ Volume + calendar | S ✅ |
| **F27.4** | Macro regime multiplier | 0.85–1.15 pillar weight adjuster | ✅ Fred data | M ✅ |
| **F27.8** | Peer contagion (5d lag) | Avg peer ForwardMomentum → spillover | ✅ Sector + scores | M ✅ |
| **F27.5** | Earnings call confidence delta | LLM tone-shift scoring | ❌ Transcripts + OpenAI | L | Blocked — external API |
| **F27.7** | Options flow signal | Unusual activity + P/C shift | ❌ Unusual Whales API | L | Blocked — paid API |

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
Phase A (existing data, immediate): F27.1 ✅, F27.2 ✅, F27.9 ✅
Phase B (minor additions): F27.3 ✅, F27.6 ✅, F27.10 ✅
Phase C (new logic): F27.4 ✅, F27.5 ❌ blocked, F27.8 ✅
Phase D (paid API): F27.7 ❌ blocked
```

**Acceptance criteria**:
- [x] ≥3 Phase A leaves integrated
- [x] Each leaf: unit test + null handling (V2 engine handles nulls gracefully)
- [x] Macro multiplier shifts weights
- [x] Thesis tracker stores buy-time snapshot
- [x] No external API for Phase A/B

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
**Type**: VAL | **Impact**: 🔴 High | **Effort**: L | **Status**: **In Progress** — framework validated, data accumulation phase

> Detail: [BACKTEST_BACKLOG.md](docs/BacktestResults/BACKTEST_BACKLOG.md)  
> Analysis: [BACKTEST-ANALYSIS.md](.github/docs/research/BACKTEST-ANALYSIS.md)  
> Results: [Docs/BacktestResults/_SUMMARY.md](Docs/BacktestResults/_SUMMARY.md)

**Problem**: No proof scoring produces alpha.

**What exists** (5 engines, 19 test scenarios):
- [x] Rolling weekly backtest (top-N picks, 14d/30d excess returns, hit rate)
- [x] Leaf-level quintile analysis (168 leaves × 3 horizons, Q1-Q5 spread, monotonicity)
- [x] Skip-period autocorrelation detection (6 horizons, genuine-vs-trailing verdict)
- [x] Breakout fingerprint reverse-engineering (pre-event signal state, lift analysis)
- [x] Data availability diagnostic

**✅ First Validation Results (May 2026)**:
- **ConvictionScore backtest**: +17.76% avg excess @ 30d, 83.3% hit rate → **🟢 STRONG**
- **Scoring engine v2 validated** — reliably identifies outperformers
- **Gate mechanisms working** — stale data filters preventing false positives
- **Breakout research alignment** — high-score picks match pre-breakout fingerprint profiles

**Current limitation**: Only 6 weeks of v2 scoring history available. Individual pillar/sub-pillar/signal tests require ≥12 weeks for statistical significance.

**Next milestone** (June 2026 — leaf fixes, **ready to implement**):
- [x] 🔴 Remove `MomentumAcceleration` weight (15% → 0%): spread -14.14% @12w, 0% mono
- [x] 🔴 Reduce `InsiderConsensus90D` (70% → 10%): -5.88% level spread @12w; removed from GemBoost registry
- [x] 🔴 Reduce `AvgPriceTargetUpside` (40% → 5%): -6.95% @12w — upside gap is inverse
- [x] 🟡 Remove `PriceToSales` weight (15% → 0%): -8.79% @12w
- [x] 🟡 Remove `DividendYield` weight (12% → 0%): -6.35% @12w
- [x] 🟡 Remove `VolumeSurge3v20` / `RelativeVolume5v20` (→ 0.00): concurrent with breakout, not predictive
- [x] 🟢 Raise `EpsGrowthYoYLatest` (0% → 6%) and `InvestorScore` (0% → 10%)
- [x] 🟡 Remove `NearBreakoutLevel` (0.20 → 0.00): sub-1× in 6/8 fingerprint scenarios; being at 20d high = already extended (29-5 rerun)
- [x] 🟡 Reduce `ObvSlopeNorm` (0.40 → 0.25): strong for weekly/streak (1.25–1.52×), neutral for daily; was overstated (29-5 rerun)
- [x] ✅ Confirmed keep `HigherLowsPattern` (0.15): 1.40–1.84× fingerprint ALL large-N daily; quintile was misleading (29-5 rerun)
- [x] ✅ Enriched all BreakoutReadiness + VolumeAccumulation leaf tooltip descriptions with backtest findings
- [x] 🟡 Remove `HedgeFundSharesChange` (0.25 → 0.00): -3.52% @4w, -3.21% @8w — 13F filings lag 45 days, already priced in
- [x] 🟢 Raise `BuybackSupport` (0.00 → 0.15): +4.94% delta @12w — binary signal, management repurchasing = confidence

**Completed milestone** (31-5-2026 20:19 UTC — post-§10.11 verification run):
- [x] ✅ Re-ran ConvictionScore, SignalMomentum, RelativePositioning, CurrentSignal, Foundation, InvertedRP, LeafQuintileAnalysis, BreakoutFingerprint (SubPillar 70min + AllSignals 370min deferred)
- [x] ✅ **ConvictionScore: +7.67% avg excess 14d, +25.32% 30d, 86.3% hit rate** — best 30d result yet
- [x] ✅ CurrentSignal improved: +3.85% → +6.37% 30d — Valuation cleanup confirmed effective
- [x] ✅ RelativePositioning tie rate: 90% → 76% — PerfRanking PerfQuarter-only change working
- [x] ✅ Leaf quintile (157K obs): weight misalignments confirmed, all corrective changes already in engine
- [x] ✅ `_SUMMARY.md` Key Observations filled with findings
- [x] ✅ BACKLOG July items audited; completed items closed

**Completed milestone** (31-5-2026 17:40 UTC — full recalibration backtest run):
- [x] ✅ Re-ran full suite: ConvictionScore, all 4 pillar tests, LeafQuintileAnalysis, BreakoutFingerprint — all passed (SubPillar 70min + AllSignals 370min deferred)
- [x] ✅ Database migrated: `20260531123735_FinvizEarningsDateParsed` applied
- [x] ✅ Recalculate-all completed with all June + §10.7/10.8 changes active
- [x] ✅ **ConvictionScore: +8.19% avg excess 14d, +23.62% 30d, 86.1% hit rate** — best result yet (see §10.10)
- [x] ✅ SignalMomentum confirmed dominant pillar: +11.13% excess 14d, +23.27% 30d, 73% hit rate
- [x] ✅ RelativePositioning excellent alpha (+26.15% 30d) but 90% tie rate — diversification needed
- [x] ✅ Foundation LOTTERY grade (99% tie) — by design, acts as filter not ranker
- [x] ✅ CurrentSignal still WEAK: median -0.35% 14d — Valuation sub-pillar confirmed as root cause
- [x] ✅ Quintile weight discrepancies explained: historical scores use old weights, spreads are signal-quality independent of weight
- [x] ✅ `DividendYield`, `BuybackSupport`, `InvestorScore` engine weights verified correct

**Completed milestone** (2-6-2026 — post-quintile weight revision + Signal Surge redesign):
- [x] ✅ Re-ran full suite excluding AllSignals + AllSubPillars: ConvictionScore, SignalMomentum, RelativePositioning, CurrentSignal, Foundation, InvertedRP, LeafQuintileAnalysis, BreakoutFingerprint — all passed
- [x] ✅ **SignalMomentum: +12.53% avg excess 14d, +23.53% 30d, 76.7% hit rate** — strongest short-term scenario
- [x] ✅ **ConvictionScore: +7.06% avg excess 14d, +25.15% 30d, 87.5% hit rate 30d** — most consistent 30d compounder
- [x] ✅ Leaf quintile re-run (168 leaves × 3 horizons, 157K obs): all inverse leaves confirmed zeroed
- [x] ✅ BuybackSupport identified as most underweighted signal (+3.67% Q1 4w); raised 0.15→0.25
- [x] ✅ ConsolidationSqueeze zeroed from BreakoutReadiness: only +0.006% at 4w (noise); positive only at 12w
- [x] ✅ VolumeSurge3v20 confirmed inverse (−1.0% to −2.8%) across all horizons; zeroed
- [x] ✅ BreakoutReadiness reweighted: RelativeStrengthBreakout 0.12→0.40, HigherLowsPattern 0.15→0.35, ObvRising 0.13→0.25
- [x] ✅ PTRaiseRatio30D promoted to leading PT leaf (0.30→0.40); AvgPTUpside level confirmed inverse (−2.6%)
- [x] ✅ VolumeAccumulation sub-pillar weight 0.06→0.02 (−1.02% avg 14d excess, negative scenario grade)
- [x] ✅ Signal Surge dashboard redesigned: replaced Breakout (inverse) with Buyback Active (+5.99% Q1 8w); replaced PT Momentum level (inverse) with PT Raises ratio (+4.62%)
- [x] ✅ Signal Surge now evidence-weighted (Q1 8w proportional); Earnings Beat leads at weight 9.25
- [x] ✅ `HasActiveBuyback` and `PtRaiseRatio30D` added to `StockSummaryResult` and Angular `StockSummary`
- [x] ✅ `_SUMMARY.md` fully documented with all findings, weight change table, and signal surge signal set
- [x] ✅ `BACKLOG.md` and `BACKTEST-ANALYSIS.md` updated

**Completed milestone** (20-8-2026 — velocity/acceleration leaf experiment + retroactive audit, see [ADR-003](.github/docs/architecture/ADR-003-velocity-leaf-experiment-2026-08.md)):
- [x] ✅ Backfilled `StockScoreHistory` full-universe from 2024-12-30 forward with `overwrite=true` (confirmed via `SnapshotDate` GROUP BY row-count check and `OPENJSON` presence queries against the JSON breakdowns)
- [x] ✅ 4 new speculative leaves implemented and backtested via `LeafExtraction_SmokeTest` + `LeafQuintileAnalysis` (skip-period engine, 150K+ obs, 12w horizon):
  - `EpsBeatMagnitudeTrend` (EarningsMomentum) — **0 quintile rows produced**; condition (active beat streak ≥3 quarters with computable trend) too rare in current data window. Kept at low weight (0.05) as an unevaluated cheap bet; re-run in Q4 2026 once more earnings history accumulates.
  - `CoverageBreadthDelta` (MarketPosition) — real signal confirmed (12w spread +0.0227, mono=0.75) but **sign was backwards**: declining/stable analyst coverage outperforms rising coverage (new-analyst discovery lags the thesis being priced in, not leads it). **Sign flipped** (`Sigmoid`→`InverseSigmoid`); weight kept at 0.05.
  - `QualityWeightedConsensusDelta` (AnalystConsensus) — weak/negligible spread (48K obs, 12w spread 0.0058, Q1>Q5). **Zeroed** (0.04→0.00); `BestBuyDominance` restored to 0.12.
  - `FinraShortChangeAcceleration` (ShortMomentum) — **confirmed noise**: near-zero/negative spreads, monotonicity degrades with horizon (0.50→0.25, worse than random at 12w). **Zeroed** (0.10→0.00); `FinraShortChange` restored to 0.70.
- [x] ✅ Retroactive data-sufficiency audit on existing conditional leaves: `SellDeclineTrend` (107K-116K obs, mono=0.50 unconditionally — matches prior documented event-conditional finding, no action needed) and `PreEarningsVolumeAnomaly` leaves (still only 40-81 obs, erratic — existing 0.01 weight cage from 2026-07-13 confirmed still correct, no change needed)
- [x] ✅ `ScoringEngineV2.cs` comments updated with 2026-08-20 dated rationale for every weight/sign change
- [x] ✅ ADR-003 written documenting the full experiment, results table, decisions, and lessons learned

**Next milestone** (July 2026):
- [ ] Accumulate 12+ weeks of v2 scoring snapshots (currently 6 weeks) — gate for statistical significance on individual leaf analysis
- [ ] **RelativePositioning tie-rate investigation**: 82% tied scores despite proven +28% 30d alpha; root cause is Momentum12M dominating. Consider: decomposing into sector-adjusted sub-signal, or adding a low-correlation 4th sub-pillar
- [ ] Re-evaluate `InvestorScore` (weight 0%, +6.79% Q1 12w, 100% mono) vs `InvestorHolding` (weight 80%, +11.2% Q1 8w) — possible rebalance within InvestorCrowd sub-pillar; wait for 12w history
- [ ] Re-evaluate `BuzzSentimentDivergence` Delta4w (+4.58% Q1 4w) — only 2,609 observations; wait for larger N before weighting
- [ ] Investigate `EpsGrowthYoYLatest` (weight 0%, +2.37% Q1 8w, 100% mono) — consistently top-20, clearly non-zero weight deserved
- [ ] Walk-forward validation: split history into calibration (oldest 60%) / holdout (newest 40%) — needs 12+ weeks minimum
- [ ] Regime-conditional analysis: bull/bear/sideways SPY splits — needs 40+ weeks
- [ ] Merge LeafBacktestEngine + SkipPeriodLeafBacktestEngine (80% code duplication)
- [ ] Batch-load BacktestQueryService (40+ DB round-trips → target 3)
- [ ] Run AllSignals backtest (370 min) — deferred from last run
- [ ] Run AllSubPillars backtest (70 min) — deferred from last run
- [ ] **Cross-leaf correlation/redundancy matrix** (new 2026-08-20, ADR-003 follow-up): several leaves are correlated by construction (multiple analyst-consensus variants, multiple short-interest variants) — a correlation matrix across all ~170 leaves could reveal double-weighting of the same underlying signal, directly relevant to the "why do 4 stocks all score this high" concern
- [ ] Re-run `EpsBeatMagnitudeTrend` leaf backtest once more earnings quarters accumulate (needs active beat-streak ≥3 quarters with computable trend; produced 0 quintile rows on 2026-08-20)
- [ ] Investigate why `CoverageBreadthDelta` inverts (new 2026-08-20) — decompose "coverage growth after a run-up" vs. "coverage growth on a quiet stock" as two separate leaves
- [ ] Revisit `QualityWeightedConsensusDelta` with a shorter window (30d vs prior-30d instead of 90d vs prior-90d) before fully abandoning — current 48K-observation sample may be too sparse/slow-moving at 90d


**Acceptance criteria**:
- [x] Trade log from history
- [x] ≥3 strategies (11 rolling + 168 leaf quintiles)
- [x] Benchmark comparison (SPY-relative excess returns)
- [x] Per-trade snapshot
- [x] **ConvictionScore alpha proof** → +17.76% excess validated ✅
- [ ] Granular signal validation (12+ weeks needed)
- [ ] Walk-forward validation
- [ ] Regime splits

---

### E-24. Weekly Compaction of Snapshot Tables
**Type**: TEC | **Impact**: 🟡 Med | **Effort**: S | **Status**: ✅ **Complete** (built as F25.11)

**Problem**: 5–7 identical daily rows per stock per week.

**Goal**: One per completed week. Current week untouched. Idempotent.

> Design: [E-24-snapshot-compaction-design.md](.github/docs/architecture/E-24-snapshot-compaction-design.md)

**Delivered**: `SnapshotCompactionService` compacts TipRanksRating, ZacksRating, FinvizSnapshot, TipRanksConsensusSnapshot in parallel. Sync dedup + Monday-anchor prevents future accumulation.

---

### E-28. Backend-First Logic — Eliminate Frontend Business Rule Duplication
**Type**: TEC | **Impact**: 🟡 Med | **Effort**: M | **Status**: New

**Problem**: Business logic (breakout signals, filtering criteria, scoring thresholds) has been duplicated between backend and frontend. This violates the single-source-of-truth principle: when rules change, both must be updated; divergence causes user-visible discrepancies (e.g., dashboard breakout signals ≠ detail page breakout signals).

**Principle**: The backend holds ALL business logic. The frontend is a presentation layer that consumes pre-computed results. Different views (dashboard, detail, widgets) share the same backend-computed data — never re-implement scoring/filtering logic in TypeScript.

**Goal**: Zero business logic in Angular components. All computed signals, filters, and scores come from API responses. Frontend only does: layout, formatting, user interaction state.

#### Audit Checklist

| # | Area | Current State | Target |
|---|---|---|---|
| 1 | Breakout signals (dashboard) | ✅ Fixed — backend `ComputeBreakoutSignals` returns signal names; FE consumes `breakoutSignals[]` | Done |
| 2 | Detail page breakout signals | ✅ Fixed — backend returns `BreakoutSignalDetails[]` with name, active, value, threshold | Done |
| 3 | Investment profile flags | BE computes, FE consumes | ✅ OK |
| 4 | Score velocity interpretation | ✅ OK — FE uses `isAccelerating` boolean from BE | Done |
| 5 | Sector percentile formatting | FE formats "Top X%" | ✅ OK (presentation only) |
| 6 | Filter thresholds (Not Broken Out, Acceleration) | FE uses pre-computed `relativeReturn7d/28d` from BE | ✅ OK (thresholds are presentation) |
| 7 | Narrative generation | BE computes, FE renders | ✅ OK |
| 8 | Price return interpretation | ✅ Fixed — `relativeReturn7d/28d` pre-computed on BE | Done |

#### Response Design Principle

Backend responses should be:
- **Fit-for-purpose**: Custom response DTOs per use case (summary list, detail, chart data)
- **Self-contained**: No secondary computation needed by consumer
- **Reusable**: Same response shape serves multiple components (e.g., `PriceReturnResponse` with absolute, relative-to-market, relative-to-sector — serves dashboard cards, detail page, and future widgets)

---

## 🔬 Data Gap Research — What's Missing & Where to Get It

### Current Data Inventory

> **22 Dec 2026:** legacy TipRanks payload endpoints return 404 in several checks. Pause TipRanks-dependent syncs; see [incident and recovery](docs/TipRanks-Analysis.md#incident-and-recovery-22-december-2026). Review false-unavailable flags and stale data before resuming. Alternative sources and their licenses need evaluation.
>
> **Next data-source work:** verify Polygon grouped-daily entitlement and historical limits with a real authorized account; investigate interior price gaps. Design and backtest date-aware provider fallback and data-coverage reporting before changing recommendations. Prototype SEC insider ingestion with source identity and publication-date provenance; live SEC access was not verified. See [offline probes](docs/TipRanks-Analysis.md#offline-recovery-and-data-quality-probes).

| Provider | Data | Frequency | Limitation |
|---|---|---|---|
| **TipRanks** | SmartScore, analyst ratings, PT, consensus, insiders, news sentiment, buzz | Previously weekly scrape | Legacy undocumented endpoints currently failing; stored data becomes stale |
| **Zacks** | Rank (1-5), EPS estimates, earnings dates | Weekly scrape | Unofficial, limited history |
| **EDGAR/SEC** | Revenue, EPS, assets, equity, Piotroski, all XBRL | Quarterly (filing lag) | 30-60 day lag behind reality |
| **FINRA** | Short interest (bi-monthly), daily short volume | 2×/month + daily | 2-week delay on short interest |
| **Finviz** | RSI, SMA, perf, P/E, sector, market cap | Daily scrape | Unofficial, snapshot only |
| **Polygon** | OHLCV daily prices | Daily | Free tier: 5 calls/min, 2yr history |
| **Yahoo Finance** | Fallback OHLCV prices | On-demand | Unofficial, unreliable |
| **FRED** | Yield curve, fed funds, VIX | Daily | Reliable, official |

### 🔴 Critical Data Gaps (High Alpha, Proven by Research)

#### 1. Earnings Calendar + Estimates Revisions (EPS estimate history)
**Why invaluable**: Zacks Rank is based on estimate revisions, but you only see the RANK (1-5), not the underlying data: how many analysts revised up/down, by how much, and when. Estimate revision momentum is the #1 predictor of future returns (Zacks Research 1979–present). Your breakout research confirmed `ZacksRankDelta` has 3.8× lift.

**What you're missing**:
- Individual analyst EPS/revenue estimate changes over time
- Consensus estimate trend (FY1, FY2, next quarter)
- Earnings surprise history beyond what EDGAR provides (real-time, not 30-day lag)
- Next earnings date + days-until-earnings

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **Financial Modeling Prep (FMP)** | 250 calls/day (free), 300/min (starter $14/mo) | ⭐⭐⭐⭐ | Best free option. Has `/analyst-estimates`, `/earnings-surprises`, `/earnings-calendar`. 5yr history. |
| **Alpha Vantage** | 25 calls/day (free), 75/min ($50/mo) | ⭐⭐⭐ | `EARNINGS` endpoint. Limited free tier. |
| **SEC EDGAR** | 10 req/sec | ⭐⭐⭐ | Already used. Has actual EPS but NOT estimates. |
| **Nasdaq Data Link (Quandl)** | 50 calls/day free | ⭐⭐ | Deprecated datasets. Unreliable. |

**Follow-up (Dec 2026)**: Verify FMP free-tier symbol and endpoint access, retention terms, and current pricing before relying on it. At 3-4 calls per stock, 100 stocks require 300-400 calls per refresh, exceeding a 250/day allowance without reduced scope or caching. Compare Finnhub and Alpha Vantage, including Alpha Vantage's advertised eligibility-based open-source allowance.

---

#### 2. Institutional Ownership Changes (13F filings)
**Why invaluable**: Institutional ownership changes predict returns 1-3 months forward (Yan & Zhang 2009). Stocks with increasing institutional ownership outperform by 3-5% annually. Combined with insider buys (which you already have at 2.3× lift), this creates a "smart money convergence" signal.

**What you're missing**:
- % institutional ownership
- Quarter-over-quarter change in institutional holders
- Top holders identity (BlackRock, Vanguard adding/trimming)
- Number of new positions vs closed positions

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **SEC EDGAR 13F** | 10 req/sec | ⭐⭐⭐⭐⭐ | Official, complete, free. Quarterly filings. All institutional managers >$100M must report. You already scrape EDGAR — just need new filing type. |
| **FMP** | 250/day free | ⭐⭐⭐⭐ | `/institutional-holder` endpoint. Pre-parsed. |
| **Fintel** | Very restrictive free | ⭐⭐ | Good data but paywall. |

**Recommendation**: **SEC EDGAR** (already integrated!). Parse 13F-HR filings for your universe. Quarterly cadence is fine — institutional rebalancing is slow. Alternatively FMP `/institutional-holder` for pre-parsed data.

---

#### 3. Options Flow / Put-Call Ratio
**Why invaluable**: Options market leads the stock market by 1-5 days (Easley et al. 1998, Pan & Poteshman 2006). Unusual options activity precedes 75% of major moves. Put/Call ratio extreme readings are contrarian signals. Your E-27 identified this as F27.7 but marked it "paid API" — there ARE free alternatives.

**What you're missing**:
- Put/Call ratio (equity-only, per stock)
- Unusual volume alerts (call volume > 3× average)
- Options open interest changes
- Implied volatility rank (IVR) — fear gauge per stock

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **CBOE** (delayed data) | Public, no auth | ⭐⭐⭐ | Market-wide P/C ratio. Not per-stock. Good for macro overlay. |
| **Nasdaq Options Chain** | Public scrape | ⭐⭐ | Volume data available but scraping-heavy. |
| **Unusual Whales** | $0 API gone, now $30/mo | ⭐⭐⭐⭐⭐ | Best quality but paid. |
| **Polygon Options** | Free tier: 5/min | ⭐⭐⭐ | Has options aggregates. Very limited on free. |
| **Barchart** | 25 calls/day free | ⭐⭐⭐ | Has unusual activity endpoint. |

**Recommendation**: **CBOE market-wide P/C ratio** (free, reliable) as a macro signal overlay. For per-stock: **defer until $30/mo Unusual Whales becomes worth it** after proving the system generates consistent returns. Or use Polygon options aggregates (very slow on free tier).

---

#### 4. Volume Profile / OHLCV with Volume
**Why invaluable**: You have Polygon prices but your breakout research shows volume signals are untapped. Chordia & Swaminathan (2000) proved volume leads price by 1 week. You identified F27.3 (Volume Accumulation) and F27.10 (Pre-earnings Volume Anomaly) but marked them "Needs OHLCV history."

**What you're missing**:
- Daily volume with OHLCV (you may have this via Polygon but aren't using it)
- Average volume (20-day, 50-day) for anomaly detection
- Up-day vs down-day volume split (On-Balance Volume)
- Relative volume (today vs 20-day average)

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **Polygon** (existing!) | 5/min free | ⭐⭐⭐⭐ | You already have this! `/v2/aggs/ticker/{}/range/1/day/` includes volume. Check if you're storing it. |
| **Yahoo Finance** | No official limit | ⭐⭐⭐ | Unofficial. Includes volume in OHLCV. |
| **Alpha Vantage** | 25/day free | ⭐⭐⭐ | `TIME_SERIES_DAILY` includes volume. |

**Recommendation**: **Check your Polygon entity** — you likely already store volume but don't use it. If so, F27.3 and F27.10 are zero-cost to implement.

---

#### 5. Earnings Call Transcripts (NLP sentiment)
**Why invaluable**: CEO/CFO tone in earnings calls predicts next-quarter returns (Loughran & McDonald 2011, Li 2010). Confidence/hedging word frequency delta between consecutive calls has ~2× lift. Your E-27 F27.5 identified this.

**What you're missing**:
- Full earnings call transcripts (text)
- Historical transcripts (4+ quarters for delta)
- Management tone scoring

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **FMP** | 250/day free | ⭐⭐⭐⭐ | `/earning_call_transcript` — full text! Covers most S&P 500 stocks. Free tier sufficient for ~60 stocks/day. |
| **SEC EDGAR 8-K** | 10 req/sec | ⭐⭐ | Some companies attach transcripts to 8-K. Inconsistent. |
| **Seeking Alpha** | Scraping TOS violation | ❌ | Don't. |
| **Motley Fool Transcripts** | Public, scrapable | ⭐⭐⭐ | Available online, covers major stocks. Fragile. |

**Recommendation**: **FMP** (same API as earnings estimates — one key, two data sources). Or defer until you have LLM budget — raw text needs NLP processing (even a simple word-frequency model works per Loughran-McDonald dictionary).

---

#### 6. Sector/Industry ETF Flows & Performance
**Why invaluable**: Sector rotation predicts individual stock returns (Moskowitz & Grinblatt 1999). Money flowing into a sector lifts all boats. You have Finviz sector labels and benchmark prices (SPY + sector ETFs) — but you're not computing sector-relative strength or flow signals systematically.

**What you're missing**:
- Sector ETF fund flows (net inflows/outflows)
- Sector performance ranking vs market (which sectors are leading)
- Individual stock vs sector alpha (stock outperforming its sector = quality signal)

**Free sources**:
| Source | Rate Limit | Quality | Notes |
|---|---|---|---|
| **Your existing data!** | N/A | ⭐⭐⭐⭐ | You already sync XLK, XLF, XLV etc. Just compute: `stock_20d_return - sector_etf_20d_return`. This IS F27.2. |
| **ETF.com / etfdb.com** | Scrape | ⭐⭐ | Fund flow data. Monthly. |
| **FRED** | Unlimited | ⭐⭐ | Limited to money-market flows, not sector-specific. |

**Recommendation**: **Use what you have.** F27.2 (Sector-relative strength) requires zero new data sources — just a computed signal from existing prices. High priority, zero cost.


---

### E-3X. Proof-of-Concept: Six Candidate Alpha Ideas
**Type**: VAL | **Impact**: 🟠 Med | **Effort**: S | **Status**: ✅ **Complete**

**Objective**: Screen six high-conviction alpha hypotheses using existing historical data (28 rolling weeks, ~560 observations per idea) to identify which merit faithful, point-in-time implementation.

**Ideas tested**:
1. **Idea 1: Earnings Drift** — Detect post-earnings price drift by boosting ConvictionScore when EarningsPower > 65
2. **Idea 2: Regime-Aware Weighting** — Dynamic pillar re-weighting based on momentum-vs-quality balance
3. **Idea 3: Insider Trends** — Boost when CurrentSignal insider-related leaf > 60
4. **Idea 4: Technical Confirmation** — Blend CurrentSignal + SignalMomentum; penalize conflicted scores
5. **Idea 5: Short Interest Filter** — Penalize (×0.85) when RelativePositioning < 40 (proxy for high-short/distress)
6. **Idea 6: Liquidity Targeting** — Add bonus when CurrentSignal volume-related leaf > 60

**Key findings** (see `docs/BacktestResults/IDEA_POC_INTERPRETATION.md`):
- **Idea 5 (Short Interest Filter)**: ✅ **PROMISING** — +5.47% avg 30d (vs +5.33% baseline), +14 bps gain, hit rate 59.1%
- **Idea 3 (Insider Trends)**: ⚠️ **Marginal tie** — +5.25% avg (−8 bps), but median +4.19% (vs +3.77%). Inconclusive; requires faithful retest with true trend acceleration
- **Ideas 1, 6**: 🔴 **Underperformers** — −32 bps each; proxy aggregates already baked into ConvictionScore (collinearity/mean reversion)
- **Ideas 2, 4**: 🔴 **Clear losers** — −37 bps (regime-aware, median crashes) and −98 bps (technical, worst performer)

**Root causes of proxy failure**:
- Broad aggregates instead of point-in-time directional signals (e.g., EarningsPower vs beat % + guidance raised?)
- No leakage control; same historical data for proxy tuning and backtest
- Collinearity with ConvictionScore (ideas 1, 2, 6 re-weight existing pillars)
- Weak regime signals (momentum vs quality gap too crude for mixed markets)

**Deliverables**:
- [x] Six xUnit scenario tests (28-week rolling window, Top 20 picks)
- [x] Per-idea result files (docs/BacktestResults/Idea*_*.txt)
- [x] Consolidated interpretation report (IDEA_POC_INTERPRETATION.md)
- [x] Root-cause analysis and recommendations

**Next steps**:
- **Promote Idea 5** to faithful implementation: real FINRA short interest + borrow-cost curve + altman Z-score filtering
- **Queue Idea 3** for extended testing: true 6-week insider-trend acceleration, buy vs sell separation
- **Shelve Ideas 1, 2, 4, 6** (documented collinearity / regime mismatch)
- **Plan medium-term ML**: walk-forward cross-validation using existing MlFeatureVector schema (insider, earnings, options, consensus, hedge-fund features)


### 🟡 Nice-to-Have Data (Lower Priority)

| Data | Why | Source | Cost | Priority |
|---|---|---|---|---|
| **Dividend history (ex-dates, amounts)** | Dividend growth rate, payout ratio trend | FMP free / Polygon | Free | Low (you have yield from Finviz) |
| **Insider transaction details** | Buy amounts, cluster detection | SEC Form 4 via EDGAR | Free | Low (TipRanks already summarises) |
| **Congress/Senate trades** | 38% CAGR (Ziobrowski 2004) | Quiver Quant API | Free (limited) | Fun, low reliability |
| **Dark pool activity** | Institutional accumulation | FINRA ADF data | Free (delayed) | Medium (complex to interpret) |
| **Economic calendar** | CPI, FOMC, NFP dates for volatility | FMP / Trading Economics | Free | Low (VIX already captures) |
| **Share buyback announcements** | 1-2% annual alpha (Ikenberry 1995) | SEC 10-K/8-K | Free | Medium |

---

### 📊 Prioritised Implementation Plan

| Priority | Data | Source | Effort | Lift Estimate | Notes |
|---|---|---|---|---|---|
| **1** | Volume signals (F27.3, F27.10) | Polygon (existing!) | S | 2.0-2.5× | ✅ `StockPrice.Volume` already stored! OBV + anomaly in VolumeAccumulation leaf |
| **1b** | Breakout Readiness (F27.13) | Existing OHLCV | S | 3.0× | ✅ New leaf: consolidation squeeze, near-high, volume surge, higher lows. + Multi-signal convergence bonus (15%) |
| **2** | Sector-relative strength (F27.2) | Existing prices + ETFs | S | 2.0× | ✅ Implemented — `ComputeSectorRelativeStrength` leaf in RelativePositioning pillar (10% weight). Uses SectorEtfMapping + 5/10/20d relative returns + RS trend slope. |
| **3** | Earnings estimate revision velocity | Self-derived from TipRanks sync | S | 3.0-4.0× | ✅ `TipRanksEstimateRevision` table added — weekly snapshots of future-quarter estimates captured during sync. No new API needed. |
| **4** | Institutional ownership (13F) | SEC EDGAR (existing!) | M | 2.0-3.0× | New filing type, existing scraper |
| **5** | Earnings call transcripts | FMP (250/day free) | L | 2.0× | Needs NLP/LLM processing |
| **6** | Options P/C ratio (market-wide) | CBOE (free) | S | 1.5× | Macro overlay only |
| **7** | Per-stock options flow | Unusual Whales ($30/mo) | M | 2.5-3.0× | Defer until ROI proven |

---

### 🔑 Key Insight

**You're closer than you think.** Priorities 1 and 2 require ZERO new API integrations — just computation on existing data. Priority 3 (estimate revision velocity) is now self-derived from TipRanks data already synced — `TipRanksEstimateRevision` captures weekly estimate snapshots during sync, enabling revision velocity computation with zero additional API calls.

**Top 3 priorities now require ZERO new API integrations — all use existing data.**

---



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

