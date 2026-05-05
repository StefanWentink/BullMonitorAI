using BullMonitor.Common.Extensions;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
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
    ILogger<StockScoreSnapshotService> Logger)
    : IStockScoreSnapshotService
{
    public async Task SnapshotAsync(CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null)
    {
        progress?.Report((0, 1));
        await SnapshotDateAsync(DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
        progress?.Report((1, 1));
    }

    public async Task BackfillAsync(
        DateOnly from,
        DateOnly? to,
        CancellationToken cancellationToken,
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
            "Score backfill starting: {From} → {To} ({Weeks} weeks)", from, end, totalWeeks);

        var completed = 0;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        while (current <= end)
        {
            // For today (or future dates) use the live interval query — it loads the most
            // recent available provider data within the staleness window.  SnapshotDateSinceAsync
            // would filter z.Date >= today and return nothing for un-synced providers.
            var count = current >= today
                ? await SnapshotDateAsync(current, cancellationToken)
                : await SnapshotDateSinceAsync(current, cancellationToken);
            rows.Add(count);
            completed++;
            progress?.Report((completed, totalWeeks));

            Logger.LogDebug(
                "Backfill {Date}: {Count} stocks snapshotted", current, count);

            current = current.AddDays(7);
        }

        Logger.LogInformation(
            "Score backfill complete: {Weeks} weeks, {Total} rows upserted",
            rows.Count, rows.Sum());
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Scores all active stocks as-of <paramref name="date"/>, upserts into history,
    /// and returns the number of rows written.
    /// </summary>
    private async Task<int> SnapshotDateAsync(DateOnly date, CancellationToken cancellationToken)
    {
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

        if (snapshots.Count > 0)
            await HistoryRepository.UpsertAsync(snapshots, cancellationToken);

        return snapshots.Count;
    }
    /// <summary>
    /// Scores all active stocks as-of <paramref name="date"/>, upserts into history,
    /// and returns the number of rows written.
    /// </summary>
    private async Task<int> SnapshotDateSinceAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var ranked = await AnalysisService.GetRankedStocksSince(date, cancellationToken);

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

        if (snapshots.Count > 0)
            await HistoryRepository.UpsertAsync(snapshots, cancellationToken);

        return snapshots.Count;
    }
}
