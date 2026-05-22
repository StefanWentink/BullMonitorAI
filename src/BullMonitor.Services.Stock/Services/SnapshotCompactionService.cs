using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Orchestrates weekly compaction of TipRanksRating, ZacksRating, FinvizSnapshot,
/// and TipRanksConsensusSnapshot tables. Runs tables in parallel for throughput.
/// Delegates the actual query + delete logic to <see cref="IRatingCompactionService{T}"/>.
/// </summary>
internal sealed class SnapshotCompactionService(
    IRatingCompactionService<TipRanksRating> TipRanksCompaction,
    IRatingCompactionService<ZacksRating> ZacksCompaction,
    IRatingCompactionService<FinvizSnapshot> FinvizCompaction,
    IRatingCompactionService<TipRanksConsensusSnapshot> ConsensusCompaction,
    IDateTimeProvider DateTimeProvider,
    ILogger<SnapshotCompactionService> Logger)
    : ISnapshotCompactionService
{
    public async Task<SnapshotCompactionResult> CompactPreviousWeek(CancellationToken cancellationToken)
    {
        var today = DateTimeProvider.Today;
        var previousMonday = GetPreviousMonday(today);

        Logger.LogInformation("Compacting snapshots for previous week: {Monday}", previousMonday);

        // Run all tables in parallel — each uses its own DbContext scope
        var tipRanksTask = TipRanksCompaction.CompactWeek(previousMonday, cancellationToken);
        var zacksTask = ZacksCompaction.CompactWeek(previousMonday, cancellationToken);
        var finvizTask = FinvizCompaction.CompactWeek(previousMonday, cancellationToken);
        var consensusTask = ConsensusCompaction.CompactWeek(previousMonday, cancellationToken);

        await Task.WhenAll(tipRanksTask, zacksTask, finvizTask, consensusTask);

        var totalDeleted = tipRanksTask.Result + zacksTask.Result + finvizTask.Result + consensusTask.Result;
        var result = new SnapshotCompactionResult(tipRanksTask.Result, zacksTask.Result, finvizTask.Result, consensusTask.Result, totalDeleted > 0 ? 1 : 0);

        Logger.LogInformation(
            "Compaction complete for {Monday}: TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz}, Consensus={Consensus} deleted",
            previousMonday, tipRanksTask.Result, zacksTask.Result, finvizTask.Result, consensusTask.Result);

        return result;
    }

    public async Task<SnapshotCompactionResult> CompactAll(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        // Discover all weeks with non-Monday dates from all tables (in parallel)
        var tipRanksDatesTask = TipRanksCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);
        var zacksDatesTask = ZacksCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);
        var finvizDatesTask = FinvizCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);
        var consensusDatesTask = ConsensusCompaction.GetNonMondayDatesExcludingCurrentWeek(cancellationToken);

        await Task.WhenAll(tipRanksDatesTask, zacksDatesTask, finvizDatesTask, consensusDatesTask);

        // Union all dates → determine the set of Mondays that need processing
        var allMondays = tipRanksDatesTask.Result
            .Concat(zacksDatesTask.Result)
            .Concat(finvizDatesTask.Result)
            .Concat(consensusDatesTask.Result)
            .Select(GetMondayOfWeek)
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        if (allMondays.Count == 0)
        {
            Logger.LogInformation("Snapshot compaction: all historical weeks are already compacted");
            return new SnapshotCompactionResult(0, 0, 0, 0, 0);
        }

        Logger.LogInformation(
            "Snapshot compaction: {Weeks} historical weeks to process ({From} → {To})",
            allMondays.Count, allMondays[0], allMondays[^1]);

        var totalTipRanks = 0;
        var totalZacks = 0;
        var totalFinviz = 0;
        var totalConsensus = 0;

        foreach (var monday in allMondays)
        {
            // Run all tables in parallel per week
            var t1 = TipRanksCompaction.CompactWeek(monday, cancellationToken);
            var t2 = ZacksCompaction.CompactWeek(monday, cancellationToken);
            var t3 = FinvizCompaction.CompactWeek(monday, cancellationToken);
            var t4 = ConsensusCompaction.CompactWeek(monday, cancellationToken);

            await Task.WhenAll(t1, t2, t3, t4);

            totalTipRanks += t1.Result;
            totalZacks += t2.Result;
            totalFinviz += t3.Result;
            totalConsensus += t4.Result;
        }

        stopwatch.Stop();

        Logger.LogInformation(
            "Snapshot compaction complete: {Weeks} weeks, TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz}, Consensus={Consensus} deleted in {Elapsed}",
            allMondays.Count, totalTipRanks, totalZacks, totalFinviz, totalConsensus, stopwatch.Elapsed);

        return new SnapshotCompactionResult(totalTipRanks, totalZacks, totalFinviz, totalConsensus, allMondays.Count);
    }

    private static DateOnly GetPreviousMonday(DateOnly today)
    {
        var thisMonday = GetMondayOfWeek(today);
        return thisMonday.AddDays(-7);
    }

    private static DateOnly GetMondayOfWeek(DateOnly date)
    {
        var dayOfWeek = date.DayOfWeek;
        var offset = dayOfWeek == DayOfWeek.Sunday ? -6 : -(int)dayOfWeek + (int)DayOfWeek.Monday;
        return date.AddDays(offset);
    }
}
