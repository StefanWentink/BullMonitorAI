# BullMonitor — Development Roadmap

## North Star

> **Q1** — "I have 500 euros this month. Which stock should I buy now?"  
> **Q2** — "I own these positions. Which should I sell today, and what should I replace it with?"  
> **Q3** — "Does the engine actually work? Prove it."

---

## How We Work

### Document roles

| Document | Purpose | Update cadence |
|---|---|---|
| **ROADMAP.md** (this file) | Vision, methodology, architecture snapshot, ground rules, completed-phase archive | When vision or rules change |
| **BACKLOG.md** | All open work — scannable summary table at top, detailed specs below. Single source of truth for planning. | Every session — status, estimates, new ideas |

### Workflow

1. **Capture** — Every idea goes into BACKLOG.md immediately, even if just a one-liner. Status: `New`.
2. **Refine** — Before starting work, flesh out: problem statement, scope sketch, dependencies, effort estimate, acceptance criteria.
3. **Plan** — Pick epics for the next sprint based on the priority table. Move status to `Planned`.
4. **Execute** — Work the epic. Status: `In Progress`. Interleave CR steps when touching related code.
5. **Validate** — Build green, tests pass, acceptance criteria met. Status: `Done`. Move to archive.

### Iteration protocol

1. **Announce** — State goal, steps, and approach for the current task. Reference roadmap/backlog and explain *why this task is important now*. Ask questions if unclear.
2. **Align** — User gives pointers, answers, clarifications. May loop until aligned.
3. **Look-ahead** — Before executing: identify the *next* story. Ask questions for it so user can think/type while work proceeds.
4. **Execute** — Do the current task. Report what was done.
5. **Confirm** — User tests and confirms.
6. **Repeat** — Announce next task + ask follow-ups for the one after.

### Change documentation

For every non-trivial scoring or architecture change, document:
- **Functional rationale** — Why did we do it? What problem does it solve for the user?
- **Technical rationale** — Why did we implement it this way? What alternatives were considered?
- **Expected effect** — Concrete example showing before/after impact.

### Epic anatomy (in BACKLOG.md)

```
Summary table row: ID | Title | Type | Impact | Effort | Risk | Status | Dependencies
Detail section:    Problem → Goal → Scope sketch → Acceptance criteria → Notes
```

### Types

| Code | Meaning |
|---|---|
| **SCR** | Scoring engine quality |
| **VAL** | Validation / backtesting / proof |
| **FUN** | Functional feature (user-facing) |
| **ARC** | Architecture / infrastructure |
| **AES** | Aesthetic / UX / frontend |
| **TEC** | Tech debt / code health |

### Effort (T-shirt)

| Size | Meaning |
|---|---|
| **XS** | < 2 hours |
| **S** | Half day |
| **M** | 1–2 days |
| **L** | 3–5 days |
| **XL** | 1–2 weeks |

### Status flow

`New` → `Refined` → `Planned` → `In Progress` → `Done`  
Blocked items: `Blocked (reason)`

---

## Architecture Today

| Area | Status |
|---|---|
| Scoring engine | Four-pillar ring (Foundation, Trajectory, Timing, Environment) + ConvictionScore blend. Pure static, no legacy branches. |
| Data sources | TipRanks, Zacks, FINRA, EDGAR, Finviz. FMP/Yahoo removed entirely. |
| Score history | Daily snapshots, velocity (7d/28d), stability index. |
| Portfolio intelligence | Position health, thesis-broken detection, proactive switch opportunities, sell signals. |
| ML pipeline | 9 `IScoreContributor`, 20+ `ILabelStrategy`, walk-forward training, `MlModelRegistry`. **Contributors disabled** — F1 ≈ 0 across all models (May 2026). Infrastructure preserved. |
| Frontend | Dashboard, detail view, score history chart, sparklines, narrative panel, portfolio panel, earnings watch. |
| Codebase health | 189 warnings (from 893). Legacy score fields dropped. `UseRingEngine` removed. |

---

## Completed Phases (Archive)

All six original phases have been delivered. Details preserved here for reference.

<details>
<summary>Phase 0 — Research Foundation ✅</summary>

Two-score philosophy (OverallRingScore × 0.40 + ForwardMomentumScore × 0.60 = ConvictionScore).
Empirical backing for every leaf documented in skill files. Horizon clarity established (2–12 week ForwardMomentum window).
</details>

<details>
<summary>Phase 1 — Clean Foundation ✅</summary>

