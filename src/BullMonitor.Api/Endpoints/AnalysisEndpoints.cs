using BullMonitor.Api.Contracts;
using BullMonitor.Application.Commands;
using BullMonitor.Application.Models;
using BullMonitor.Application.Queries.Analysis;
using MediatR;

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

        group.MapPost("/snapshot", SnapshotScoresAsync)
            .WithName("SnapshotScores")
            .WithSummary("Persists today's computed scores for all active stocks to the score-history table. Idempotent — safe to re-run on the same day.");

        group.MapPost("/snapshot/backfill", BackfillScoresAsync)
            .WithName("BackfillScores")
            .WithSummary("Recomputes scores for all active stocks across the given date range using historical provider data and upserts them. Run after every scoring algorithm change to keep velocity baselines accurate.");

        group.MapGet("/diamond", GetDiamondStocksAsync)
            .WithName("GetDiamondStocks")
            .WithSummary("Returns all active stocks currently qualifying as Diamond (QuickWin + at least one long/medium-term horizon). Ordered by OverallScore descending.");
    }

    private static async Task<IResult> GetRankedStocksAsync(
        DateOnly? referenceDate,
        int page,
        int pageSize,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var paged = await mediator.Send(new GetRankedStocksQuery(referenceDate, page, pageSize), cancellationToken);
        return Results.Ok(new RankedStocksResponse(paged.Total, paged.Page, paged.PageSize, paged.Items));
    }

    private static async Task<IResult> GetStatsAsync(
        DateOnly? referenceDate,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var stats = await mediator.Send(new GetAnalysisStatsQuery(referenceDate), cancellationToken);
        return Results.Ok(stats);
    }

    private static async Task<IResult> GetRisersAsync(
        IMediator mediator,
        CancellationToken cancellationToken,
        int days = 14,
        int topN = 20)
    {
        var results = await mediator.Send(
            new GetRisersQuery(null, Math.Clamp(days, 7, 90), Math.Clamp(topN, 5, 50)),
            cancellationToken);
        return Results.Ok(results);
    }

    private static async Task<IResult> GetStockAnalysisBySymbolAsync(
        string symbol,
        DateOnly? referenceDate,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetStockAnalysisBySymbolQuery(symbol, referenceDate), cancellationToken);
        return result is null
            ? Results.NotFound(new { error = $"Stock '{symbol}' not found or inactive" })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetStockAnalysisByIdAsync(
        int id,
        DateOnly? referenceDate,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetStockAnalysisByIdQuery(id, referenceDate), cancellationToken);
        return result is null
            ? Results.NotFound(new { error = $"Stock with id {id} not found or inactive" })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetStockPriceHistoryBySymbolAsync(
        string symbol,
        int? days,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var prices = await mediator.Send(new GetStockPriceHistoryBySymbolQuery(symbol, days ?? 90), cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for '{symbol}'" })
            : Results.Ok(prices.OrderBy(p => p.Date));
    }

    private static async Task<IResult> GetStockPriceHistoryByIdAsync(
        int id,
        int? days,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var prices = await mediator.Send(new GetStockPriceHistoryByIdQuery(id, days ?? 90), cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for stock id {id}" })
            : Results.Ok(prices.OrderBy(p => p.Date));
    }

    private static async Task<IResult> GetScoreHistoryByIdAsync(
        int id,
        int? days,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var history = await mediator.Send(new GetScoreHistoryByIdQuery(id, days ?? 90), cancellationToken);
        return Results.Ok(history);
    }

    private static async Task<IResult> SnapshotScoresAsync(
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        await mediator.Send(new SnapshotScoresCommand(), cancellationToken);
        return Results.Ok(new { snapshotDate = DateOnly.FromDateTime(DateTime.UtcNow) });
    }

    private static async Task<IResult> GetDiamondStocksAsync(
        DateOnly? referenceDate,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var diamonds = await mediator.Send(new GetDiamondStocksQuery(referenceDate), cancellationToken);
        return Results.Ok(diamonds);
    }

    private static async Task<IResult> BackfillScoresAsync(
        DateOnly? from,
        DateOnly? to,
        IMediator mediator,
        CancellationToken cancellationToken)
    {
        var minimumDate = new DateOnly(2025, 1, 1);
        var startDate = from is null || from < minimumDate ? minimumDate : from.Value;

        if (to.HasValue && to.Value < startDate)
            return Results.BadRequest(new { error = "'to' must be on or after 'from'." });

        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        await mediator.Send(new BackfillScoresCommand(startDate, end), cancellationToken);
        return Results.Ok(new { startDate, to = end });
    }
}
