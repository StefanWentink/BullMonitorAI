using BullMonitor.Api.Contracts;
using BullMonitor.Api.Extensions;
using BullMonitor.Application.Queries;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Services.Stock.Services;
using Microsoft.Extensions.Caching.Distributed;

namespace BullMonitor.Api.Endpoints;

internal static class AnalysisEndpoints
{
    internal static void MapAnalysisEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/analysis");

        group.MapGet("/", GetRankedStocksAsync)
            .WithName("GetRankedStocks")
            .WithSummary("Get all active stocks ranked by OverallScore. Scores are computed on-the-fly from the latest available provider data.");

        group.MapGet("/stats", GetStatsAsync)
            .WithName("GetAnalysisStats")
            .WithSummary("Aggregate stats over all active stocks: total, scored count, high-conviction count, average overall score.");

        group.MapGet("/risers", GetRisersAsync)
            .WithName("GetRisers")
            .WithSummary("Top stocks by OverallScore improvement over the past N days. Only stocks with TipRanks data in both snapshots qualify.");

        group.MapGet("/{symbol}", GetStockAnalysisBySymbolAsync)
            .WithName("GetStockAnalysisBySymbol")
            .WithSummary("Get the full analysis for a single stock by ticker symbol.");

        group.MapGet("/by-id/{id:int}", GetStockAnalysisByIdAsync)
            .WithName("GetStockAnalysisById")
            .WithSummary("Get the full analysis for a single stock by integer ID (preferred when symbols are ambiguous).");

        group.MapGet("/{symbol}/prices", GetStockPriceHistoryBySymbolAsync)
            .WithName("GetStockPriceHistory")
            .WithSummary("Get historical OHLC price data for a stock by symbol. Days defaults to 90.");

        group.MapGet("/by-id/{id:int}/prices", GetStockPriceHistoryByIdAsync)
            .WithName("GetStockPriceHistoryById")
            .WithSummary("Get historical OHLC price data for a stock by integer ID.");

        group.MapGet("/by-id/{id:int}/score-history", GetScoreHistoryByIdAsync)
            .WithName("GetScoreHistoryById")
            .WithSummary("Get historical score snapshots for a stock by integer ID. Days defaults to 90.");

        group.MapGet("/by-id/{id:int}/pillar-history", GetPillarHistoryByIdAsync)
            .WithName("GetPillarHistoryById")
            .WithSummary("Get historical four-pillar snapshots (Foundation, Trajectory, Timing, Environment, ConvictionScore + velocities) for a stock by integer ID. Days defaults to 30. Returns empty when no snapshots exist.");

        group.MapPost("/snapshot", SnapshotScoresAsync)
            .WithName("SnapshotScores")
            .WithSummary("Persists today's computed scores for all active stocks to the score-history table. Idempotent — safe to re-run on the same day.");

        group.MapPost("/snapshot/backfill", BackfillScoresAsync)
            .WithName("BackfillScores")
            .WithSummary("Walks the date range in weekly steps and scores all active stocks. Insert-only by default (overwrite=false) — existing snapshots are preserved. Set overwrite=true only after a deliberate scoring-algorithm change.");

        group.MapGet("/progress", GetScoringProgressAsync)
            .WithName("GetScoringProgress")
            .WithSummary("Returns the current scoring/backfill progress state. Polled by the frontend after triggering a recalculation.");

        group.MapGet("/diamond", GetDiamondStocksAsync)
            .WithName("GetDiamondStocks")
            .WithSummary("Returns all active stocks currently qualifying as Diamond (QuickWin + at least one long/medium-term horizon). Ordered by OverallScore descending.");

        group.MapGet("/analyst-conviction", GetAnalystConvictionAsync)
            .WithName("GetAnalystConviction")
            .WithSummary("Returns stocks ranked by aggregated analyst conviction score from qualifying analysts (SR ≥ 60%, AR ≥ 30%). 4-week recency-weighted scoring window with full traceability per analyst contribution.");

        group.MapGet("/ranking-momentum", GetRankingMomentumAsync)
            .WithName("GetRankingMomentum")
            .WithSummary("Returns stocks ranked by TipRanks/Zacks rank trajectory over 4 weeks with price-relative context and recency-weighted deltas.");

