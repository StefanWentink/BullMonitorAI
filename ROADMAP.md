# BullMonitor — Development Roadmap

## North Star

Answer two questions reliably:

> **Q1** — "I have 500 euros this month. Which stock should I buy now?"
> **Q2** — "I own these positions. Which should I sell today, and what should I replace it with?"

---

## Current State Assessment

| Area | Status | Problem |
|---|---|---|
| Scoring engine | 9 flat weighted dimensions | Too much noise; FMP/Yahoo weak; no temporal memory; static (not injectable) |
| Data sources | TipRanks, Zacks, FINRA, EDGAR, Finviz, FMP, Yahoo | EDGAR + Finviz not yet wired into scoring |
| Score history | ❌ Not built | Engine has no memory — can't detect thesis changes |
| Portfolio intelligence | ❌ Not built | No sell signal, no replacement ranking |
| ML | Infrastructure ready (`IScoreContributor`) | No training data yet; engine not injectable |
| Frontend | Dashboard + detail view functional | No factor breakdown visualisation; no portfolio action panel |

---

## Phase Overview

```
Phase 0 — Research Foundation      (design-only — no code)
Phase 1 — Clean Foundation         (prerequisite — do first)
Phase 2 — Factor Ring Engine       (answers Q1 partially)
Phase 3 — Score History            (required for Q1 fully + Q2)
Phase 4 — Portfolio Intelligence   (answers Q2)
Phase 5 — ML Integration           (quality improvement for both)
Phase 6 — Frontend Elevation       (makes answers visible and actionable)
```

Each phase has a clear **definition of done** and does not depend on later phases.
Always remind the user which phase is next when one is completed.

---

## Phase 0 — Research Foundation

**Goal:** Agree on the scoring philosophy and academic backing for every leaf before writing code.
This is a design-only phase. Output: updated skill files, no source changes.

### 0.1 — The two-score philosophy
The engine produces two independent scores:
- `OverallRingScore` — cross-sectional quality: "how good is this stock right now?"
- `ForwardMomentumScore` — trajectory: "which stock is developing into the biggest winner in 2–12 weeks?"
- `ConvictionScore` = `OverallRingScore × 0.40 + ForwardMomentumScore × 0.60` — the Q1 answer

The 60/40 split toward forward momentum is deliberate.
**Alpha lives in the recognition gap: stocks scoring 52–78 on the ring with strongly rising ForwardMomentum.**
A stock already at ring 90 is fully priced. No edge.

### 0.2 — Empirical backing for every leaf
Each leaf must have a named paper or empirical study behind it.
No intuition-only leaves. Full table in `scoring-engine.md`.
Key anchors:
- Jegadeesh & Titman (1993): price momentum
- Chan, Jegadeesh & Lakonishok (1996): estimate revision momentum (Zacks rank change)
- Brav & Lehavy (2003): analyst PT revision burst (14-day window)
- Womack (1996): consensus drift as leading indicator
- O'Neil CAN SLIM (1988): stage-2 breakout near 52W high
- Sloan (1996): accruals anomaly (EarningsQuality leaf)
- Piotroski (2000): F-score balance sheet improvement
- Fama & French (2015): profitability + investment factors
- Asness, Moskowitz & Pedersen (2013): factor convergence premium

### 0.3 — ForwardMomentumScore design
7 change-signal leaves, all measuring rate of change not absolute level.
Full specification in `.github/skills/forward-momentum.md`.
Convergence premium: ≥ 4 of 7 leaves active → 1.08× multiplier.

### 0.4 — Horizon clarity
- Do not build signals for < 2 week horizon (noise)
- Do not build signals for > 12 week horizon in ForwardMomentum (too slow for monthly capital)
- EDGAR trends and FCF slopes belong in the ring Quality pillar (12+ week horizon)
- PT burst, Zacks rank change, technical breakout belong in ForwardMomentum (2–8 week horizon)

**Definition of done:** `scoring-engine.md`, `forward-momentum.md`, and `portfolio-intelligence.md`
are complete and agreed. No code written.

---

## Phase 1 — Clean Foundation

**Goal:** Fix structural debt before rebuilding the engine. No new features.

### 1.1 — Remove FMP / Yahoo from scoring
- FMP and Yahoo are used only in `AnalystConviction.WallStreet` leaf (15% weight)
- Data quality is weaker than TipRanks; they add noise, not signal
- Keep sync pipelines intact (may be used for price history) — remove only from scoring
- Read skill: `scoring-engine.md`

