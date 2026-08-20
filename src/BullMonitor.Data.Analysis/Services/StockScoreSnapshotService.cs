using System.Text.Json;
using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Persists daily score snapshots to <c>StockScoreHistory</c>.
/// <list type="bullet">
///   <item><see cref="SnapshotAsync"/> — today's live scores (call once per day).</item>
///   <item><see cref="BackfillAsync"/> — recompute a date range using historical provider data.
///     Run after every scoring-algorithm change to keep velocity baselines accurate.</item>
/// </list>
/// </summary>
internal sealed class StockScoreSnapshotService(
    IStockAnalysisService AnalysisService,
    IStockScoreHistoryRepository HistoryRepository,
    IStockScoreHistoryQueryService HistoryQueryService,
    IDistributedCache Cache,
    ILogger<StockScoreSnapshotService> Logger)
    : IStockScoreSnapshotService
{
    public async Task SnapshotAsync(CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null)
    {
        progress?.Report((0, 1));
        // Always overwrite: SnapshotAsync is an explicit request for a fresh today-snapshot.
        // overwrite:false was silently skipping stocks that scored null on a prior partial run
        // (e.g. when a provider sync was still in progress) — they would never get a row.
        await SnapshotDateAsync(DateOnly.FromDateTime(DateTime.UtcNow), overwrite: true, cancellationToken);
        progress?.Report((1, 1));
    }

    public async Task BackfillAsync(
        DateOnly from,
        DateOnly? to,
        CancellationToken cancellationToken,
        bool overwrite = false,
        IProgress<(int Completed, int Total)>? progress = null)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var current = from.ToDayOfWeek(DayOfWeek.Monday);
        var rows = new List<int>();

        // Pre-compute total weeks so we can report accurate progress
        var totalWeeks = 0;
        var counter = current;
        while (counter <= end) { totalWeeks++; counter = counter.AddDays(7); }

        progress?.Report((0, totalWeeks));

        Logger.LogInformation(
            "Score backfill starting: {From} → {To} ({Weeks} weeks, overwrite={Overwrite})",
            from, end, totalWeeks, overwrite);

        var completed = 0;

        while (current <= end)
        {
            var count = await SnapshotDateAsync(current, overwrite, cancellationToken);
            rows.Add(count);
            completed++;
            progress?.Report((completed, totalWeeks));

            Logger.LogDebug(
                "Backfill {Date}: {Count} stocks {Action}", current, count,
                overwrite ? "upserted" : "inserted (new only)");

            current = current.AddDays(7);
        }

        // Always score "today" as the latest snapshot — this ensures the dashboard
        // reads fresh scores even if there's a stale mid-week snapshot from a prior run.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (today > from.ToDayOfWeek(DayOfWeek.Monday))
        {
            // Score today (overwrite any existing stale snapshot for this date)
            var todayCount = await SnapshotDateAsync(today, overwrite: true, cancellationToken);
            rows.Add(todayCount);
            completed++;
            progress?.Report((completed, totalWeeks + 1));
            Logger.LogDebug("Backfill latest (today) {Date}: {Count} stocks", today, todayCount);
        }

        // Always ensure the most recent snapshot date is recalculated with fresh data.
        // This handles the case where a mid-week snapshot exists but wasn't touched by
        // the Monday-based iteration above (e.g., Friday snapshot from a prior sync run).
        var today2 = DateOnly.FromDateTime(DateTime.UtcNow);
        var lastMondayFinal = today2.ToDayOfWeek(DayOfWeek.Monday);
        if (today2 != lastMondayFinal && today2 > end)
        {
            // end was in the past but today is after it — score today too
            var todayCount = await SnapshotDateAsync(today2, overwrite: true, cancellationToken);
            rows.Add(todayCount);
            Logger.LogDebug("Backfill catch-up today {Date}: {Count} stocks", today2, todayCount);
        }

        Logger.LogInformation(
            "Score backfill complete: {Weeks} weeks, {Total} rows {Action}",
            rows.Count, rows.Sum(), overwrite ? "upserted" : "inserted (new only)");
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Scores all active stocks as-of <paramref name="date"/> using current live data,
    /// and persists to history. Insert-only unless <paramref name="overwrite"/> is true.
    /// <para>
    /// Phase 3: Computes velocity slopes from prior snapshots using business-week-aligned windows per pillar:
    /// Foundation (93d ≈ 1 quarter), Trajectory (28d ≈ 4 weeks), Timing (7d ≈ 1 week), Environment (14d ≈ 2 weeks).
    /// </para>
    /// </summary>
    private async Task<int> SnapshotDateAsync(DateOnly date, bool overwrite, CancellationToken cancellationToken)
    {
        // Evict any stale cached ranked-stocks for this date so we always recompute fresh scores.
        // Without this, a previous run with missing data (e.g., before EDGAR import) would
        // persist its stale results indefinitely via the Redis cache.
        var cacheKey = $"ranked-stocks:{date:yyyy-MM-dd}";
        var fastCacheKey = $"ranked-stocks-fast:{date:yyyy-MM-dd}";
        await Cache.RemoveAsync(cacheKey, cancellationToken);
        await Cache.RemoveAsync(fastCacheKey, cancellationToken);

        // Use the full-universe path (not GetRankedStocks) — the latter takes a
        // dashboard-optimized fast path (top-N subset from score history) once
        // history exists, which produced incomplete snapshots (~100 stocks/week).
        var ranked = await AnalysisService.GetFullRankedStocks(date, cancellationToken);

        // Fetch historical snapshots for velocity computation (Phase 3)
        // Use Foundation's 60-day window (longest) — contains all shorter windows
        var velocityWindow = await HistoryQueryService.GetWindowForVelocityAsync(date, lookbackDays: 93, cancellationToken);

        var nullScoreStocks = ranked
            .Where(r => !r.Scores.EffectiveScore.HasValue)
            .ToList();

        if (nullScoreStocks.Count > 0)
            Logger.LogWarning(
                "SnapshotDate {Date}: {Count} stocks had null EffectiveScore and will be EXCLUDED from history — " +
                "check provider sync completeness. StockIds: {Ids}",
                date, nullScoreStocks.Count,
                string.Join(", ", nullScoreStocks.Select(r => r.StockId).Take(20)));

        var snapshots = ranked
            .Where(r => r.Scores.EffectiveScore.HasValue)
            .Select(r =>
            {
                // Compute velocities from prior snapshots
                var (foundationVel, currentSignalVel, signalMomentumVel, relativePositioningVel) = ComputeVelocitiesForStock(r.StockId, date, velocityWindow);

                return new StockScoreHistory
                {
                    StockId = r.StockId,
                    SnapshotDate = date,

                    // V2 pillar scores
                    FoundationScore = r.Scores.FourPillar?.FoundationScore,
                    CurrentSignalScore = r.Scores.FourPillar?.CurrentSignalScore,
                    SignalMomentumScore = r.Scores.FourPillar?.SignalMomentumScore,
                    RelativePositioningScore = r.Scores.FourPillar?.RelativePositioningScore,
                    FinalScore = r.Scores.FourPillar?.ConvictionScore,

                    // Per-pillar breakdown as JSON dimension trees
                    FoundationBreakdown = SerializeDimension(r.Scores.FourPillar?.Pillars.ElementAtOrDefault(0)),
                    CurrentSignalBreakdown = SerializeDimension(r.Scores.FourPillar?.Pillars.ElementAtOrDefault(1)),
                    SignalMomentumBreakdown = SerializeDimension(r.Scores.FourPillar?.Pillars.ElementAtOrDefault(2)),
                    RelativePositioningBreakdown = SerializeDimension(r.Scores.FourPillar?.Pillars.ElementAtOrDefault(3)),

                    // Velocities
                    FoundationVelocity = foundationVel,
                    CurrentSignalVelocity = currentSignalVel,
                    SignalMomentumVelocity = signalMomentumVel,
                    RelativePositioningVelocity = relativePositioningVel,
                };
            })
            .ToList();

        if (snapshots.Count == 0) return 0;

        if (overwrite)
        {
            await HistoryRepository.UpsertAsync(snapshots, cancellationToken);
            return snapshots.Count;
        }

        return await HistoryRepository.InsertNewAsync(snapshots, cancellationToken);
    }

    /// <summary>
    /// Computes velocity slopes for a single stock from its historical snapshots.
    /// Uses different lookback windows per pillar as specified in four-pillar design.
    /// </summary>
    private static (double? Foundation, double? CurrentSignal, double? SignalMomentum, double? RelativePositioning)
        ComputeVelocitiesForStock(
            int stockId,
            DateOnly targetDate,
            Dictionary<int, List<StockScoreHistory>> velocityWindow)
    {
        if (!velocityWindow.TryGetValue(stockId, out var history) || history.Count == 0)
            return (null, null, null, null);

        var foundation93d = history;
        var currentSignal28d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-28)).ToList();
        var signalMomentum21d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-21)).ToList();
        var relativePositioning28d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-28)).ToList();

        var foundationVel = VelocityComputer.ComputeVelocities(foundation93d).Foundation;
        var currentSignalVel = VelocityComputer.ComputeVelocities(currentSignal28d).CurrentSignal;
        var signalMomentumVel = VelocityComputer.ComputeVelocities(signalMomentum21d).SignalMomentum;
        var relativePositioningVel = VelocityComputer.ComputeVelocities(relativePositioning28d).RelativePositioning;

        return (foundationVel, currentSignalVel, signalMomentumVel, relativePositioningVel);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Serializes a single pillar dimension tree into a compact JSON string.
    /// Returns null when the dimension is not available.
    /// </summary>
    private static string? SerializeDimension(ScoreDimension? dimension)
        => dimension is null ? null : JsonSerializer.Serialize(dimension, JsonOptions);
}
