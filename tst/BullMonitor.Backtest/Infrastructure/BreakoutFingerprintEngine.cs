using System.Text.Json;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;
using static BullMonitor.Backtest.Infrastructure.BreakoutDetectionService;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Reverse-engineers the signal state before breakout events.
/// For each breakout, captures which leaves were in the top/bottom decile 1-4 weeks prior,
/// and which leaves changed significantly in the weeks leading up to the event.
/// </summary>
internal sealed class BreakoutFingerprintEngine(IFactory<BullMonitorDbContext> DbContextFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// A single leaf's state at a pre-breakout snapshot.
    /// </summary>
    internal sealed record LeafState(string LeafName, string PillarName, double? Score, double? Delta);

    /// <summary>
    /// Complete pre-breakout fingerprint for one event.
    /// </summary>
    internal sealed record BreakoutFingerprint(
        BreakoutEvent Event,
        DateOnly SnapshotDate,
        int WeeksBeforeEvent,
        IReadOnlyList<LeafState> Leaves);

    /// <summary>
    /// Aggregated result: how often a leaf appears in the top/bottom quintile before breakouts
    /// vs the general population (base rate), plus distributional stats for interpretability.
    /// </summary>
    internal sealed record LeafBreakoutAffinity(
        string LeafName,
        string PillarName,
        /// <summary>% of breakout events where this leaf was in top 20% (level).</summary>
        double TopQuintileRate,
        /// <summary>% of breakout events where this leaf's delta was in top 20%.</summary>
        double TopQuintileDeltaRate,
        /// <summary>Expected base rate if random (should be ~20%).</summary>
        double BaseRate,
        /// <summary>Lift = TopQuintileRate / BaseRate. >1 means over-represented before breakouts.</summary>
        double LevelLift,
        /// <summary>Lift for delta signal.</summary>
        double DeltaLift,
        /// <summary>Number of breakout events with this leaf available (non-null score).</summary>
        int EventCount,
        /// <summary>Total breakout events (including those where this leaf was null).</summary>
        int TotalEvents,
        /// <summary>% of events where this leaf had a non-null score (data availability).</summary>
        double AvailabilityRate,
        /// <summary>Median leaf score across all breakout events (0-100 scale).</summary>
        double? MedianScore,
        /// <summary>Mean leaf score across all breakout events.</summary>
        double? MeanScore,
        /// <summary>25th percentile score.</summary>
        double? P25Score,
        /// <summary>75th percentile score.</summary>
        double? P75Score,
        /// <summary>Median week-over-week delta across breakout events.</summary>
        double? MedianDelta,
        /// <summary>Mean week-over-week delta.</summary>
        double? MeanDelta,
        /// <summary>% of events where delta was positive (signal improving).</summary>
        double? PositiveDeltaRate,
        /// <summary>% of events where score was above 50 (absolute "good" signal).</summary>
        double AboveMedianRate);

    /// <summary>Pre-loaded and indexed snapshot data for reuse across multiple lookback passes.</summary>
    internal sealed record SnapshotCache(Dictionary<int, List<StockScoreHistory>> ByStock);

    private SnapshotCache? _snapshotCache;

    /// <summary>
    /// Loads and caches all score history snapshots covering the needed date range.
    /// Call once before multiple BuildFingerprints calls to avoid redundant DB queries.
    /// </summary>
    internal async Task<SnapshotCache> LoadAndCacheSnapshots(
        DateOnly earliestEventDate,
        DateOnly latestEventDate,
        int maxWeeksBeforeEvent,
        Action<string> output,
        CancellationToken cancellationToken)
    {
        if (_snapshotCache is not null) return _snapshotCache;

        await using var db = await DbContextFactory.Create(cancellationToken);

        var snapshotFrom = earliestEventDate.AddDays(-(maxWeeksBeforeEvent + 2) * 7);
        var snapshotTo = latestEventDate;

        var snapshots = await db.StockScoreHistories
            .AsNoTracking()
            .Where(h => h.SnapshotDate >= snapshotFrom && h.SnapshotDate <= snapshotTo)
            .Where(h => h.FoundationBreakdown != null || h.CurrentSignalBreakdown != null
                     || h.SignalMomentumBreakdown != null || h.RelativePositioningBreakdown != null)
            .ToListAsync(cancellationToken);

        output($"  Loaded {snapshots.Count} score history snapshots (cached for reuse).");

        _snapshotCache = new SnapshotCache(
            snapshots.GroupBy(s => s.StockId)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.SnapshotDate).ToList()));

        return _snapshotCache;
    }

    /// <summary>
    /// Builds fingerprints for all breakout events by looking back N weeks at StockScoreHistory.
    /// Uses cached snapshots if available.
    /// </summary>
    internal async Task<List<BreakoutFingerprint>> BuildFingerprints(
        IReadOnlyList<BreakoutEvent> events,
        int weeksBeforeEvent,
        Action<string> output,
        CancellationToken cancellationToken)
    {
        if (events.Count == 0) return [];

        output($"Building fingerprints for {events.Count} breakout events (looking back {weeksBeforeEvent} week(s))...");

        // Load snapshots if not cached
        var earliestEvent = events.Min(e => e.EventDate);
        var latestEvent = events.Max(e => e.EventDate);
        var cache = await LoadAndCacheSnapshots(earliestEvent, latestEvent, weeksBeforeEvent, output, cancellationToken);
        var snapshotIndex = cache.ByStock;

        var fingerprints = new List<BreakoutFingerprint>();

        foreach (var evt in events)
        {
            var targetDate = evt.EventDate.AddDays(-weeksBeforeEvent * 7);

            if (!snapshotIndex.TryGetValue(evt.StockId, out var stockSnapshots))
                continue;

            // Find closest snapshot to target date (within ±3 days)
            var closest = stockSnapshots
                .Where(s => Math.Abs(s.SnapshotDate.DayNumber - targetDate.DayNumber) <= 3)
                .MinBy(s => Math.Abs(s.SnapshotDate.DayNumber - targetDate.DayNumber));

            if (closest is null) continue;

            // Also find the snapshot 1 week earlier for delta computation
            var priorDate = closest.SnapshotDate.AddDays(-7);
            var prior = stockSnapshots
                .Where(s => Math.Abs(s.SnapshotDate.DayNumber - priorDate.DayNumber) <= 3)
                .MinBy(s => Math.Abs(s.SnapshotDate.DayNumber - priorDate.DayNumber));

            var currentLeaves = ExtractAllLeaves(closest);
            var priorLeaves = prior is not null ? ExtractAllLeaves(prior) : new Dictionary<string, (string Pillar, double? Score)>();

            var leafStates = currentLeaves.Select(kv =>
            {
                var delta = priorLeaves.TryGetValue(kv.Key, out var priorLeaf) && priorLeaf.Score.HasValue && kv.Value.Score.HasValue
                    ? kv.Value.Score.Value - priorLeaf.Score.Value
                    : (double?)null;
                return new LeafState(kv.Key, kv.Value.Pillar, kv.Value.Score, delta);
            }).ToList();

            fingerprints.Add(new BreakoutFingerprint(evt, closest.SnapshotDate, weeksBeforeEvent, leafStates));
        }

        output($"  Matched {fingerprints.Count}/{events.Count} events to pre-breakout snapshots.");
        return fingerprints;
    }

    /// <summary>
    /// Computes cross-sectional affinity: for each breakout event, compares the stock's leaf score
    /// against ALL stocks on the same snapshot date. "Top quintile" means the breakout stock scored
    /// in the top 20% of the entire universe that day — not just vs its own leaves.
    /// </summary>
    internal List<LeafBreakoutAffinity> ComputeAffinities(
        IReadOnlyList<BreakoutFingerprint> fingerprints,
        Action<string> output)
    {
        if (fingerprints.Count == 0) return [];

        // Step 1: Build cross-sectional distributions per (snapshotDate, leafName)
        // We need all stocks' leaf scores on each relevant date to compute percentiles
        output($"  Computing cross-sectional distributions for {fingerprints.Select(f => f.SnapshotDate).Distinct().Count()} snapshot dates...");

        var allDates = fingerprints.Select(f => f.SnapshotDate).Distinct().ToHashSet();

        // Build: date → leaf → sorted scores across all stocks
        var crossSectional = new Dictionary<DateOnly, Dictionary<string, List<double>>>();

        foreach (var (_, stockSnapshots) in _snapshotCache!.ByStock)
        {
            foreach (var snap in stockSnapshots)
            {
                if (!allDates.Contains(snap.SnapshotDate)) continue;

                if (!crossSectional.TryGetValue(snap.SnapshotDate, out var leafMap))
                {
                    leafMap = new Dictionary<string, List<double>>(StringComparer.Ordinal);
                    crossSectional[snap.SnapshotDate] = leafMap;
                }

                var leaves = ExtractAllLeaves(snap);
                foreach (var (leafName, (_, score)) in leaves)
                {
                    if (!score.HasValue) continue;
                    if (!leafMap.TryGetValue(leafName, out var list))
                    {
                        list = [];
                        leafMap[leafName] = list;
                    }
                    list.Add(score.Value);
                }
            }
        }

        // Sort all distributions
        foreach (var leafMap in crossSectional.Values)
            foreach (var list in leafMap.Values)
                list.Sort();

        output($"  Cross-sectional data: {crossSectional.Count} dates, avg {crossSectional.Values.Average(d => d.Count):0} leaves per date.");

        // Step 2: For each fingerprint, determine if each leaf is in top 20% cross-sectionally
        var leafScores = new Dictionary<string, (string Pillar, List<double> Scores, List<double> Deltas, int NullCount, int TopLevel, int TopDelta)>(StringComparer.Ordinal);

        foreach (var fp in fingerprints)
        {
            if (!crossSectional.TryGetValue(fp.SnapshotDate, out var leafMap))
                continue;

            foreach (var leaf in fp.Leaves)
            {
                if (!leafScores.TryGetValue(leaf.LeafName, out var entry))
                    entry = (leaf.PillarName, [], [], 0, 0, 0);

                if (leaf.Score.HasValue)
                {
                    entry.Scores.Add(leaf.Score.Value);

                    // Cross-sectional top quintile check
                    if (leafMap.TryGetValue(leaf.LeafName, out var distribution) && distribution.Count >= 10)
                    {
                        var p80 = distribution[(int)(distribution.Count * 0.80)];
                        if (leaf.Score.Value >= p80)
                            entry = entry with { TopLevel = entry.TopLevel + 1 };
                    }
                }
                else
                {
                    entry = entry with { NullCount = entry.NullCount + 1 };
                }

                if (leaf.Delta.HasValue)
                {
                    entry.Deltas.Add(leaf.Delta.Value);

                    // Cross-sectional delta top quintile (compare delta vs all deltas that day)
                    // We don't have cross-sectional deltas readily, so skip delta lift for now
                    // and report raw delta stats instead
                }

                leafScores[leaf.LeafName] = entry;
            }
        }

        const double baseRate = 0.20;

        var results = leafScores
            .Where(kv => kv.Value.Scores.Count >= 10)
            .Select(kv =>
            {
                var (pillar, scoreList, deltaList, nullCount, topLevel, topDelta) = kv.Value;
                var totalEvents = scoreList.Count + nullCount;
                var eventCount = scoreList.Count;

                var levelRate = (double)topLevel / eventCount;
                var deltaRate = 0.0; // Not computed cross-sectionally (yet)

                scoreList.Sort();
                deltaList.Sort();

                return new LeafBreakoutAffinity(
                    kv.Key,
                    pillar,
                    TopQuintileRate: levelRate,
                    TopQuintileDeltaRate: deltaRate,
                    BaseRate: baseRate,
                    LevelLift: levelRate / baseRate,
                    DeltaLift: 0, // Placeholder — delta lift requires cross-sectional delta distributions
                    EventCount: eventCount,
                    TotalEvents: totalEvents,
                    AvailabilityRate: (double)eventCount / totalEvents,
                    MedianScore: Percentile(scoreList, 0.50),
                    MeanScore: scoreList.Average(),
                    P25Score: Percentile(scoreList, 0.25),
                    P75Score: Percentile(scoreList, 0.75),
                    MedianDelta: deltaList.Count >= 3 ? Percentile(deltaList, 0.50) : null,
                    MeanDelta: deltaList.Count >= 3 ? deltaList.Average() : null,
                    PositiveDeltaRate: deltaList.Count >= 3 ? (double)deltaList.Count(d => d > 0) / deltaList.Count : null,
                    AboveMedianRate: (double)scoreList.Count(s => s > 50) / eventCount);
            })
            .OrderByDescending(a => a.LevelLift)
            .ToList();

        output($"  Computed cross-sectional affinities for {results.Count} leaves across {fingerprints.Count} breakout events.");
        return results;
    }

    private static double? Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0) return null;
        var index = (sorted.Count - 1) * p;
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper) return sorted[lower];
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (index - lower);
    }

    // ── Leaf extraction ──────────────────────────────────────────────────────

    private static Dictionary<string, (string Pillar, double? Score)> ExtractAllLeaves(StockScoreHistory snapshot)
    {
        var result = new Dictionary<string, (string, double?)>(StringComparer.Ordinal);
        ExtractFromJson(snapshot.FoundationBreakdown, "Foundation", result);
        ExtractFromJson(snapshot.CurrentSignalBreakdown, "CurrentSignal", result);
        ExtractFromJson(snapshot.SignalMomentumBreakdown, "SignalMomentum", result);
        ExtractFromJson(snapshot.RelativePositioningBreakdown, "RelativePositioning", result);
        return result;
    }

    private static void ExtractFromJson(string? json, string pillarName, Dictionary<string, (string Pillar, double? Score)> result)
    {
        if (string.IsNullOrWhiteSpace(json)) return;

        ScoreDimension? pillar;
        try { pillar = JsonSerializer.Deserialize<ScoreDimension>(json, JsonOptions); }
        catch { return; }

        if (pillar is null) return;

        foreach (var subPillar in pillar.SubScores)
        {
            foreach (var leaf in subPillar.SubScores)
            {
                if (leaf.Name is not null)
                    result[leaf.Name] = (pillarName, leaf.Score);
            }
        }
    }
}