        group.MapGet("/momentum-watch", GetMomentumWatchAsync)
            .WithName("GetMomentumWatch")
            .WithSummary("Returns stocks with strong upward momentum signals: SmartScore lift, Zacks rank improvement, PT velocity from quality analysts, analyst consensus shift, EPS beat streak, short-squeeze setup. Ordered by composite MomentumScore descending.");

        group.MapGet("/conviction-pick", GetConvictionPickAsync)
            .WithName("GetConvictionPick")
            .WithSummary("Returns the single highest-conviction stock recommendation for the next 3 months, scored by combining OverallScore, ML forward momentum and analyst conviction. Includes human-readable reasoning bullets explaining why this is the best bet.");

        group.MapGet("/conviction-leaders", GetConvictionLeadersAsync)
            .WithName("GetConvictionLeaders")
            .WithSummary("Returns top-N stocks that score well across all three metrics: Overall Score (ring engine), Analyst Conviction, and Ranking Momentum. The #1 entry is the Best Bet.");

        group.MapGet("/earnings-watch", GetEarningsWatchAsync)
            .WithName("GetEarningsWatch")
            .WithSummary("Returns stocks approaching earnings (DaysUntilEarnings \u2264 maxDays, default 14) with a configurable minimum EPS beat streak. Ordered by DaysUntilEarnings ascending, then ConvictionScore descending.");

