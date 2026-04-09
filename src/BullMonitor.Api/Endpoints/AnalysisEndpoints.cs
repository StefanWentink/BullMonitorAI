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

        group.MapGet("/{symbol}", GetStockAnalysisAsync)
            .WithName("GetStockAnalysis")
            .WithSummary("Get the full analysis for a single stock, including all raw provider snapshots and computed scores.");

        group.MapGet("/{symbol}/prices", GetStockPriceHistoryAsync)
            .WithName("GetStockPriceHistory")
            .WithSummary("Get historical OHLC price data for a stock. Days defaults to 90.");
    }

    private static async Task<IResult> GetRankedStocksAsync(
        DateOnly? referenceDate,
        int page,
        int pageSize,
        IStockAnalysisService analysisService,
        CancellationToken cancellationToken)
    {
        var pageNum = Math.Max(1, page == 0 ? 1 : page);
        var size = Math.Clamp(pageSize == 0 ? 50 : pageSize, 1, 500);
        var results = await analysisService.GetRankedStocks(referenceDate, cancellationToken);
        var total = results.Count;
        var items = results
            .Skip((pageNum - 1) * size)
            .Take(size)
            .Select(r => new
            {
                r.Symbol,
                r.Name,
                r.Sector,
                r.Exchange,
                r.CurrentPrice,
                r.ZacksRank,
                r.SmartScore,
                r.DividendYield,
                r.AnalystPriceTarget,
                r.AnalystCount,
                r.AnalystUpsidePercent,
                r.ZacksDataDate,
                r.TipRanksDataDate,
                r.PriceDataDate,
                r.Scores,
            });
        return Results.Ok(new { total, page = pageNum, pageSize = size, items });
    }

    private static async Task<IResult> GetStockAnalysisAsync(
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

    private static async Task<IResult> GetStockPriceHistoryAsync(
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
}
