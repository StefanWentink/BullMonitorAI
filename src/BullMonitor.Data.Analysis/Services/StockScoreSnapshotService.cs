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
    public Task SnapshotAsync(CancellationToken cancellationToken) =>
        SnapshotDateAsync(DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);

    public async Task BackfillAsync(
        DateOnly from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var current = from.ToDayOfWeek(DayOfWeek.Monday);
        var total = new List<int>();

        Logger.LogInformation(
            "Score backfill starting: {From} → {To}", from, end);

        while (current <= end)
        {
            var count = await SnapshotDateSinceAsync(current, cancellationToken);
            total.Add(count);

            Logger.LogDebug(
                "Backfill {Date}: {Count} stocks snapshotted", current, count);

            current = current.AddDays(7);
        }

        Logger.LogInformation(
            "Score backfill complete: {Weeks} weeks, {Total} rows upserted",
            total.Count(), total.Sum());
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
                CompounderScore = r.Scores.CompounderScore,
                CatalystScore = r.Scores.CatalystScore,
                MomentumProfileScore = r.Scores.MomentumProfileScore,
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
                CompounderScore = r.Scores.CompounderScore,
                CatalystScore = r.Scores.CatalystScore,
                MomentumProfileScore = r.Scores.MomentumProfileScore,
            })
            .ToList();

        if (snapshots.Count > 0)
            await HistoryRepository.UpsertAsync(snapshots, cancellationToken);

        return snapshots.Count;
    }
}
