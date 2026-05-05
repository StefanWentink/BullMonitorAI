---
name: portfolio-intelligence
description: >-
  Portfolio layer — PortfolioPosition, thesis thresholds, replacement candidates
---

# Portfolio Intelligence — Specification

## When to read this file
Read before any work on:
- `PortfolioIntelligenceService`
- `PortfolioPosition` / `PortfolioAction` models
- Portfolio health API endpoints
- Portfolio action panel (frontend)

---

## Purpose

Answer **Q2**: "I own these positions. Which should I sell today, and what should I replace it with?"

The scoring engine tells you how good a stock is **right now**.
Portfolio Intelligence answers: **"has the reason I bought it changed?"**

---

## Core concept: thesis integrity

A position's thesis is "intact" when the signals that justified the purchase
are still present and have not materially deteriorated.

A thesis is "broken" when a combination of threshold triggers fires.
No single signal breaks a thesis — it takes a configurable combination.

---

## `PortfolioPosition` model

```csharp
// BullMonitor.Data.Abstractions/Models/PortfolioPosition.cs
public record PortfolioPosition
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }

    // ── Entry context ────────────────────────────────────────────────────────
    public DateOnly EntryDate { get; init; }
    public decimal EntryPrice { get; init; }
    public double? EntryOverallScore { get; init; }   // from StockTransaction.EntryOverallScore
    public int? EntryRank { get; init; }

    // ── Current state ────────────────────────────────────────────────────────
    public double? CurrentScore { get; init; }
    public int? CurrentRank { get; init; }
    public double DataCoverage { get; init; }

    // ── Deltas ───────────────────────────────────────────────────────────────
    public double? ScoreDelta { get; init; }           // CurrentScore - EntryScore
    public int? RankDelta { get; init; }               // CurrentRank - EntryRank (+ = worsened)
    public double? ScoreTrend { get; init; }           // OLS slope last 20 days
    public string ScoreMomentum { get; init; } = "";   // "Rising" / "Stable" / "Falling"

    // ── Pillar breakdown ─────────────────────────────────────────────────────
    public double? MomentumScore { get; init; }
    public double? ConvictionScore { get; init; }
    public double? GrowthScore { get; init; }
    public double? QualityScore { get; init; }

    // ── Thesis status ────────────────────────────────────────────────────────
    public ThesisStatus ThesisStatus { get; init; }    // Intact / Watch / Exit
    public IReadOnlyList<string> ExitSignals { get; init; } = [];
    public IReadOnlyList<string> WatchSignals { get; init; } = [];

    // ── Replacement ──────────────────────────────────────────────────────────
    /// <summary>Top replacement candidate when ThesisStatus == Exit. Null otherwise.</summary>
    public ReplacementCandidate? TopReplacement { get; init; }
}

public enum ThesisStatus { Intact, Watch, Exit }
```

---

## `ReplacementCandidate` model

```csharp
public record ReplacementCandidate
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }

    public double CurrentScore { get; init; }
    public int? CurrentRank { get; init; }
    public string ScoreMomentum { get; init; } = "";
    public string InvestmentProfile { get; init; } = "";

    /// <summary>CurrentScore minus the exited position's CurrentScore.</summary>
    public double ScoreImprovement { get; init; }

    /// <summary>
    /// Net benefit after applying transaction cost penalty.
    /// Positive = genuinely better after costs. Negative = not worth switching.
    /// </summary>
    public double NetBenefit { get; init; }

    /// <summary>Top 3 reasons this stock is recommended as a replacement.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}
```

---

## Thesis threshold configuration

All thresholds are configurable in `StockAnalysisOptions` (or a new `PortfolioOptions`):

```csharp
// Exit thresholds (any 2 of these = Exit)
public double ExitScoreDeltaThreshold { get; set; } = -15.0;     // score fell 15+ pts from entry
public int ExitRankDeltaThreshold { get; set; } = 60;             // rank worsened by 60+
public int ExitZacksRankThreshold { get; set; } = 4;              // Zacks rank moved to 4 or 5
public double ExitMomentumBreakThreshold { get; set; } = 40.0;   // momentum pillar < 40
public double ExitConvictionBreakThreshold { get; set; } = 35.0; // conviction pillar < 35

// Watch thresholds (any 1 of these = Watch)
public double WatchScoreDeltaThreshold { get; set; } = -8.0;
public int WatchRankDeltaThreshold { get; set; } = 30;
public double WatchScoreTrendThreshold { get; set; } = -0.3;     // falling > 0.3 pts/day
```

