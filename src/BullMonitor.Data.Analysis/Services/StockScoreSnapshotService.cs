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
public sealed class StockScoreSnapshotService(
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
    /// </summary>
    private async Task<int> SnapshotDateAsync(DateOnly date, bool overwrite, CancellationToken cancellationToken)
    {
        // Evict any stale cached ranked-stocks for this date so we always recompute fresh scores.
        // Without this, a previous run with missing data (e.g., before EDGAR import) would
        // persist its stale results indefinitely via the Redis cache.
        var cacheKey = $"ranked-stocks:{date:yyyy-MM-dd}";
        await Cache.RemoveAsync(cacheKey, cancellationToken);

        var ranked = await AnalysisService.GetRankedStocks(date, cancellationToken);

        var snapshots = ranked
            .Where(r => r.Scores.OverallScore.HasValue)
            .Select(r => new StockScoreHistory
            {
                StockId = r.StockId,
                SnapshotDate = date,
                OverallScore = r.Scores.OverallScore,
                MomentumScore = r.Scores.MomentumScore,
                FundamentalScore = r.Scores.FundamentalScore,
                GrowthScore = r.Scores.GrowthScore,
                FoundationScore = r.Scores.FoundationScore,
                OpportunityScore = r.Scores.OpportunityScore,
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
}
