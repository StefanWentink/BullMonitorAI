---
name: score-history
description: >-
  StockScoreHistory entity, velocity computation, ConvictionPick extension
---

# Score History — Infrastructure Specification

## When to read this file
Read before any work on:
- `StockScoreHistory` entity or EF configuration
- `ScoreHistoryService` or snapshot queries
- `ScoreVelocity` / `RankVelocity` computation
- Extensions to `ConvictionPickResult`

---

## Purpose

The scoring engine produces a **snapshot** — the quality of a stock right now.
Score History makes that snapshot **temporal** — enabling:

1. **Score velocity** (rising or falling?) → improves Q1 buy decision
2. **Entry score comparison** (has the thesis changed since I bought?) → required for Q2
3. **ML training data** (30+ days of features + outcomes) → required for Phase 5

---

## Entity: `StockScoreHistory`

```csharp
// BullMonitor.Data.Abstractions/Entities/StockScoreHistory.cs
public class StockScoreHistory : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>The trading date this snapshot was taken.</summary>
    public DateOnly Date { get; set; }

    // ── Ring scores (0–100, null = engine not run or no data) ─────────────────

    public double? OverallScore { get; set; }

    // Pillars
    public double? MomentumScore { get; set; }
    public double? ConvictionScore { get; set; }
    public double? GrowthScore { get; set; }
    public double? QualityScore { get; set; }

    // Bridges
    public double? SmartMoneyScore { get; set; }
    public double? EstimateEngineScore { get; set; }
    public double? CompoundingQualityScore { get; set; }
    public double? ValueCatalystScore { get; set; }

    // ── Coverage (0–100%) ─────────────────────────────────────────────────────

    public double DataCoverage { get; set; }

    // ── Cross-sectional rank ──────────────────────────────────────────────────

    /// <summary>
    /// Ordinal rank in the active-stock universe on this date (1 = best).
    /// Null when fewer than 10 stocks were scored that day (startup period).
    /// </summary>
    public int? Rank { get; set; }

    /// <summary>Total number of scored stocks on this date. Used to normalise rank comparisons.</summary>
    public int? UniverseSize { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
```

**Unique index:** `(StockId, Date)` — one snapshot per stock per day.

---

## EF Configuration

```csharp
// BullMonitor.Data.EF/Configurations/StockScoreHistoryConfiguration.cs
builder.HasIndex(x => new { x.StockId, x.Date }).IsUnique();
builder.HasIndex(x => x.Date);          // for universe queries on a specific date
builder.HasIndex(x => x.OverallScore);  // for ranking queries
```

---

## Snapshot service

```
BullMonitor.Services.Stock → ScoreHistoryService
```

- Called at the end of every `RecalculateScores` run (existing Scoring command)
- Does **not** need a separate sync endpoint
- Uses upsert (INSERT OR UPDATE on StockId+Date)

Pseudo-logic:
```
foreach ranked stock:
    upsert StockScoreHistory(stockId, today, overallScore, pillarScores, rank, universeSize)
```

Only runs on trading days. Non-trading day skips gracefully.

---

## Score Velocity

Computed in memory from the last `N` trading days of `StockScoreHistory`.
Not stored — always derived on demand.

```csharp
public record ScoreVelocity
{
    /// <summary>OLS slope of OverallScore over last 20 trading days. Positive = rising.</summary>
    public double? ScoreTrend { get; init; }

    /// <summary>Rank today minus rank 20 days ago. Negative = improving rank.</summary>
    public int? RankDelta20D { get; init; }

    /// <summary>Score today minus score 30 days ago. Signed.</summary>
    public double? ScoreDelta30D { get; init; }

    /// <summary>Momentum classification: Rising / Stable / Falling / Insufficient data.</summary>
    public string Momentum { get; init; } = "Insufficient data";
}
```

Classification thresholds:
- `ScoreTrend > 0.3` per day AND `RankDelta20D < -10` → **Rising**
- `ScoreTrend < -0.3` per day OR `RankDelta20D > +20` → **Falling**
- Otherwise → **Stable**

---

## Entry score tracking

When a `StockTransaction` (buy) is recorded, join to `StockScoreHistory` at the transaction date
to capture `EntryOverallScore` and `EntryRank`.

Migration: add `EntryOverallScore double?` and `EntryRank int?` to `StockTransaction`.

If no history exists for that date (history hasn't been running yet), these remain null.
They are populated on first sync after Phase 3 is deployed.

---

## Queries needed

### `IScoreHistoryQueryService`

```csharp
// BullMonitor.Data.Abstractions/Interfaces/IScoreHistoryQueryService.cs
public interface IScoreHistoryQueryService
{
    /// <summary>Last N trading days of snapshots for a single stock, oldest first.</summary>
    Task<IReadOnlyList<StockScoreHistory>> GetRecentAsync(
        int stockId, int days, CancellationToken ct);

    /// <summary>Snapshot for a specific stock on a specific date (exact match).</summary>
    Task<StockScoreHistory?> GetOnDateAsync(int stockId, DateOnly date, CancellationToken ct);

    /// <summary>
    /// Latest snapshot for every active stock — used by ConvictionPick and
    /// PortfolioIntelligence to hydrate velocity in bulk.
    /// </summary>
    Task<IReadOnlyDictionary<int, StockScoreHistory>> GetLatestAllAsync(CancellationToken ct);
}
```

### `GetScoreHistoryQuery` (Application layer)

MediatR query returning `IReadOnlyList<StockScoreHistory>` for a given symbol + day count.
Used by the frontend sparkline chart (Phase 6).

---

## ConvictionPick extension

Once score history is available, extend `ConvictionPickResult`:

```csharp
// Add to ConvictionPickResult record:
ScoreVelocity? Velocity,          // rising/stable/falling classification + trend
string VelocityLabel,             // "↑ Rising  +8.2 pts / 30d"
```

The `ConvictionScore` itself gains a velocity modifier:
```
EffectiveConvictionScore = OverallScore × (1 + VelocityBonus)
```
Where `VelocityBonus` ∈ [−0.10, +0.10] based on ScoreTrend classification.

Rising stocks get a +10% boost in the conviction ranking.
Falling stocks get a −10% penalty.
This prevents recommending a stock that peaked last month and is declining.

---

## Frontend: sparkline

Uses last 90 days from `GetScoreHistoryQuery`.
Thin line chart (no axes) — just the trend shape.
- Green line: overall score trend rising
- Red line: overall score trend falling
- Grey line: stable / insufficient data

Shown in:
- Stock list row (compact — 60px wide)
- Stock detail header (larger — 200px wide)
- ConvictionPick card (prominent)
- Portfolio health panel per position

