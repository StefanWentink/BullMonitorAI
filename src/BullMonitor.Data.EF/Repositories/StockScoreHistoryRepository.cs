using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IStockScoreHistoryRepository"/>.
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

        // Delete-then-insert is the simplest idempotent upsert on SQL Server
        // without requiring MERGE.  The ExecuteDeleteAsync issues a single
        // DELETE WHERE IN (...) — no row-by-row round-trips.
        var snapshotDate = snapshots[0].SnapshotDate;
        var stockIds     = snapshots.Select(s => s.StockId).ToList();

        await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate == snapshotDate && stockIds.Contains(h.StockId))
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

        // Load the StockIds that already have a row for this date in one round-trip.
        var existingIds = await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate == snapshotDate && stockIds.Contains(h.StockId))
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

    public async Task<Dictionary<int, StockScoreHistory>> GetLatestPerStockAsync(
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        // Two-step: fetch (StockId, MaxDate) aggregation, then join to get full rows.
        // EF Core cannot translate GroupBy().First() with ordering, but the join pattern is supported.
        var maxDates = db.Set<StockScoreHistory>()
            .GroupBy(h => h.StockId)
            .Select(g => new { StockId = g.Key, MaxDate = g.Max(h => h.SnapshotDate) });

        var rows = await db.Set<StockScoreHistory>()
            .Join(maxDates,
                h => new { h.StockId, Date = h.SnapshotDate },
                m => new { m.StockId, Date = m.MaxDate },
                (h, _) => h)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(h => h.StockId);
    }

    public async Task<List<StockScoreHistory>> GetForStockAsync(
        int stockId,
        int days,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-days);
        await using var db = await DbContextFactory.Create(cancellationToken);

        return await db.Set<StockScoreHistory>()
            .Where(h => h.StockId == stockId && h.SnapshotDate >= cutoff)
            .OrderBy(h => h.SnapshotDate)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<int, StockScoreHistory>> GetClosestPastPerStockAsync(
        DateOnly latestAllowed,
        int searchWindowDays,
        CancellationToken cancellationToken)
    {
        var earliest = latestAllowed.AddDays(-searchWindowDays);
        await using var db = await DbContextFactory.Create(cancellationToken);

        // For each stock, the most recent snapshot in [earliest, latestAllowed].
        // Two-step: aggregate max date, then join to get full row — EF Core pattern.
        var maxDates = db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate >= earliest && h.SnapshotDate <= latestAllowed)
            .GroupBy(h => h.StockId)
            .Select(g => new { StockId = g.Key, MaxDate = g.Max(h => h.SnapshotDate) });

        var rows = await db.Set<StockScoreHistory>()
            .Join(maxDates,
                h => new { h.StockId, Date = h.SnapshotDate },
                m => new { m.StockId, Date = m.MaxDate },
                (h, _) => h)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(h => h.StockId);
    }

    public async Task<IReadOnlyList<StockScoreHistory>> GetRecentWindowAllAsync(
        int days,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-days);
        await using var db = await DbContextFactory.Create(cancellationToken);

        return await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate >= cutoff)
            .OrderBy(h => h.SnapshotDate)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocityAsync(
        DateOnly targetDate,
        int lookbackDays,
        CancellationToken cancellationToken)
    {
        var earliestDate = targetDate.AddDays(-lookbackDays);

        await using var db = await DbContextFactory.Create(cancellationToken);

        var snapshots = await db.Set<StockScoreHistory>()
            .Where(h => h.SnapshotDate >= earliestDate && h.SnapshotDate < targetDate)
            .OrderBy(h => h.StockId)
            .ThenBy(h => h.SnapshotDate)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return snapshots
            .GroupBy(h => h.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(h => h.SnapshotDate).ToList());
    }
}
