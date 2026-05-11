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

    /// <summary>Lightweight projection for GetLatestPerStockAsync / GetClosestPastPerStockAsync GroupBy queries.</summary>
    private record LatestDateProjection(int StockId, DateOnly MaxDate);

    public async Task<List<int>> GetTopStockIdsAsync(
        int take,
        int skip = 0,
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-maxAgeDays);

        var command = new QueryCommand<StockScoreHistory, ScoreRankProjection>
        {
            Projection = h => new ScoreRankProjection(h.StockId, h.SnapshotDate, h.ConvictionScore)
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddCondition(h => h.ConvictionScore != null);

        var projections = await Query.Get(command, cancellationToken);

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

        var command = new QueryCommand<StockScoreHistory, int>
        {
            Projection = h => h.StockId
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff);
        command.AddCondition(h => h.ConvictionScore != null);

        var stockIds = await Query.Get(command, cancellationToken);
        return stockIds.Distinct().Count();
    }

    public async Task<Dictionary<int, StockScoreHistory>> GetLatestPerStockAsync(
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default)
    {
        // Step 1: GroupBy to find (StockId, MaxDate) pairs via SQL GROUP BY.
        var groupCommand = new GroupedQueryCommand<StockScoreHistory, int, LatestDateProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestDateProjection(g.Key, g.Max(h => h.SnapshotDate))
        };

        if (stockIds is not null)
            groupCommand.AddCondition(h => stockIds.Contains(h.StockId));

        var latestDates = await Query.GetGrouped(groupCommand, cancellationToken);

        if (latestDates.Count == 0) return [];

        // Step 2: Fetch full entities for those (StockId, MaxDate) pairs.
        // Build a date set to constrain the query, then filter in-memory for exact matches.
        var dateSet = latestDates.Select(d => d.MaxDate).ToHashSet();
        var matchedStockIds = latestDates.Select(d => d.StockId).ToList();
        var minDate = dateSet.Min();

        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => matchedStockIds.Contains(h.StockId));
        command.AddCondition(h => h.SnapshotDate >= minDate);

        var candidates = await Query.Get(command, cancellationToken);

        // Build a lookup for fast matching.
        var lookup = latestDates.ToDictionary(d => d.StockId, d => d.MaxDate);

        return candidates
            .Where(h => lookup.TryGetValue(h.StockId, out var maxDate) && h.SnapshotDate == maxDate)
            .ToDictionary(h => h.StockId);
    }

    public async Task<Dictionary<int, StockScoreHistory>> GetClosestPastPerStockAsync(
        DateOnly latestAllowed,
        int searchWindowDays,
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default)
    {
        var earliest = latestAllowed.AddDays(-searchWindowDays);

        // Step 1: GroupBy to find (StockId, MaxDate) within the window via SQL GROUP BY.
        var groupCommand = new GroupedQueryCommand<StockScoreHistory, int, LatestDateProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestDateProjection(g.Key, g.Max(h => h.SnapshotDate))
        };
        groupCommand.AddCondition(h => h.SnapshotDate >= earliest && h.SnapshotDate <= latestAllowed);

        if (stockIds is not null)
            groupCommand.AddCondition(h => stockIds.Contains(h.StockId));

        var latestDates = await Query.GetGrouped(groupCommand, cancellationToken);

        if (latestDates.Count == 0) return [];

        // Step 2: Fetch full entities matching (StockId, MaxDate).
        var matchedStockIds = latestDates.Select(d => d.StockId).ToList();

        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => matchedStockIds.Contains(h.StockId));
        command.AddCondition(h => h.SnapshotDate >= earliest && h.SnapshotDate <= latestAllowed);

        var candidates = await Query.Get(command, cancellationToken);

        var lookup = latestDates.ToDictionary(d => d.StockId, d => d.MaxDate);

        return candidates
            .Where(h => lookup.TryGetValue(h.StockId, out var maxDate) && h.SnapshotDate == maxDate)
            .ToDictionary(h => h.StockId);
    }

    public async Task<IReadOnlyList<StockScoreHistory>> GetRecentWindowAllAsync(
        int days,
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-days);
        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => h.SnapshotDate >= cutoff);

        if (stockIds is not null)
            command.AddCondition(h => stockIds.Contains(h.StockId));

        command.AddOrder(false, h => h.SnapshotDate);
        return await Query.Get(command, cancellationToken);
    }

    public async Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocityAsync(
        DateOnly targetDate,
        int lookbackDays,
        CancellationToken cancellationToken)
    {
        var earliestDate = targetDate.AddDays(-lookbackDays);
        var command = new QueryCommand<StockScoreHistory>();
        command.AddCondition(h => h.SnapshotDate >= earliestDate && h.SnapshotDate < targetDate);
        command.AddOrder(false, h => h.StockId);
        command.AddOrder(false, h => h.SnapshotDate);

        var snapshots = await Query.Get(command, cancellationToken);

        return snapshots
            .GroupBy(h => h.StockId)
            .ToDictionary(g => g.Key, g => g.OrderBy(h => h.SnapshotDate).ToList());
    }
}