Exit signal labels (for display):
- `"Score fell {delta:F1} points since entry"` 
- `"Rank worsened from #{entryRank} to #{currentRank}"`
- `"Zacks estimate revisions turned negative (Rank {rank})"`
- `"Momentum pillar broken: {score:F0}/100"`
- `"Conviction pillar broken: {score:F0}/100"`
- `"EDGAR: FCF margin declining 3 consecutive quarters"`
- `"Score trending down for {N} consecutive days"`

---

## `PortfolioIntelligenceService`

```
BullMonitor.Services.Stock → PortfolioIntelligenceService
```

### Core method signature

```csharp
public interface IPortfolioIntelligenceService
{
    /// <summary>All current positions with thesis status, sorted by deterioration severity.</summary>
    Task<IReadOnlyList<PortfolioPosition>> GetPositionHealthAsync(
        int userId, CancellationToken ct);

    /// <summary>
    /// Top-N replacement candidates for a specific position being considered for exit.
    /// Candidates: active stocks not in portfolio, score >= threshold, score trending up.
    /// </summary>
    Task<IReadOnlyList<ReplacementCandidate>> GetReplacementCandidatesAsync(
        int stockId, int userId, int count, CancellationToken ct);

    /// <summary>
    /// Combined action list: positions with Exit or Watch status + paired replacement for each Exit.
    /// Ordered by urgency (Exit before Watch, then by severity within each group).
    /// </summary>
    Task<IReadOnlyList<PortfolioAction>> GetPortfolioActionsAsync(
        int userId, CancellationToken ct);
}
```

### Replacement candidate filtering rules

1. Not currently held in the portfolio
2. `CurrentScore >= exitedPosition.CurrentScore + 8.0` (meaningfully better)
3. `ScoreMomentum` is "Rising" or "Stable" (not also falling)
4. `DataCoverage >= 50%` (don't recommend a stock with mostly missing data)
5. Not within 5 trading days of earnings (earnings risk window)
6. Sorted by `NetBenefit = ScoreImprovement - TransactionCostPenalty`

`TransactionCostPenalty` default = 3.0 score points (configurable).
Represents the friction of selling one position and buying another.
Prevents recommending marginal switches that don't justify the cost.

---

## `PortfolioAction` model

```csharp
public record PortfolioAction
{
    public required PortfolioPosition Position { get; init; }
    public required ReplacementCandidate? Replacement { get; init; }  // null for Watch-only
    public required string ActionLabel { get; init; }  // "Consider selling" / "Watch closely"
    public required string PrimaryReason { get; init; }
    public int UrgencyScore { get; init; }  // 0–100; Exit > Watch, severity within
}
```

---

## API endpoints

### `GET /api/portfolio/health`
Returns `IReadOnlyList<PortfolioPosition>` for the authenticated user.
Sorted: Exit first, then Watch, then Intact. Within each group: worst ScoreDelta first.

### `GET /api/portfolio/health/{symbol}`
Single position detail with full pillar breakdown and all exit signals.

### `GET /api/portfolio/actions`
Returns `IReadOnlyList<PortfolioAction>` — the actionable list only (Exit + Watch).
Exit rows include `TopReplacement`. Watch rows have `Replacement = null`.

---

## Frontend: Portfolio Actions panel

### Layout

```
┌─ PORTFOLIO ACTIONS ───────────────────────────────────────┐
│  🔴 MSFT  Score: 71 (entry: 85, −14)  Rank: #89 (was #34) │
│     "Score fell 14 pts" · "Rank worsened by 55"            │
│     → Replace with: NVDA  Score: 88 ↑  Net benefit: +17   │
├────────────────────────────────────────────────────────────┤
│  ⚠️  AAPL  Score: 66 (entry: 74, −8)   Rank: #112 (was #81)│
│     "Score trending down for 12 days"                      │
│     Watch only — no replacement needed yet                 │
├────────────────────────────────────────────────────────────┤
│  ✅  All other positions: thesis intact                    │
└────────────────────────────────────────────────────────────┘
```

### Behaviour rules
- Exit rows show replacement card; clicking replacement opens detail view
- Watch rows show only signals; no replacement shown
- Intact positions collapsed behind "N positions healthy" toggle
- "Why sell?" tooltip on each exit signal chip
- "Why replace with X?" opens ConvictionPick-style reasoning panel for the replacement

---

## Important invariants

- **Cost basis is never shown to portfolio intelligence** — the sell signal is about
  thesis integrity (score change), never about P&L. Whether you're up 30% or down 15%
  is irrelevant to whether the thesis is still intact.
- **Tax considerations are out of scope** — the service makes no tax assumptions.
  The user decides whether to act based on their own tax situation.
- **Position sizing is not computed** — the service recommends what to buy/sell,
  not how much. 500 euros always goes into 1 replacement stock.
- **Replacement is always 1:1** — one sell → one buy. No portfolio rebalancing.

