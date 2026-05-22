using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Fast dashboard query — returns pre-computed scores joined with stock metadata.
/// Single SQL round-trip, no object-graph loading, no re-scoring.
/// Replaces the expensive GetAllActiveWithLatestData + ComputeRing path for list views.
/// </summary>
internal sealed class RankedStockSnapshotQuery(
    IFactory<BullMonitorDbContext> DbContextFactory) : IRankedStockSnapshotQuery
{
    public async Task<List<RankedStockSnapshot>> GetRankedSnapshotsAsync(
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-maxAgeDays);

        await using var db = await DbContextFactory.Create(cancellationToken);

        // Server-side: get latest snapshot per stock in one query using window function
        var snapshots = await db.StockScoreHistories
            .Where(h => h.SnapshotDate >= cutoff && h.FinalScore != null)
            .GroupBy(h => h.StockId)
            .Select(g => g.OrderByDescending(h => h.SnapshotDate).First())
            .Join(
                db.Stocks.Where(s => s.IsActive)
                    .Include(s => s.Industry).ThenInclude(i => i.Sector)
                    .Include(s => s.StockMarket),
                h => h.StockId,
                s => s.Id,
                (h, s) => new { History = h, Stock = s })
            .Select(x => new RankedStockSnapshot
            {
                StockId = x.Stock.Id,
                Symbol = x.Stock.Symbol,
                Name = x.Stock.Name,
                Sector = x.Stock.Industry.Sector.Name,
                Industry = x.Stock.Industry.Name,
                Exchange = x.Stock.StockMarket.Code,
                SnapshotDate = x.History.SnapshotDate,
                FoundationScore = x.History.FoundationScore,
                CurrentSignalScore = x.History.CurrentSignalScore,
                SignalMomentumScore = x.History.SignalMomentumScore,
                RelativePositioningScore = x.History.RelativePositioningScore,
                FinalScore = x.History.FinalScore,
                FoundationVelocity = x.History.FoundationVelocity,
                CurrentSignalVelocity = x.History.CurrentSignalVelocity,
                SignalMomentumVelocity = x.History.SignalMomentumVelocity,
                RelativePositioningVelocity = x.History.RelativePositioningVelocity,
            })
            .OrderByDescending(x => x.FinalScore)
            .ToListAsync(cancellationToken);

        // Enrich with latest price/TipRanks/Zacks dates in a second lightweight query
        var stockIds = snapshots.Select(s => s.StockId).ToHashSet();

        var latestPrices = await db.StockPrices
            .Where(p => stockIds.Contains(p.StockId))
            .GroupBy(p => p.StockId)
            .Select(g => new { StockId = g.Key, Date = g.Max(p => p.Date), Close = g.OrderByDescending(p => p.Date).First().Close })
            .ToDictionaryAsync(x => x.StockId, cancellationToken);

        var latestTipRanks = await db.TipRanksRatings
            .Where(t => stockIds.Contains(t.StockId))
            .GroupBy(t => t.StockId)
            .Select(g => new { StockId = g.Key, Date = g.Max(t => t.Date), SmartScore = g.OrderByDescending(t => t.Date).First().SmartScore })
            .ToDictionaryAsync(x => x.StockId, cancellationToken);

        var latestZacks = await db.ZacksSnapshots
            .Where(z => stockIds.Contains(z.StockId))
            .GroupBy(z => z.StockId)
            .Select(g => new { StockId = g.Key, Date = g.Max(z => z.Date), ZacksRank = g.OrderByDescending(z => z.Date).First().ZacksRank })
            .ToDictionaryAsync(x => x.StockId, cancellationToken);

        // Materialize enriched results
        return snapshots.Select(s => s with
        {
            CurrentPrice = latestPrices.TryGetValue(s.StockId, out var price) ? price.Close : null,
            PriceDataDate = latestPrices.TryGetValue(s.StockId, out var priceDate) ? priceDate.Date : null,
            SmartScore = latestTipRanks.TryGetValue(s.StockId, out var tr) ? tr.SmartScore : null,
            TipRanksDataDate = latestTipRanks.TryGetValue(s.StockId, out var trDate) ? trDate.Date : null,
            ZacksRank = latestZacks.TryGetValue(s.StockId, out var zr) ? zr.ZacksRank : null,
            ZacksDataDate = latestZacks.TryGetValue(s.StockId, out var zrDate) ? zrDate.Date : null,
        }).ToList();
    }
}
