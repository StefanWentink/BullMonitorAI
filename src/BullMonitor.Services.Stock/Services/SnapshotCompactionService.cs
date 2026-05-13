using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Orchestrates weekly compaction of TipRanksRating, ZacksRating, and FinvizSnapshot tables.
/// Delegates the actual query + delete logic to <see cref="IRatingCompactionService{T}"/>.
/// </summary>
internal sealed class SnapshotCompactionService(
    IRatingCompactionService<TipRanksRating> TipRanksCompaction,
    IRatingCompactionService<ZacksRating> ZacksCompaction,
    IRatingCompactionService<FinvizSnapshot> FinvizCompaction,
    IDateTimeProvider DateTimeProvider,
    ILogger<SnapshotCompactionService> Logger)
    : ISnapshotCompactionService
{
    public async Task<SnapshotCompactionResult> CompactPreviousWeek(CancellationToken cancellationToken)
    {
        var today = DateTimeProvider.Today;
        var previousMonday = GetPreviousMonday(today);

        Logger.LogInformation("Compacting snapshots for previous week: {Monday}", previousMonday);

        var tipRanksDeleted = await TipRanksCompaction.CompactWeek(previousMonday, cancellationToken);
        var zacksDeleted = await ZacksCompaction.CompactWeek(previousMonday, cancellationToken);
        var finvizDeleted = await FinvizCompaction.CompactWeek(previousMonday, cancellationToken);

        var totalDeleted = tipRanksDeleted + zacksDeleted + finvizDeleted;
        var result = new SnapshotCompactionResult(tipRanksDeleted, zacksDeleted, finvizDeleted, totalDeleted > 0 ? 1 : 0);

        Logger.LogInformation(
            "Compaction complete for {Monday}: TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz} deleted",
            previousMonday, tipRanksDeleted, zacksDeleted, finvizDeleted);

        return result;
    }

    public async Task<SnapshotCompactionResult> CompactAll(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        // Discover all weeks with non-Monday dates from all tables
        var tipRanksDates = await TipRanksCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);
        var zacksDates = await ZacksCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);
        var finvizDates = await FinvizCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);

        // Union all dates → determine the set of Mondays that need processing
        var allMondays = tipRanksDates
            .Concat(zacksDates)
            .Concat(finvizDates)
            .Select(GetMondayOfWeek)
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        if (allMondays.Count == 0)
        {
            Logger.LogInformation("Snapshot compaction: all historical weeks are already compacted");
            return new SnapshotCompactionResult(0, 0, 0, 0);
        }

        Logger.LogInformation(
            "Snapshot compaction: {Weeks} historical weeks to process ({From} → {To})",
            allMondays.Count, allMondays[0], allMondays[^1]);

        var totalTipRanks = 0;
        var totalZacks = 0;
        var totalFinviz = 0;

        foreach (var monday in allMondays)
        {
            totalTipRanks += await TipRanksCompaction.CompactWeek(monday, cancellationToken);
            totalZacks += await ZacksCompaction.CompactWeek(monday, cancellationToken);
            totalFinviz += await FinvizCompaction.CompactWeek(monday, cancellationToken);
        }

        stopwatch.Stop();

        Logger.LogInformation(
            "Snapshot compaction complete: {Weeks} weeks, TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz} deleted in {Elapsed}",
            allMondays.Count, totalTipRanks, totalZacks, totalFinviz, stopwatch.Elapsed);

        return new SnapshotCompactionResult(totalTipRanks, totalZacks, totalFinviz, allMondays.Count);
    }

    /// <summary>
    /// Returns the Monday of the previous week (relative to <paramref name="today"/>).
    /// </summary>
    private static DateOnly GetPreviousMonday(DateOnly today)
    {
        var thisMonday = GetMondayOfWeek(today);
        return thisMonday.AddDays(-7);
    }

    /// <summary>
    /// Returns the Monday of the ISO week containing <paramref name="date"/>.
    /// ISO 8601: Monday is day 1 of the week.
    /// </summary>
    private static DateOnly GetMondayOfWeek(DateOnly date)
    {
        var dayOfWeek = date.DayOfWeek;
        var offset = dayOfWeek == DayOfWeek.Sunday ? -6 : -(int)dayOfWeek + (int)DayOfWeek.Monday;
        return date.AddDays(offset);
    }
}
