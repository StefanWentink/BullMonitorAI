using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Api.Contracts;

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
    }

    private static async Task<IResult> GetRankedStocksAsync(
        DateOnly? referenceDate,
        int page,
        int pageSize,
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken)
    {
        var pageNum = Math.Max(1, page == 0 ? 1 : page);
        var size = Math.Clamp(pageSize == 0 ? 50 : pageSize, 1, 2000);
        var results = await analysisService.GetRankedStocks(referenceDate, cancellationToken);
        var items = results
            .Skip((pageNum - 1) * size)
            .Take(size)
            .ToList();
        return Results.Ok(new RankedStocksResponse(results.Count, pageNum, size, items));
    }

    private static async Task<IResult> GetStatsAsync(
        DateOnly? referenceDate,
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken)
    {
        var stats = await analysisService.GetStats(referenceDate, cancellationToken);
        return Results.Ok(stats);
    }

    private static async Task<IResult> GetRisersAsync(
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken,
        int days = 14,
        int topN = 20)
    {
        var results = await analysisService.GetRisers(
            null,
            Math.Clamp(days, 7, 90),
            Math.Clamp(topN, 5, 50),
            cancellationToken);
        return Results.Ok(results);
    }

    private static async Task<IResult> GetStockAnalysisBySymbolAsync(
        string symbol,
        DateOnly? referenceDate,
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken)
    {
        var result = await analysisService.GetStockAnalysis(symbol, referenceDate, cancellationToken);
        return result is null
            ? Results.NotFound(new { error = $"Stock '{symbol}' not found or inactive" })
            : Results.Ok(result);
    }

    private static async Task<IResult> GetStockAnalysisByIdAsync(
        int id,
        DateOnly? referenceDate,
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken)
    {
        var result = await analysisService.GetStockAnalysis(id, referenceDate, cancellationToken);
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
        var cutoff = DateTime.UtcNow.AddDays(-(days ?? 90));
        var prices = await priceQuery.Get(
            p => p.Stock.Symbol == symbol && p.Date >= cutoff,
            p => new { Date = DateOnly.FromDateTime(p.Date), p.Open, p.High, p.Low, p.Close, p.Volume },
            cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for '{symbol}'" })
            : Results.Ok(prices.OrderBy(p => p.Date));
    }

    private static async Task<IResult> GetStockPriceHistoryByIdAsync(
        int id,
        int? days,
        IEntityQuery<StockPrice> priceQuery,
        CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddDays(-(days ?? 90));
        var prices = await priceQuery.Get(
            p => p.StockId == id && p.Date >= cutoff,
            p => new { Date = DateOnly.FromDateTime(p.Date), p.Open, p.High, p.Low, p.Close, p.Volume },
            cancellationToken);
        return prices.Count == 0
            ? Results.NotFound(new { error = $"No price data found for stock id {id}" })
            : Results.Ok(prices.OrderBy(p => p.Date));
    }
}
