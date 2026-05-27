using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.EF;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Api.Endpoints;

internal static class TrackRecordEndpoints
{
    internal static void MapTrackRecordEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/analysis/track-record");

        group.MapGet("/", GetTrackRecordAsync)
            .WithName("GetTrackRecord")
            .WithSummary("Computes scoring engine track record: correlates historical scores with subsequent 7/14/28-day price returns. Shows average return per score bucket and hit rate for high-conviction picks.");
    }

    private static readonly (int Min, int Max, string Label)[] Buckets =
    [
        (0, 20, "0–20"),
        (20, 40, "20–40"),
        (40, 60, "40–60"),
        (60, 80, "60–80"),
        (80, 100, "80–100"),
    ];

    private static async Task<IResult> GetTrackRecordAsync(
        int? days,
        [FromServices] IFactory<BullMonitorDbContext> dbFactory,
        CancellationToken cancellationToken)
    {
        var lookback = Math.Clamp(days ?? 180, 30, 365);

        await using var db = await dbFactory.Create(cancellationToken);

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-lookback);
        var maxSnapshotDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-28);

        var snapshots = await db.StockScoreHistories
            .AsNoTracking()
            .Where(s => s.FinalScore != null && s.SnapshotDate >= cutoff && s.SnapshotDate <= maxSnapshotDate)
            .Select(s => new { s.StockId, s.SnapshotDate, Score = s.FinalScore!.Value })
            .ToListAsync(cancellationToken);

        if (snapshots.Count == 0)
            return Results.Ok(new TrackRecordResult { TotalObservations = 0, Buckets = [] });

        var stockIds = snapshots.Select(s => s.StockId).Distinct().ToList();
        var prices = await db.StockPrices
            .AsNoTracking()
            .Where(p => stockIds.Contains(p.StockId) && p.Date >= cutoff)
            .Select(p => new { p.StockId, p.Date, p.Close })
            .ToListAsync(cancellationToken);

        var priceLookup = prices
            .GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(p => p.Date, p => p.Close));

        var observations = new List<(double Score, double? Return7d, double? Return14d, double? Return28d)>();

        foreach (var snap in snapshots)
        {
            if (!priceLookup.TryGetValue(snap.StockId, out var priceMap))
                continue;

            var basePrice = FindPrice(priceMap, snap.SnapshotDate, 0);
            if (basePrice is null or 0) continue;

            var price7d = FindPrice(priceMap, snap.SnapshotDate, 7);
            var price14d = FindPrice(priceMap, snap.SnapshotDate, 14);
            var price28d = FindPrice(priceMap, snap.SnapshotDate, 28);

            double? Ret(decimal? fwd) => fwd is not null and not 0 ? (double)((fwd.Value - basePrice.Value) / basePrice.Value * 100) : null;

            observations.Add((snap.Score, Ret(price7d), Ret(price14d), Ret(price28d)));
        }

        if (observations.Count == 0)
            return Results.Ok(new TrackRecordResult { TotalObservations = 0, Buckets = [] });

        var bucketResults = Buckets.Select(b =>
        {
            var items = observations.Where(o => o.Score >= b.Min && (b.Max == 100 ? o.Score <= b.Max : o.Score < b.Max)).ToList();
            if (items.Count == 0)
                return new ScoreBucket { Label = b.Label, MinScore = b.Min, MaxScore = b.Max, Count = 0 };

            var ret14dValid = items.Where(i => i.Return14d.HasValue).ToList();
            return new ScoreBucket
            {
                Label = b.Label,
                MinScore = b.Min,
                MaxScore = b.Max,
                Count = items.Count,
                AvgReturn7d = items.Where(i => i.Return7d.HasValue).Select(i => i.Return7d!.Value).DefaultIfEmpty().Average(),
                AvgReturn14d = ret14dValid.Count > 0 ? ret14dValid.Average(i => i.Return14d!.Value) : null,
                AvgReturn28d = items.Where(i => i.Return28d.HasValue).Select(i => i.Return28d!.Value).DefaultIfEmpty().Average(),
                WinRate14d = ret14dValid.Count > 0 ? (double)ret14dValid.Count(i => i.Return14d!.Value > 0) / ret14dValid.Count * 100 : 0,
            };
        }).ToList();

        var highScoreObs = observations.Where(o => o.Score >= 70).ToList();
        var h7d = highScoreObs.Where(o => o.Return7d.HasValue).ToList();
        var h14d = highScoreObs.Where(o => o.Return14d.HasValue).ToList();
        var h28d = highScoreObs.Where(o => o.Return28d.HasValue).ToList();

        var dates = snapshots.Select(s => s.SnapshotDate).ToList();

        return Results.Ok(new TrackRecordResult
        {
            TotalObservations = observations.Count,
            EarliestDate = dates.Min(),
            LatestDate = dates.Max(),
            Buckets = bucketResults,
            HitRate7d = h7d.Count > 0 ? Math.Round((double)h7d.Count(o => o.Return7d > 0) / h7d.Count * 100, 1) : 0,
            HitRate14d = h14d.Count > 0 ? Math.Round((double)h14d.Count(o => o.Return14d > 0) / h14d.Count * 100, 1) : 0,
            HitRate28d = h28d.Count > 0 ? Math.Round((double)h28d.Count(o => o.Return28d > 0) / h28d.Count * 100, 1) : 0,
        });
    }

    private static decimal? FindPrice(Dictionary<DateOnly, decimal> priceMap, DateOnly target, int offsetDays)
    {
        var date = target.AddDays(offsetDays);
        for (int i = 0; i <= 3; i++)
        {
            if (priceMap.TryGetValue(date.AddDays(i), out var p)) return p;
            if (i > 0 && priceMap.TryGetValue(date.AddDays(-i), out p)) return p;
        }
        return null;
    }
}
