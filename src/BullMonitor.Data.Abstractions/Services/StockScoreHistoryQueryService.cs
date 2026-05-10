using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

/// <summary>
/// Read-only query service for <see cref="StockScoreHistory"/>.
/// Uses <see cref="IEntityQuery{T}"/> — no direct DbContext dependency.
/// </summary>
internal sealed class StockScoreHistoryQueryService(
    IEntityQuery<StockScoreHistory> Query) : IStockScoreHistoryQueryService
{
    /// <summary>Lightweight projection for the ranking query — avoids loading full entities.</summary>
    private record ScoreRankProjection(int StockId, DateOnly SnapshotDate, double? ConvictionScore);

    public async Task<List<int>> GetTopStockIdsAsync(
        int take,
        int skip = 0,
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-maxAgeDays);

        // Fetch lightweight projections for all recent snapshots with a score.
        // With a 7-day window this is typically ~7k stocks × ~1-2 snapshots = manageable.
        var command = new QueryCommand<StockScoreHistory, ScoreRankProjection>
        {
            Projection = h => new ScoreRankProjection(h.StockId, h.SnapshotDate, h.ConvictionScore)
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddCondition(h => h.ConvictionScore != null);

        var projections = await Query.Get(command, cancellationToken);

        // Group by stock, keep latest per stock, rank by ConvictionScore descending.
        return projections
            .GroupBy(p => p.StockId)
            .Select(g => g.OrderByDescending(p => p.SnapshotDate).First())
            .OrderByDescending(p => p.ConvictionScore)
            .Skip(skip)
            .Take(take)
            .Select(p => p.StockId)
            .ToList();
    }

    public async Task<StockScoreHistory?> GetLatestForStockAsync(
        int stockId,
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-maxAgeDays);
        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => h.StockId == stockId);
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddOrder(true, h => h.SnapshotDate);
        return await Query.First(command, cancellationToken);
    }

    public async Task<List<StockScoreHistory>> GetHistoryForStockAsync(
        int stockId,
        int days = 90,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-days);
        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => h.StockId == stockId);
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddOrder(false, h => h.SnapshotDate);
        return await Query.Get(command, cancellationToken);
    }

    public async Task<int> GetScoredStockCountAsync(
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-maxAgeDays);

        // Use the same projection approach to count distinct stocks with scores.
        var command = new QueryCommand<StockScoreHistory, int>
        {
            Projection = h => h.StockId
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddCondition(h => h.ConvictionScore != null);

        var stockIds = await Query.Get(command, cancellationToken);
        return stockIds.Distinct().Count();
    }
}
