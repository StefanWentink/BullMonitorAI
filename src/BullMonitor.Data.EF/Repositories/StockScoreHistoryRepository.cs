using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.EF.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IStockScoreHistoryRepository"/>.
/// Mutation-only — read operations are on <see cref="IStockScoreHistoryQueryService"/>.
/// Uses the factory pattern (one DbContext per operation) so the class is safely Singleton.
/// </summary>
internal sealed class StockScoreHistoryRepository(
    IFactory<BullMonitorDbContext> DbContextFactory)
    : IStockScoreHistoryRepository
{
    public async Task UpsertAsync(
        IReadOnlyList<StockScoreHistory> snapshots,
        CancellationToken cancellationToken)
    {
        if (snapshots.Count == 0) return;

        await using var db = await DbContextFactory.Create(cancellationToken);

        var snapshotDate = snapshots[0].SnapshotDate;
        var stockIds     = snapshots.Select(s => s.StockId).ToList();

        await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate == snapshotDate)
            .Where(stockIds.ConstantContains<StockScoreHistory, int>(h => h.StockId))
            .ExecuteDeleteAsync(cancellationToken);

        await db.Set<StockScoreHistory>().AddRangeAsync(snapshots, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> InsertNewAsync(
        IReadOnlyList<StockScoreHistory> snapshots,
        CancellationToken cancellationToken)
    {
        if (snapshots.Count == 0) return 0;

        await using var db = await DbContextFactory.Create(cancellationToken);

        var snapshotDate = snapshots[0].SnapshotDate;
        var stockIds     = snapshots.Select(s => s.StockId).ToList();

        var existingIds = await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate == snapshotDate)
            .Where(stockIds.ConstantContains<StockScoreHistory, int>(h => h.StockId))
            .Select(h => h.StockId)
            .ToHashSetAsync(cancellationToken);

        var toInsert = snapshots
            .Where(s => !existingIds.Contains(s.StockId))
            .ToList();

        if (toInsert.Count == 0) return 0;

        await db.Set<StockScoreHistory>().AddRangeAsync(toInsert, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return toInsert.Count;
    }
}
