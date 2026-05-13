using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Abstractions.Services;

/// <summary>
/// Compacts daily rating snapshots into one record per stock per week, dated Monday.
/// Works for any entity implementing <see cref="IStockDateEntity"/> with a <c>long Id</c>.
/// </summary>
internal sealed class RatingCompactionService<T>(
    IEntityQuery<T> Query,
    IEntityRepositoryService<T> Repository,
    ILogger<RatingCompactionService<T>> Logger)
    : IRatingCompactionService<T>
    where T : class, IStockDateEntity
{
    public async Task<List<DateOnly>> GetNonMondayDatesExcludingCurrentWeek(CancellationToken cancellationToken)
    {
        // This Monday = start of current week (ISO: Monday-based)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var thisMonday = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        if (today.DayOfWeek == DayOfWeek.Sunday)
            thisMonday = thisMonday.AddDays(-7);

        var command = new QueryCommand<T, DateOnly>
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

        // Fetch all records in the week window — project to (Id, StockId, Date)
        var command = new QueryCommand<T, CompactionRecord>
        {
            Projection = x => new CompactionRecord(x.Id, x.StockId, x.Date)
        };
        command.AddCondition(x => x.Date >= weekMonday && x.Date < nextMonday);

        var records = await Query.Get(command, cancellationToken);

        return records
            .GroupBy(r => r.StockId)
            .Where(g => g.Any(r => r.Date != weekMonday)) // only groups with non-Monday dates
            .Select(g => new CompactionCandidate(
                g.Key,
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
                // A Monday record exists — keep it, delete all others
                keepId = mondayRecord.Id;
            }
            else
            {
                // No Monday record — move the earliest to Monday, delete the rest
                var earliest = candidate.Records[0];
                keepId = earliest.Id;

                // Load and update the entity's date to Monday
                var updateCommand = new QueryCommand<T>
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

            // Delete all records except the keeper
            var toDeleteIds = candidate.Records
                .Where(r => r.Id != keepId)
                .Select(r => r.Id)
                .ToList();

            if (toDeleteIds.Count > 0)
            {
                var deleteCommand = new QueryCommand<T>
                {
                    Projection = x => x
                };
                // Load entities by IDs — EF needs tracked entities for Remove
                // Process in batches to avoid overly long IN clauses
                var toDeleteIdSet = toDeleteIds.ToHashSet();
                deleteCommand.AddCondition(x => toDeleteIdSet.Contains(x.Id));

                var entitiesToDelete = await Query.Get(deleteCommand, cancellationToken);
                if (entitiesToDelete.Count > 0)
                {
                    await Repository.Delete(entitiesToDelete, cancellationToken);
                    totalDeleted += entitiesToDelete.Count;
                }
            }
        }

        Logger.LogInformation(
            "Compacted {EntityType} for week {Monday}: {Stocks} stocks, {Deleted} records deleted",
            typeof(T).Name, weekMonday, candidates.Count, totalDeleted);

        return totalDeleted;
    }

    /// <summary>Lightweight projection record for compaction queries.</summary>
    private record CompactionRecord(long Id, int StockId, DateOnly Date);
}
