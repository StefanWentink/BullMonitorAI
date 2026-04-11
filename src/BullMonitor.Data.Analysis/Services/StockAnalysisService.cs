using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Analysis.Services;

public class StockAnalysisService(
    IStockAnalysisQuery Query,
    IOptions<StockAnalysisOptions> Options) : IStockAnalysisService
{
    public async Task<List<StockAnalysisResult>> GetRankedStocks(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken);

        return rawData
            .Select(d => MapToResult(d))
            .OrderByDescending(r => r.Scores.OverallScore?.Score ?? -1)
            .ThenByDescending(r => r.Scores.AnalystConvictionScore?.Score ?? -1)
            .ToList();
    }

    public async Task<StockAnalysisResult?> GetStockAnalysis(
        string symbol,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(symbol, date, stalenessCutoff, cancellationToken);
        return rawData is null
            ? null
            : MapToResult(rawData);
    }

    public async Task<StockAnalysisResult?> GetStockAnalysis(
        int stockId,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(stockId, date, stalenessCutoff, cancellationToken);
        return rawData is null
            ? null
            : MapToResult(rawData);
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    private (DateOnly ReferenceDate, DateOnly StalenessCutoff) ResolveDates(DateOnly? referenceDate)
    {
        var date = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return (date, date.AddDays(-Options.Value.StalenessDays));
    }

    private StockAnalysisResult MapToResult(StockAnalysisData data)
    {
        var (scores, rawPriceTarget, analystCount) = StockScoringEngine.Compute(data, Options.Value);
        var stock = data.Stock;

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;

        return new StockAnalysisResult
        {
            StockId = stock.Id,
            Symbol = stock.Symbol,
            Name = stock.Name,
            IndustryId = stock.IndustryId,
            Sector = stock.Industry.Sector.Name,
            Industry = stock.Industry.Name,
            Exchange = stock.StockMarket.Code,
            CurrentPrice = currentPrice,
            ZacksRank = data.LatestZacks?.ZacksRank,
            SmartScore = data.LatestTipRanks?.SmartScore,
            DividendYield = data.LatestZacks?.DividendYield
                ?? (data.LatestTipRanks?.Yield is double y ? (decimal)y : null),
            AnalystUpsidePercent = upsidePercent,
            AnalystPriceTarget = rawPriceTarget,
            AnalystCount = analystCount,
            ZacksDataDate = data.LatestZacks is null
                ? null
                : DateOnly.FromDateTime(data.LatestZacks.SyncDate),
            TipRanksDataDate = data.LatestTipRanks is null
                ? null
                : DateOnly.FromDateTime(data.LatestTipRanks.RatingDate),
            PriceDataDate = data.LatestPrice is null
                ? null
                : DateOnly.FromDateTime(data.LatestPrice.Date),
            Scores = scores,
            LatestZacks = data.LatestZacks,
            LatestTipRanks = data.LatestTipRanks,
            LatestPrice = data.LatestPrice,
            LatestFmp = data.LatestFmp,
            LatestYahoo = data.LatestYahoo,
        };
    }
}
