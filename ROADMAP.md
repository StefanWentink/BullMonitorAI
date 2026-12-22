# BullMonitor — Development Roadmap

## New direction: Signal Forge

**Signal Forge** is the proposed parallel rebuild in this repository. Preserve BullMonitor's data and Aspire conventions while redesigning syncing, calculation, API and portal in new `SignalForge.*` projects. Reused implementation is copied, reviewed and tested in SignalForge rather than linked to legacy implementation projects. The existing application and its data remain intact during the transition.

The [Signal Forge plan](docs/architecture/SIGNALFORGE-PLAN.md) owns the architecture, data-safety rules, phases and links to prior research; the [SignalForge backlog](BACKLOG.md#signalforge-rebuild) owns actionable work and status. Investment horizon, audience, source selection, budget and storage topology remain open. No new project or cutover is implied by this plan.

The BullMonitor-specific architecture and completed phases below are historical reference, not the SignalForge design. Legacy work remains recorded in the backlog; its priorities require an explicit decision during the rebuild.

## North Star

> **Q1** — "I have 500 euros this month. Which stock should I buy now?"
> **Q2** — "I own these positions. Which should I sell today, and what should I replace it with?"
> **Q3** — "Does the engine actually work? Prove it."

---

## How We Work

| Document | Purpose | Update cadence |
|---|---|---|
| **ROADMAP.md** (this file) | Vision, architecture snapshot, what's next | When vision or direction changes |
| **BACKLOG.md** | All open work — summary table + detailed specs | Every session |
| `.github/instructions/copilot-workflow.instructions.md` | Iteration protocol & behavioral rules | When process changes |

### Epic Structure (in BACKLOG.md)

```
Summary row: ID | Title | Type | Impact | Effort | Risk | Status | Dependencies
Detail:      Problem → Goal → Scope sketch → Acceptance criteria → Notes
```

### Conventions

| Dimension | Values |
|---|---|
| **Types** | SCR (scoring), VAL (validation), FUN (feature), ARC (architecture), AES (UX), TEC (tech debt) |
| **Effort** | XS (<2h), S (half day), M (1–2d), L (3–5d), XL (1–2w) |
| **Status** | `New` → `Refined` → `Planned` → `In Progress` → `Done` · `Blocked (reason)` |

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