FMP/Yahoo removed from scoring. Engine made injectable. DataCoverage added. StockAnalysisData extended with Finviz + EDGAR.
AiInsight dimension retired.
</details>

<details>
<summary>Phase 2 — Factor Ring Engine ✅</summary>

4 pillars + 4 bridges built. ForwardMomentumScore with 7 change-signal leaves + convergence premium.
ConvictionScore blend. ScoringCurves for all leaves. EdgarMetricsService. Legacy engine removed.
</details>

<details>
<summary>Phase 3 — Score History ✅</summary>

StockScoreHistory entity with daily snapshots. ScoreVelocity (OLS slope). Velocity visible in API.
Score trend sparkline on frontend. Legacy score columns dropped from entity and database.
</details>

<details>
<summary>Phase 4 — Portfolio Intelligence ✅</summary>

PortfolioPosition health. Thesis-broken detection with configurable thresholds. Proactive switch opportunities.
Portfolio dashboard panel with sell alerts, replacement counts, P&L in USD/EUR.
</details>

<details>
<summary>Phase 5 — ML Integration ✅</summary>

9 IScoreContributor implementations. 20+ ILabelStrategy. RisePredictionTrainer + RingOutcomeTrainer with walk-forward validation.
MlModelRegistry. DrawdownRisk + ConvictionDecay strategies created.
</details>

<details>
<summary>Phase 6 — Frontend Elevation ✅</summary>

Score history chart (6 toggleable series). Sparklines with slope colouring. Narrative panel (strengths, catalysts, concerns, sell signals, metrics).
Portfolio actions panel. Earnings watch endpoint. Sector percentile ranking.
</details>

<details>
<summary>Cleaning Routine — Rounds 1–3 ✅</summary>

893 → 189 warnings across 3 rounds. FMP/Yahoo dead code removed (entities, services, DI, DB tables dropped).
UseRingEngine flag removed. Legacy StockScoreHistory columns dropped. Migrations: DropFmpAndYahooRatings, DropLegacyScoreHistoryColumns.
</details>

---

## What's Next

All future work is tracked in **[BACKLOG.md](BACKLOG.md)**.

The backlog is organised into **epics** grouped by tier (Scoring Quality → Engine Validation → Platform Evolution → Infrastructure).
Each epic has a rationale, scope sketch, and dependencies.

### Sub-Backlogs

Complex epics have their own detailed backlog files, linked from the main backlog:

| File | Epic | Stories |
|---|---|---|
| [docs/ML/ML_BACKLOG.md](docs/ML/ML_BACKLOG.md) | E-07 ML Training & Validation | ML-01 through ML-06: scenario config, breakout detectors, pre-breakout analysis, reversal/sector/volume variants |
| [docs/BacktestResults/BACKTEST_BACKLOG.md](docs/BacktestResults/BACKTEST_BACKLOG.md) | E-06 Backtesting Framework | B-01 through B-12: result output, filtering, speed, outlier analysis, pillar diagnosis |

---

## Ground Rules

- **Read the relevant skill file before generating code in that area.**
- `StockScoringEngine` must never import from `BullMonitor.Mine.*` — only `Data.Abstractions`.
- Every new entity needs: EF configuration class, unique index, migration.
- Every new scoring leaf needs: a `ScoringCurves` entry, a unit test, a weight in `StockAnalysisOptions`.
- Never raise ML weight above 0.10 without a documented back-test result.
- All services registered as singletons. DbContext via `IFactory<BullMonitorDbContext>`.
- Async methods propagate `CancellationToken` to every awaitable call.

---

## Skill File Index

| File | Covers |
|---|---|
| `.github/skills/scoring-engine/SKILL.md` | Factor Ring full specification + research backing table |
| `.github/skills/forward-momentum/SKILL.md` | ForwardMomentumScore — 7 change-signal leaves + convergence premium |
| `.github/skills/portfolio-intelligence/SKILL.md` | Q2 architecture — portfolio layer |
| `.github/skills/score-history/SKILL.md` | Score history entity + velocity |
| `.github/skills/ml-dotnet/SKILL.md` | ML.NET integration |
| `.github/skills/clean-architecture/SKILL.md` | Layer rules |
| `.github/skills/mediatr-cqrs/SKILL.md` | Command/Query patterns |
| `.github/skills/ef-core/SKILL.md` | EF patterns |
| `.github/skills/angular19/SKILL.md` | Angular patterns |
| `.github/skills/testing/SKILL.md` | Test patterns |
| `.github/skills/code-health-analysis/SKILL.md` | Architecture analysis, cleaning routine |
