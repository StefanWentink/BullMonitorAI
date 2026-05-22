using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Abstractions.Services;

/// <summary>
/// Compacts <see cref="TipRanksConsensusSnapshot"/> into one record per stock per series per week.
/// Groups by (StockId, IsTopAnalysts) instead of just StockId because the table stores
/// both "all analysts" and "top analysts" series with the same Date.
/// </summary>
internal sealed class ConsensusSnapshotCompactionService(
    IEntityQuery<TipRanksConsensusSnapshot> Query,
    IEntityRepositoryService<TipRanksConsensusSnapshot> Repository,
    ILogger<ConsensusSnapshotCompactionService> Logger)
    : IRatingCompactionService<TipRanksConsensusSnapshot>
{
    public async Task<List<DateOnly>> GetNonMondayDatesExcludingCurrentWeek(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var thisMonday = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        if (today.DayOfWeek == DayOfWeek.Sunday)
            thisMonday = thisMonday.AddDays(-7);

        var command = new QueryCommand<TipRanksConsensusSnapshot, DateOnly>
        {
            Projection = x => x.Date
        };
        command.AddCondition(x => x.Date < thisMonday);

        var allDates = await Query.Get(command, cancellationToken);

        return allDates
            .Where(d => d.DayOfWeek != DayOfWeek.Monday)
            .Distinct()
            .OrderBy(d => d)
            .ToList();
    }

    public async Task<List<CompactionCandidate>> GetCompactionCandidates(
        DateOnly weekMonday, CancellationToken cancellationToken)
    {
        var nextMonday = weekMonday.AddDays(7);

        var command = new QueryCommand<TipRanksConsensusSnapshot, ConsensusCompactionRecord>
        {
            Projection = x => new ConsensusCompactionRecord(x.Id, x.StockId, x.Date, x.IsTopAnalysts)
        };
        command.AddCondition(x => x.Date >= weekMonday && x.Date < nextMonday);

        var records = await Query.Get(command, cancellationToken);

        // Group by (StockId, IsTopAnalysts) — each series compacts independently
        return records
            .GroupBy(r => (r.StockId, r.IsTopAnalysts))
            .Where(g => g.Any(r => r.Date != weekMonday))
            .Select(g => new CompactionCandidate(
                g.Key.StockId,
                g.OrderBy(r => r.Date)
                 .Select(r => (r.Id, r.Date))
                 .ToList()))
            .ToList();
    }

    public async Task<int> CompactWeek(DateOnly weekMonday, CancellationToken cancellationToken)
    {
        var candidates = await GetCompactionCandidates(weekMonday, cancellationToken);

        if (candidates.Count == 0)
            return 0;

        var totalDeleted = 0;

        foreach (var candidate in candidates)
        {
            var mondayRecord = candidate.Records.FirstOrDefault(r => r.Date == weekMonday);
            long keepId;

            if (mondayRecord != default)
            {
                keepId = mondayRecord.Id;
            }
            else
            {
                var earliest = candidate.Records[0];
                keepId = earliest.Id;

                var updateCommand = new QueryCommand<TipRanksConsensusSnapshot>
                {
                    Projection = x => x
                };
                updateCommand.AddCondition(x => x.Id == earliest.Id);

                var entities = await Query.Get(updateCommand, cancellationToken);
                var entity = entities.FirstOrDefault();

                if (entity is not null)
                {
                    entity.Date = weekMonday;
                    await Repository.Update(entity, cancellationToken);
                }
            }

            var toDeleteIds = candidate.Records
                .Where(r => r.Id != keepId)
                .Select(r => r.Id)
                .ToHashSet();

            if (toDeleteIds.Count > 0)
            {
                var deleteCommand = new QueryCommand<TipRanksConsensusSnapshot>
                {
                    Projection = x => x
                };
                deleteCommand.AddCondition(x => toDeleteIds.Contains(x.Id));

                var entitiesToDelete = await Query.Get(deleteCommand, cancellationToken);
                if (entitiesToDelete.Count > 0)
                {
                    await Repository.Delete(entitiesToDelete, cancellationToken);
                    totalDeleted += entitiesToDelete.Count;
                }
            }
        }

        Logger.LogInformation(
            "Compacted TipRanksConsensusSnapshot for week {Monday}: {Groups} groups, {Deleted} records deleted",
            weekMonday, candidates.Count, totalDeleted);

        return totalDeleted;
    }
}

/// <summary>Projection record for consensus snapshot compaction grouping.</summary>
internal record ConsensusCompactionRecord(long Id, int StockId, DateOnly Date, bool IsTopAnalysts);
