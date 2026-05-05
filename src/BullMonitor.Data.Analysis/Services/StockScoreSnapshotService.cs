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
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        while (current <= end)
        {
            // For today (or future dates) use the live interval query — it loads the most
            // recent available provider data within the staleness window.  SnapshotDateSinceAsync
            // would filter z.Date >= today and return nothing for un-synced providers.
            var count = current >= today
                ? await SnapshotDateAsync(current, overwrite, cancellationToken)
                : await SnapshotDateSinceAsync(current, overwrite, cancellationToken);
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

    /// <summary>
    /// Scores all active stocks as-of <paramref name="date"/> using the most recent
    /// provider data available on or before that date, and persists to history.
    /// Insert-only unless <paramref name="overwrite"/> is true.
    /// <para>
    /// Note: this produces reliable scores only when provider snapshots were actually
    /// captured on or before <paramref name="date"/>.  If all provider data was loaded
    /// after the target date the result will mix current analyst data with historical
    /// prices, which is why backfill defaults to insert-only — to prevent overwriting
    /// previously correct live snapshots with temporally mixed data.
    /// </para>
    /// </summary>
    private async Task<int> SnapshotDateSinceAsync(DateOnly date, bool overwrite, CancellationToken cancellationToken)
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

        if (snapshots.Count == 0) return 0;

        if (overwrite)
        {
            await HistoryRepository.UpsertAsync(snapshots, cancellationToken);
            return snapshots.Count;
        }

        return await HistoryRepository.InsertNewAsync(snapshots, cancellationToken);
    }
}