        group.MapGet("/ranked-fast", GetRankedStocksFastAsync)
            .WithName("GetRankedStocksFast")
            .WithSummary("Fast dashboard endpoint: returns pre-computed scores from StockScoreHistory. Single SQL query, no live scoring. Falls back to empty when no snapshots exist.");
    }

    private static async Task<IResult> GetRankedStocksFastAsync(
        int page,
        int pageSize,
        IRankedStockSnapshotQuery snapshotQuery,
        IDistributedCache cache,
        CancellationToken cancellationToken)
    {
        var pageNum = Math.Max(1, page == 0 ? 1 : page);
        var size = Math.Clamp(pageSize == 0 ? 50 : pageSize, 1, 200);

        const string cacheKey = "ranked-snapshots:latest";
        var cached = await cache.GetStringAsync(cacheKey, cancellationToken);
        List<Data.Abstractions.Models.RankedStockSnapshot>? snapshots = null;

        if (cached is not null)
        {
            snapshots = System.Text.Json.JsonSerializer.Deserialize<List<Data.Abstractions.Models.RankedStockSnapshot>>(cached);
        }

        if (snapshots is null or { Count: 0 })
        {
            snapshots = await snapshotQuery.GetRankedSnapshotsAsync(maxAgeDays: 7, cancellationToken);

            if (snapshots.Count > 0)
            {
                var json = System.Text.Json.JsonSerializer.Serialize(snapshots);
                await cache.SetStringAsync(cacheKey, json, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(8)
                }, cancellationToken);
            }
        }

        var total = snapshots.Count;
        var items = snapshots.Skip((pageNum - 1) * size).Take(size).ToList();
        return Results.Ok(new { total, page = pageNum, pageSize = size, items, computedAt = DateTimeOffset.UtcNow });
    }

    private static async Task<IResult> GetRankedStocksAsync(
        DateOnly? referenceDate,
        int page,
        int pageSize,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var pageNum = Math.Max(1, page == 0 ? 1 : page);
        var size = Math.Clamp(pageSize == 0 ? 50 : pageSize, 1, 2000);
        var results = await sender.Send(new GetRankedStocksQuery(referenceDate), cancellationToken);
        var items = results.Skip((pageNum - 1) * size).Take(size)
            .Select(r => r.WithSlimFourPillar())
            .ToList();

        return Results.Ok(new RankedStocksResponse(results.Count, pageNum, size, items, DateTimeOffset.UtcNow));
    }

    private static async Task<IResult> GetStatsAsync(
        DateOnly? referenceDate,
        ISender sender,
        CancellationToken cancellationToken)
        => Results.Ok(await sender.Send(new GetStatsQuery(referenceDate), cancellationToken));

    private static async Task<IResult> GetRisersAsync(
        ISender sender,
        CancellationToken cancellationToken,
        int days = 14,
        int topN = 20)
        => Results.Ok(await sender.Send(
            new GetRisersQuery(null, Math.Clamp(days, 7, 90), Math.Clamp(topN, 5, 50)), cancellationToken));

    private static async Task<IResult> GetStockAnalysisBySymbolAsync(
        string symbol,
        DateOnly? referenceDate,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockAnalysisBySymbolQuery(symbol, referenceDate), cancellationToken);
        return result is null
            ? Results.NotFound(new { error = $"Stock '{symbol}' not found or inactive" })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetStockAnalysisByIdAsync(
        int id,
        DateOnly? referenceDate,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockAnalysisByIdQuery(id, referenceDate), cancellationToken);
        return result is null
            ? Results.NotFound(new { error = $"Stock with id {id} not found or inactive" })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetStockPriceHistoryBySymbolAsync(
        string symbol,
        int? days,
        IEntityQuery<StockPrice> priceQuery,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.Today).AddDays(-(days ?? 90));
        var command = new QueryCommand<StockPrice, StockPricePoint>
        {
            Projection = p => new StockPricePoint(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume)
        };
        command.AddCondition(p => p.Stock.Symbol == symbol && p.Date >= cutoff);
        command.AddOrder(false, p => p.Date);
        var prices = await priceQuery.Get(command, cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for '{symbol}'" })
            : Results.Ok(prices);
    }

    private static async Task<IResult> GetStockPriceHistoryByIdAsync(
        int id,
        int? days,
        IEntityQuery<StockPrice> priceQuery,
        CancellationToken cancellationToken)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.Today).AddDays(-(days ?? 90));
        var command = new QueryCommand<StockPrice, StockPricePoint>
        {
            Projection = p => new StockPricePoint(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume)
        };
        command.AddCondition(p => p.StockId == id && p.Date >= cutoff);
        command.AddOrder(false, p => p.Date);
        var prices = await priceQuery.Get(command, cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for stock id {id}" })
            : Results.Ok(prices);
    }

    private static async Task<IResult> GetScoreHistoryByIdAsync(
        int id,
        int? days,
        IStockScoreHistoryQueryService scoreHistoryQuery,
        CancellationToken cancellationToken)
    {
        var history = await scoreHistoryQuery.GetHistoryForStockAsync(id, days ?? 90, cancellationToken);
        var points = history
            .Select(h => new ScoreHistoryPoint(
                h.SnapshotDate,
                h.FinalScore,
                ToPillarEntries(h)))
            .ToList();
        return Results.Ok(points);
    }

    private static async Task<IResult> GetPillarHistoryByIdAsync(
        int id,
        int? days,
        IStockScoreHistoryQueryService scoreHistoryQuery,
        CancellationToken cancellationToken)
    {
        var history = await scoreHistoryQuery.GetHistoryForStockAsync(id, days ?? 30, cancellationToken);
        var points = history
            .Select(h => new PillarHistoryPoint(
                h.SnapshotDate,
                h.FinalScore,
                ToPillarEntries(h)))
            .ToList();
        return Results.Ok(points);
    }

    private static IReadOnlyList<PillarScoreEntry> ToPillarEntries(StockScoreHistory h) =>
    [
        new("Foundation", "Foundation", h.FoundationScore, h.FoundationVelocity),
        new("CurrentSignal", "Current Signal", h.CurrentSignalScore, h.CurrentSignalVelocity),
        new("SignalMomentum", "Signal Momentum", h.SignalMomentumScore, h.SignalMomentumVelocity),
        new("RelativePositioning", "Relative Positioning", h.RelativePositioningScore, h.RelativePositioningVelocity),
    ];

    private static IResult SnapshotScoresAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime)
    {
        const string key = "scoring";
        progressService.Update(key, 0, 1);
        return SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IStockScoreSnapshotService>();
                var progress = new Progress<(int Completed, int Total)>(
                    p => progressService.Update(key, p.Completed, p.Total));
                await svc.SnapshotAsync(ct, progress);
                var cache = sp.GetRequiredService<IDistributedCache>();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                await cache.RemoveAsync($"ranked-stocks:{today:yyyy-MM-dd}", ct);
                await cache.RemoveAsync($"ranked-stocks-fast:{today:yyyy-MM-dd}", ct);
                await cache.RemoveAsync("ranked-snapshots:latest", ct);
                progressService.Finish(key, $"Snapshot complete \u2014 {today}");
            },
            key, scopeFactory, progressService, lifetime);
    }

    private static async Task<IResult> GetDiamondStocksAsync(
        DateOnly? referenceDate,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var results = await sender.Send(new GetRankedStocksQuery(referenceDate), cancellationToken);
        var diamonds = results
            .Where(r => r.Scores.InvestmentProfile.IsDiamond)
            .OrderByDescending(r => r.Scores.EffectiveScore ?? -1)
            .ThenByDescending(r => r.Scores.EffectiveScore ?? -1)
            .ToList();
        return Results.Ok(diamonds);
    }

    private static IResult BackfillScoresAsync(
        IServiceScopeFactory scopeFactory,
        SyncProgressService progressService,
        IHostApplicationLifetime lifetime,
        DateOnly? from = null,
        DateOnly? to = null,
        bool overwrite = false)
    {
        const string key = "scoring";
        var minimumDate = new DateOnly(2024, 12, 30);
        var startDate = from is null || from < minimumDate ? minimumDate : from.Value;
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);

        if (to.HasValue && to.Value < startDate)
            return Results.BadRequest(new { error = "'to' must be on or after 'from'." });

        progressService.Update(key, 0, 0);
        return SyncEndpointHelper.AcceptAsync(
            async (sp, ct) =>
            {
                var svc = sp.GetRequiredService<IStockScoreSnapshotService>();
                var progress = new Progress<(int Completed, int Total)>(
                    p => progressService.Update(key, p.Completed, p.Total));
                await svc.BackfillAsync(startDate, end, ct, overwrite, progress);
                var cache = sp.GetRequiredService<IDistributedCache>();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                await cache.RemoveAsync($"ranked-stocks:{today:yyyy-MM-dd}", ct);
                await cache.RemoveAsync($"ranked-stocks-fast:{today:yyyy-MM-dd}", ct);
                progressService.Finish(key, $"Backfill complete — {startDate} to {end}");
            },
            key, scopeFactory, progressService, lifetime);
    }

    private static IResult GetScoringProgressAsync(SyncProgressService progressService) =>
        Results.Ok(progressService.GetAll());

    private static async Task<IResult> GetAnalystConvictionAsync(
        ISender sender,
        CancellationToken cancellationToken,
        int topN = 100)
        => Results.Ok(await sender.Send(new GetAnalystConvictionQuery(topN), cancellationToken));

    private static async Task<IResult> GetRankingMomentumAsync(
        ISender sender,
        CancellationToken cancellationToken,
        int topN = 100)
        => Results.Ok(await sender.Send(new GetRankingMomentumQuery(topN), cancellationToken));

    private static async Task<IResult> GetMomentumWatchAsync(
        ISender sender,
        CancellationToken cancellationToken,
        int topN = 50)
        => Results.Ok(await sender.Send(new GetMomentumWatchQuery(Math.Clamp(topN, 5, 100)), cancellationToken));

    private static async Task<IResult> GetConvictionPickAsync(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetConvictionPickQuery(), cancellationToken);
        return result is null
            ? Results.NotFound(new { error = "No qualifying conviction pick found — ensure score snapshots are up to date." })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetConvictionLeadersAsync(
        ISender sender,
        int topN = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetConvictionLeadersQuery(topN), cancellationToken);
        return Results.Ok(result);
    }
    private static async Task<IResult> GetEarningsWatchAsync(
        ISender sender,
        CancellationToken cancellationToken,
        int maxDays = 14,
        int minBeatStreak = 2)
    {
        var results = await sender.Send(new GetRankedStocksQuery(null), cancellationToken);
        var earningsWatch = results
            .Where(r => r.DaysUntilEarnings is > 0 and var d && d <= Math.Clamp(maxDays, 1, 60))
            .Where(r => r.EpsBeatStreak is null || r.EpsBeatStreak >= Math.Max(0, minBeatStreak))
            .OrderBy(r => r.DaysUntilEarnings)
            .ThenByDescending(r => r.Scores.EffectiveScore)
            .ToList();
        return Results.Ok(earningsWatch);
    }
}