### 1.2 — Make the scoring engine injectable
- `StockScoringEngine` is currently a `static` class — cannot be mocked, cannot accept `IScoreContributor`
- Convert to a registered singleton service
- Read skill: `ml-dotnet.md`, `clean-architecture.md`

### 1.3 — Add `DataCoverage` to `ScoreDimension`
- Each dimension/bridge reports `Coverage` (0–100%): `(non-null leaves / total leaves) × 100`
- Carry coverage through to the API response and frontend
- A score of 68/45% coverage is meaningfully different from 68/92% coverage

### 1.4 — Extend `StockAnalysisData` bag
- Add `FinvizSnapshot? LatestFinviz`
- Add `EdgarMetrics? EdgarMetrics` (pre-computed derived values — see `scoring-engine.md`)
- `EdgarMetrics` is a computed record, not a raw entity — computed by a new `EdgarMetricsService`
- Extend `StockAnalysisQuery` to populate both

### 1.5 — Retire `AiInsight` dimension
- News/blogger sentiment is too noisy as a standalone dimension
- `SmartScore` moves to Smart Money bridge
- `ConsensusDrift` stays (useful); news/blogger signals dropped from scoring
- `NewsSentiment` and `BloggerSignal` leaves removed

**Definition of done:** Build is green, existing tests pass, FMP/Yahoo removed from scoring path, engine is injectable, `DataCoverage` flows through to API.

---

## Phase 2 — Factor Ring Engine

**Goal:** Replace the 9-dimension flat stack with the 4-pillar + 4-bridge ring AND build the
`ForwardMomentumScore` composite. Both are required outputs of this phase.

Read **`.github/skills/scoring-engine.md`** and **`.github/skills/forward-momentum.md`** before writing any code.

