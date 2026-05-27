using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Commands;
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
    IEntityQuery<StockScoreHistory> ScoreHistoryQuery,
    IEntityRepositoryService<StockScoreHistory> ScoreHistoryRepository,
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

        // Also compact score history for the previous week + current week (preserving latest)
        var thisMonday = GetMondayOfWeek(today);
        var scoreHistoryDeleted = await CompactScoreHistoryWeek(previousMonday, cancellationToken);
        scoreHistoryDeleted += await CompactScoreHistoryWeek(thisMonday, cancellationToken, isCurrentWeek: true);

        var totalDeleted = tipRanksTask.Result + zacksTask.Result + finvizTask.Result + consensusTask.Result + scoreHistoryDeleted;
        var result = new SnapshotCompactionResult(tipRanksTask.Result, zacksTask.Result, finvizTask.Result, consensusTask.Result, totalDeleted > 0 ? 1 : 0);

        Logger.LogInformation(
            "Compaction complete for {Monday}: TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz}, Consensus={Consensus}, ScoreHistory={ScoreHistory} deleted",
            previousMonday, tipRanksTask.Result, zacksTask.Result, finvizTask.Result, consensusTask.Result, scoreHistoryDeleted);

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
        var scoreHistoryDatesTask = GetScoreHistoryNonMondayDates(cancellationToken);

        await Task.WhenAll(tipRanksDatesTask, zacksDatesTask, finvizDatesTask, consensusDatesTask, scoreHistoryDatesTask);

        // Union all dates → determine the set of Mondays that need processing
        var allMondays = tipRanksDatesTask.Result
            .Concat(zacksDatesTask.Result)
            .Concat(finvizDatesTask.Result)
            .Concat(consensusDatesTask.Result)
            .Concat(scoreHistoryDatesTask.Result)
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

        // Compact score history for all discovered weeks
        var scoreHistoryDeleted = 0;
        var currentWeekMonday = GetMondayOfWeek(DateOnly.FromDateTime(DateTime.UtcNow));
        foreach (var monday in allMondays)
        {
            scoreHistoryDeleted += await CompactScoreHistoryWeek(monday, cancellationToken, isCurrentWeek: monday == currentWeekMonday);
        }

        stopwatch.Stop();

        Logger.LogInformation(
            "Snapshot compaction complete: {Weeks} weeks, TipRanks={TipRanks}, Zacks={Zacks}, Finviz={Finviz}, Consensus={Consensus}, ScoreHistory={ScoreHistory} deleted in {Elapsed}",
            allMondays.Count, totalTipRanks, totalZacks, totalFinviz, totalConsensus, scoreHistoryDeleted, stopwatch.Elapsed);

        return new SnapshotCompactionResult(totalTipRanks, totalZacks, totalFinviz, totalConsensus, allMondays.Count);
    }

    /// <summary>
    /// Compacts StockScoreHistory for a given week: keeps only the Monday snapshot per stock.
    /// If no Monday snapshot exists, renames the earliest to Monday. Deletes the rest.
    /// When <paramref name="isCurrentWeek"/> is true, also preserves the latest (most recent) snapshot.
    /// </summary>
    private async Task<int> CompactScoreHistoryWeek(DateOnly weekMonday, CancellationToken cancellationToken, bool isCurrentWeek = false)
    {
        var nextMonday = weekMonday.AddDays(7);

        // Fetch all score history records in this week
        var command = new QueryCommand<StockScoreHistory, ScoreHistoryCompactionRecord>
        {
            Projection = h => new ScoreHistoryCompactionRecord(h.Id, h.StockId, h.SnapshotDate)
        };
        command.AddCondition(h => h.SnapshotDate >= weekMonday && h.SnapshotDate < nextMonday);

        var records = await ScoreHistoryQuery.Get(command, cancellationToken);

        var totalDeleted = 0;

        foreach (var group in records.GroupBy(r => r.StockId))
        {
            var ordered = group.OrderBy(r => r.SnapshotDate).ToList();
            if (ordered.Count <= 1) continue;

            // Determine which IDs to keep
            var keepIds = new HashSet<long>();

            // Rule 1/2: Keep Monday (or rename earliest to Monday)
            var mondayRecord = ordered.FirstOrDefault(r => r.SnapshotDate == weekMonday);
            if (mondayRecord != default)
            {
                keepIds.Add(mondayRecord.Id);
            }
            else
            {
                // No Monday record — move earliest to Monday date
                var earliest = ordered[0];
                keepIds.Add(earliest.Id);

                var loadCmd = new QueryCommand<StockScoreHistory> { Projection = x => x };
                loadCmd.AddCondition(x => x.Id == earliest.Id);
                var entities = await ScoreHistoryQuery.Get(loadCmd, cancellationToken);
                var entity = entities.FirstOrDefault();
                if (entity is not null)
                {
                    entity.SnapshotDate = weekMonday;
                    await ScoreHistoryRepository.Update(entity, cancellationToken);
                }
            }

            // Rule 3: In current week, also keep the latest snapshot
            if (isCurrentWeek)
            {
                var latest = ordered[^1];
                keepIds.Add(latest.Id);
            }

            // Delete all non-keeper records
            var toDelete = ordered.Where(r => !keepIds.Contains(r.Id)).Select(r => r.Id).ToList();
            if (toDelete.Count > 0)
            {
                var deleteCmd = new QueryCommand<StockScoreHistory> { Projection = x => x };
                deleteCmd.AddCondition(x => toDelete.Contains(x.Id));
                var entitiesToDelete = await ScoreHistoryQuery.Get(deleteCmd, cancellationToken);
                foreach (var e in entitiesToDelete)
                    await ScoreHistoryRepository.Delete(e, cancellationToken);
                totalDeleted += toDelete.Count;
            }
        }

        return totalDeleted;
    }

    private record ScoreHistoryCompactionRecord(long Id, int StockId, DateOnly SnapshotDate);

    private async Task<List<DateOnly>> GetScoreHistoryNonMondayDates(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockScoreHistory, DateOnly>
        {
            Projection = h => h.SnapshotDate
        };

        var allDates = await ScoreHistoryQuery.Get(command, cancellationToken);

        return allDates
            .Where(d => d.DayOfWeek != DayOfWeek.Monday)
            .Distinct()
            .OrderBy(d => d)
            .ToList();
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
