using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Computes <see cref="ScoreVelocity"/> for a batch of stocks from their
/// <c>StockScoreHistory</c> windows.
/// All computation is in-process — no I/O, no DI.
/// </summary>
internal static class ScoreVelocityCalculator
{
    private const int MinDataPoints = 5;

    /// <summary>
    /// Given a flat list of recent history rows (all stocks, ordered by date ascending),
    /// returns one <see cref="ScoreVelocity"/> per stock that has sufficient data.
    /// Stocks with fewer than <c>5</c> rows produce no entry.
    /// </summary>
    internal static Dictionary<int, ScoreVelocity> Compute(IReadOnlyList<StockScoreHistory> window)
    {
        var grouped = window
            .Where(h => h.OverallScore.HasValue)
            .GroupBy(h => h.StockId);

        var result = new Dictionary<int, ScoreVelocity>();

        foreach (var group in grouped)
        {
            var rows = group.OrderBy(h => h.SnapshotDate).ToList();
            if (rows.Count < MinDataPoints) continue;

            var velocity = ComputeOne(rows);
            result[group.Key] = velocity;
        }

        return result;
    }

    /// <summary>
    /// Computes velocity for a single stock from its ordered history rows.
    /// At least <c>5</c> rows with <c>OverallScore</c> are required.
    /// </summary>
    internal static ScoreVelocity ComputeOne(IReadOnlyList<StockScoreHistory> rows)
    {
        // OLS slope: β = (N·Σxy − Σx·Σy) / (N·Σx² − (Σx)²)
        // x = day offset from first row (0-based), y = OverallScore
        var n    = rows.Count;
        var x0   = rows[0].SnapshotDate.DayNumber;
        double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;

        foreach (var row in rows)
        {
            var x = (double)(row.SnapshotDate.DayNumber - x0);
            var y = row.OverallScore!.Value;
            sumX  += x;
            sumY  += y;
            sumXY += x * y;
            sumX2 += x * x;
        }

        var denom = n * sumX2 - sumX * sumX;
        double? slope = denom != 0 ? (n * sumXY - sumX * sumY) / denom : null;

        // ScoreDelta30D — compare oldest to newest score
        var scoreDelta30D = rows.Count >= 2
            ? rows[^1].OverallScore!.Value - rows[0].OverallScore!.Value
            : (double?)null;

        // RankDelta20D — first vs last available rank
        var firstRank = rows.FirstOrDefault(r => r.Rank.HasValue)?.Rank;
        var lastRank  = rows.LastOrDefault(r => r.Rank.HasValue)?.Rank;
        int? rankDelta20D = firstRank.HasValue && lastRank.HasValue
            ? lastRank.Value - firstRank.Value
            : null;

        var momentum = ClassifyMomentum(slope, rankDelta20D);

        return new ScoreVelocity
        {
            ScoreTrend   = slope.HasValue ? Math.Round(slope.Value, 4) : null,
            RankDelta20D = rankDelta20D,
            ScoreDelta30D = scoreDelta30D.HasValue ? Math.Round(scoreDelta30D.Value, 1) : null,
            Momentum     = momentum,
        };
    }

    private static string ClassifyMomentum(double? slope, int? rankDelta20D)
    {
        if (slope is null) return "Insufficient data";

        if (slope > 0.3 && rankDelta20D is < -10) return "Rising";
        if (slope < -0.3 || rankDelta20D is > 20)  return "Falling";
        return "Stable";
    }
}
