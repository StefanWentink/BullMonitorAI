using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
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
    IDistributedCache Cache,
    ILogger<StockScoreSnapshotService> Logger)
    : IStockScoreSnapshotService
{
    public async Task SnapshotAsync(CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null)
    {
        progress?.Report((0, 1));
        await SnapshotDateAsync(DateOnly.FromDateTime(DateTime.UtcNow), overwrite: false, cancellationToken);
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

        Logger.LogInformation(
            "Score backfill complete: {Weeks} weeks, {Total} rows {Action}",
            rows.Count, rows.Sum(), overwrite ? "upserted" : "inserted (new only)");
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Scores all active stocks as-of <paramref name="date"/> using current live data,
    /// and persists to history. Insert-only unless <paramref name="overwrite"/> is true.
    /// <para>
    /// Phase 3: Computes velocity slopes from prior snapshots using different lookback windows per pillar:
    /// Foundation (60d), Trajectory (20d), Timing (5d), Environment (10d).
    /// </para>
    /// </summary>
    private async Task<int> SnapshotDateAsync(DateOnly date, bool overwrite, CancellationToken cancellationToken)
    {
        // Evict any stale cached ranked-stocks for this date so we always recompute fresh scores.
        // Without this, a previous run with missing data (e.g., before EDGAR import) would
        // persist its stale results indefinitely via the Redis cache.
        var cacheKey = $"ranked-stocks:{date:yyyy-MM-dd}";
        await Cache.RemoveAsync(cacheKey, cancellationToken);

        var ranked = await AnalysisService.GetRankedStocks(date, cancellationToken);

        // Fetch historical snapshots for velocity computation (Phase 3)
        // Use Foundation's 60-day window (longest) — contains all shorter windows
        var velocityWindow = await HistoryRepository.GetWindowForVelocityAsync(date, lookbackDays: 60, cancellationToken);

        var snapshots = ranked
            .Where(r => r.Scores.OverallScore.HasValue)
            .Select(r =>
            {
                // Compute velocities from prior snapshots
                var (foundationVel, trajectoryVel, timingVel, environmentVel) = ComputeVelocitiesForStock(r.StockId, date, velocityWindow);

                return new StockScoreHistory
                {
                    StockId = r.StockId,
                    SnapshotDate = date,

                    // Legacy scores (Phase 1 compatibility — marked obsolete in entity)
                    #pragma warning disable CS0618 // Type or member is obsolete
                    OverallScore = r.Scores.OverallScore,
                    MomentumScore = r.Scores.MomentumScore,
                    FundamentalScore = r.Scores.FundamentalScore,
                    GrowthScore = r.Scores.GrowthScore,
                    FoundationScore = r.Scores.FoundationScore,
                    OpportunityScore = r.Scores.OpportunityScore,
                    #pragma warning restore CS0618

                    // Four-pillar architecture (Phase 2+)
                    FourPillarFoundationScore = r.Scores.FourPillar?.FoundationScore,
                    TrajectoryScore = r.Scores.FourPillar?.TrajectoryScore,
                    TimingScore = r.Scores.FourPillar?.TimingScore,
                    EnvironmentScore = r.Scores.FourPillar?.EnvironmentScore,
                    ConvictionScore = r.Scores.FourPillar?.ConvictionScore,

                    // Foundation sub-pillars
                    ProfitabilityScore = r.Scores.FourPillar?.ProfitabilityScore,
                    FinancialHealthScore = r.Scores.FourPillar?.FinancialHealthScore,
                    CompetitivePositionScore = r.Scores.FourPillar?.CompetitivePositionScore,
                    QuarterlyMomentumScore = r.Scores.FourPillar?.QuarterlyMomentumScore,

                    // Trajectory sub-pillars
                    EstimateRevisionsScore = r.Scores.FourPillar?.EstimateRevisionsScore,
                    EarningsProofScore = r.Scores.FourPillar?.EarningsProofScore,
                    InstitutionalRecognitionScore = r.Scores.FourPillar?.InstitutionalRecognitionScore,
                    SmartMoneyPositioningScore = r.Scores.FourPillar?.SmartMoneyPositioningScore,

                    // Timing sub-pillars
                    FreshCatalystsScore = r.Scores.FourPillar?.FreshCatalystsScore,
                    SentimentShiftScore = r.Scores.FourPillar?.SentimentShiftScore,
                    PriceLagDetectionScore = r.Scores.FourPillar?.PriceLagDetectionScore,

                    // Environment sub-pillars
                    TrendHealthScore = r.Scores.FourPillar?.TrendHealthScore,
                    VolumeDynamicsScore = r.Scores.FourPillar?.VolumeDynamicsScore,
                    RiskLevelScore = r.Scores.FourPillar?.RiskLevelScore,

                    // Velocities (Phase 3 — computed from prior snapshots)
                    FoundationVelocity = foundationVel,
                    TrajectoryVelocity = trajectoryVel,
                    TimingVelocity = timingVel,
                    EnvironmentVelocity = environmentVel,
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
    private static (double? Foundation, double? Trajectory, double? Timing, double? Environment)
        ComputeVelocitiesForStock(
            int stockId,
            DateOnly targetDate,
            Dictionary<int, List<StockScoreHistory>> velocityWindow)
    {
        if (!velocityWindow.TryGetValue(stockId, out var history) || history.Count == 0)
            return (null, null, null, null);

        // Filter to appropriate window for each pillar
        var foundation60d = history; // Full 60-day window
        var trajectory20d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-20)).ToList();
        var timing5d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-5)).ToList();
        var environment10d = history.Where(h => h.SnapshotDate >= targetDate.AddDays(-10)).ToList();

        // Compute slopes using VelocityComputer (OLS per pillar)
        var foundationVel = VelocityComputer.ComputeVelocities(foundation60d).Foundation;
        var trajectoryVel = VelocityComputer.ComputeVelocities(trajectory20d).Trajectory;
        var timingVel = VelocityComputer.ComputeVelocities(timing5d).Timing;
        var environmentVel = VelocityComputer.ComputeVelocities(environment10d).Environment;

        return (foundationVel, trajectoryVel, timingVel, environmentVel);
    }
}