### 2.1 — New `ScoringCurves`
- `Rsi(double rsi)` — peaks 40–65, penalty >75 and <30
- `FcfMargin(double margin)` — positive slope; 15%+ = excellent
- `EarningsQuality(double ocfNiRatio)` — peaks 1.1–1.3; < 0.7 = danger
- `GrossMargin(double margin)` — sector-agnostic curve, peaks 40–70%
- `CurrentRatio(double ratio)` — peaks 1.5–2.5
- `InstitutionalOwnership(double pct)` — peaks 40–70% (O'Neil sweet spot)
- `RevenueCagr(double cagr)` — same family as existing `RevenueGrowth`
- `Piotroski(int fScore)` — linear 0/9 → 0.0/1.0
- `InvestorFlowAcceleration(double accel)` — forward momentum leaf 6
- `ScoreVelocity(double slope)` — forward momentum leaf 5 (null until Phase 3)

### 2.2 — `EdgarMetricsService`
- Reads `EdgarFundamental` rows for a stock
- Computes: `GrossMarginLatest`, `NetMarginLatest`, `FcfMarginLatest`, `RoeTtm`,
  `RevenueCagr5Y`, `EpsCagr5Y`, `DebtTrend`, `OcfNiRatio`, `FcfMarginSlope8Q`, `PiotroskiScore`
- Returns `EdgarMetrics` record (immutable, no EF entities in analysis layer)

### 2.3 — 4 Pillars
Build `ComputeMomentumPillar`, `ComputeConvictionPillar`, `ComputeGrowthPillar`, `ComputeQualityPillar`.
Full leaf specification in `scoring-engine.md`.

### 2.4 — 4 Bridges
Build `ComputeSmartMoneyBridge`, `ComputeEstimateEngineBridge`,
`ComputeCompoundingQualityBridge`, `ComputeValueCatalystBridge`.

### 2.5 — Ring aggregation (`OverallRingScore`)
`ComputeOverall` takes all 8 nodes with relative weights (pillar=2.0, bridge=1.25).
`WeightedDimensionScore` re-normalises when nodes are null.

### 2.6 — `ForwardMomentumScore` composite
7 change-signal leaves per `forward-momentum.md`.
Convergence premium when ≥ 4 leaves active.
`ScoreVelocity20D` leaf (leaf 5) returns null until Phase 3 — graceful degradation.

### 2.7 — `ConvictionScore` output
`ConvictionScore = OverallRingScore × 0.40 + ForwardMomentumScore × 0.60`
Replaces the old `ConvictionScore` calculation in `ConvictionPickResult`.
Add `ForwardMomentumScore`, `ForwardMomentumLabel`, `ActiveForwardSignals`, `ConvergencePremiumApplied`
to `ConvictionPickResult`.

### 2.8 — `StockAnalysisOptions` updated
- Replace 9 dimension weights with 8 ring node weights
- Add `UseRingEngine` feature flag (default false during transition)
- Add `ConvictionRingWeight` (0.40) and `ConvictionForwardWeight` (0.60)

### 2.9 — Tests
- One test class per pillar + bridge
- One test class for `ForwardMomentumScore` (7 leaves + convergence premium)
- Golden-record test: known input → known output (regression guard)
- Coverage test: all-null inputs → score is null, not zero
- Sweet-spot test: ring 65 + forward 75 beats ring 85 + forward 40 in ConvictionScore

**Definition of done:** Ring engine + ForwardMomentumScore both produce scores; ConvictionPick
uses `ConvictionScore` blend; `UseRingEngine=true` by default; old engine retained as Legacy; all tests green.

---

## Phase 3 — Score History

**Goal:** Give the engine temporal memory. Required for score velocity (Q1) and thesis tracking (Q2).

Read **`.github/skills/score-history.md`** before writing any code in this phase.

### 3.1 — `StockScoreHistory` entity
- `(StockId, Date)` unique
- Columns: `OverallScore`, `Rank`, `MomentumScore`, `ConvictionScore`, `GrowthScore`, `QualityScore`, `DataCoverage`
- EF configuration + migration

### 3.2 — Daily score snapshot service
- `ScoreHistoryService`: after each full `RecalculateScores` run, upsert today's snapshot for all active stocks
- Triggered by the existing `SyncScoring` command
- No separate sync endpoint needed

### 3.3 — `ScoreVelocity` computation
- `ScoreVelocity` = OLS slope of `OverallScore` over last 20 trading days
- `RankVelocity` = rank today − rank 20 days ago (negative = improving rank)
- Both computed in memory from `StockScoreHistory` rows — no extra DB query

### 3.4 — Extend `ConvictionPickResult`
- Add `ScoreVelocity`, `RankVelocity`, `ScoreAtEntry` (null for new stocks)
- `ConvictionScore` is now `OverallScore × ScoreVelocityModifier` (rising stock gets a bonus)

### 3.5 — `GetScoreHistoryQuery`
- Returns last 90 days of score snapshots for a stock
- Used by frontend to render trend sparkline

**Definition of done:** `StockScoreHistory` table populated daily; velocity visible in API; ConvictionPick uses velocity; tests cover the OLS computation.

---

## Phase 4 — Portfolio Intelligence

**Goal:** Answer Q2. Compare current score to entry score, identify deteriorating positions, find replacements.

Read **`.github/skills/portfolio-intelligence.md`** before writing any code in this phase.

### 4.1 — Enrich `StockTransaction` with entry score
- Add `EntryOverallScore double?` and `EntryRank int?` to the transaction entity
- Populated at insert time by joining to `StockScoreHistory`
- Migration required

### 4.2 — `PortfolioPosition` computed model
- `Symbol`, `EntryScore`, `EntryRank`, `EntryDate`
- `CurrentScore`, `CurrentRank`, `ScoreDelta`, `RankDelta`, `ScoreTrend`
- `ThesisBroken: bool` — composite of configurable thresholds (see `portfolio-intelligence.md`)
- `ExitSignals: IReadOnlyList<string>` — human-readable reasons

### 4.3 — `PortfolioIntelligenceService`
- `GetPositionHealthAsync()`: returns all positions sorted by deterioration severity
- `GetReplacementCandidatesAsync(stockId)`: returns top-5 alternative stocks not in portfolio, with net-benefit score
- `GetPortfolioActionListAsync()`: combines both — positions to exit + paired replacements

### 4.4 — Application commands / queries
- `GetPortfolioHealthQuery` → `IReadOnlyList<PortfolioPosition>`
- `GetReplacementCandidatesQuery(StockId)` → `IReadOnlyList<ReplacementCandidate>`

### 4.5 — API endpoints
- `GET /api/portfolio/health` — all positions with thesis status
- `GET /api/portfolio/health/{symbol}` — single position detail
- `GET /api/portfolio/actions` — prioritised action list

**Definition of done:** Portfolio health endpoint returns thesis-broken flags with readable reasons; replacement candidates ranked by net benefit; tests cover threshold combinations.

---

## Phase 5 — ML Integration

**Goal:** Let the data teach the engine which signals actually predict forward returns.

Read **`.github/skills/ml-dotnet.md`** before writing any code in this phase.

### 5.1 — Prerequisites check
- Minimum 12 months of `StockScoreHistory` must exist before training
- Minimum 500 stocks with continuous price + score history
- Do not start this phase until Phase 3 has been running for ≥ 6 months

### 5.2 — Feature vector
- Inputs: all 8 ring node scores + coverage + velocity + rank + earnings proximity
- EDGAR: 5Y CAGR, FCF margin slope, Piotroski score, earnings quality ratio
- Finviz: RSI, short float, institutional %
- Output label: 60-day forward price return bucket (>10% / 0–10% / negative)

### 5.3 — `MlOutcomeScoreContributor`
- `IScoreContributor` implementation
- Weight starts at 0.10 — low until back-tested
- Graceful null return when model file not present or feature vector incomplete

### 5.4 — Model training pipeline
- Offline batch job (not in the API process)
- Saves `.zip` model file consumed by `PredictionEnginePool`

### 5.5 — Anomaly detection for thesis breakdown (Phase 4 enhancer)
- `IScoreContributor` for anomaly: "is this stock behaving unlike its historical pattern?"
- High anomaly score + falling overall = early thesis-broken signal
- Feeds `PortfolioIntelligenceService.ThesisBroken` as an additional exit signal

**Definition of done:** ML contributor loads cleanly from model file; returns null gracefully when unavailable; weight is configurable; back-test report produced before weight is raised above 0.10.

---

## Phase 6 — Frontend Elevation

**Goal:** Make the answers to Q1 and Q2 immediately visible and actionable.

Read **`.github/skills/angular19.md`** before writing any code in this phase.

### 6.1 — Factor Ring radar visualisation
- Angular Material-compatible radar/spider chart showing 4 pillars
- Bridge node scores shown as connector strength between pillars
- `DataCoverage` shown as opacity/fill of each pillar segment

### 6.2 — Score trend sparkline
- Thin 90-day sparkline on each stock row in the list view
- Uses `GetScoreHistoryQuery` data
- Colour: green slope = rising, red slope = falling, grey = flat

### 6.3 — Conviction Pick panel (Q1)
- Dedicated card on dashboard: "Best buy this month"
- Shows: symbol, score, velocity arrow, investment profile, top 3 reasons
- "Why now?" reasoning bullets from `ConvictionPickResult.Reasons`

### 6.4 — Portfolio Action panel (Q2)
- New tab/section: "Portfolio Actions"
- Lists positions with thesis status: ✅ Intact / ⚠️ Watch / 🔴 Exit signal
- Each exit-signal row shows paired replacement candidate + net benefit estimate
- Score delta and rank delta chips with directional arrows

### 6.5 — Data coverage indicators
- Small coverage badge on each dimension in the detail view
- Grey fill for low coverage; warning tooltip "EDGAR not synced for this stock"
- Encourages user to trigger sync for missing data

**Definition of done:** Q1 answered by Conviction Pick card; Q2 answered by Portfolio Actions panel; coverage visible everywhere; mobile-responsive layout maintained.

---

## Skill File Index

| File | Covers |
|---|---|
| `.github/skills/scoring-engine.md` | Factor Ring full specification + research backing table |
| `.github/skills/forward-momentum.md` | ForwardMomentumScore — 7 change-signal leaves + convergence premium |
| `.github/skills/portfolio-intelligence.md` | Q2 architecture — portfolio layer |
| `.github/skills/score-history.md` | Score history entity + velocity |
| `.github/skills/ml-dotnet.md` | ML.NET integration (existing) |
| `.github/skills/clean-architecture.md` | Layer rules (existing) |
| `.github/skills/mediatr-cqrs.md` | Command/Query patterns (existing) |
| `.github/skills/ef-core.md` | EF patterns (existing) |
| `.github/skills/angular19.md` | Angular patterns (existing) |
| `.github/skills/testing.md` | Test patterns (existing) |

---

## Ground Rules for All Phases

- **Read the relevant skill file before generating code in that area.**
- One migration per phase — never split a migration across commits.
- `UseRingEngine` feature flag gates the new engine during Phase 2 transition.
- `StockScoringEngine` must never import from `BullMonitor.Mine.*` — only `Data.Abstractions`.
- FMP and Yahoo remain as sync sources (price fallback) but contribute zero scoring weight from Phase 1 onwards.
- Every new entity needs: EF configuration class, unique index, migration.
- Every new scoring leaf needs: a `ScoringCurves` entry, a unit test, a weight in `StockAnalysisOptions`.
- Never raise ML weight above 0.10 without a documented back-test result.
