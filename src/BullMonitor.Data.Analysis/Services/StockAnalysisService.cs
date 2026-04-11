using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Extensions;
using Microsoft.Extensions.Options;

namespace BullMonitor.Data.Analysis.Services;

public class StockAnalysisService(
    IStockAnalysisQuery Query,
    IOptions<StockAnalysisOptions> Options) : IStockAnalysisService
{
    public async Task<List<StockSummaryResult>> GetRankedStocks(
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetAllActiveWithLatestData(date, stalenessCutoff, cancellationToken);

        return rawData
            .Select(d => MapToSummary(d))
            .OrderByDescending(r => r.Scores.OverallScore ?? -1)
            .ThenByDescending(r => r.Scores.AnalystConvictionScore ?? -1)
            .ToList();
    }

    public async Task<StockDetailResult?> GetStockAnalysis(
        string symbol,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(symbol, date, stalenessCutoff, cancellationToken);
        return rawData is null
            ? null
            : MapToDetail(rawData);
    }

    public async Task<StockDetailResult?> GetStockAnalysis(
        int stockId,
        DateOnly? referenceDate,
        CancellationToken cancellationToken)
    {
        var (date, stalenessCutoff) = ResolveDates(referenceDate);
        var rawData = await Query.GetWithLatestData(stockId, date, stalenessCutoff, cancellationToken);
        return rawData is null
            ? null
            : MapToDetail(rawData);
    }

    // ── Private ───────────────────────────────────────────────────────────────────

    private (DateOnly ReferenceDate, DateOnly StalenessCutoff) ResolveDates(DateOnly? referenceDate)
    {
        var date = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return (date, date.AddDays(-Options.Value.StalenessDays));
    }

    private StockSummaryResult MapToSummary(StockAnalysisData data)
    {
        var (dimensions, rawPriceTarget, _, analystCount, _) = StockScoringEngine.Compute(data, Options.Value);
        var stock = data.Stock;
        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;

        return new StockSummaryResult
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
            Scores = dimensions.ToStockScores(),
        };
    }

    private StockDetailResult MapToDetail(StockAnalysisData data)
    {
        var (dimensions, rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings) = StockScoringEngine.Compute(data, Options.Value);
        var stock = data.Stock;
        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? upsidePercent = rawPriceTarget.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((rawPriceTarget.Value - currentPrice.Value) / currentPrice.Value)
            : data.LatestTipRanks?.AnalystUpsidePercent;
        double? expectedUpsidePercentage = expectedPrice.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((expectedPrice.Value - currentPrice.Value) / currentPrice.Value)
            : null;

        return new StockDetailResult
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
            BuyAdvice = dimensions.ToBuyAdvice(),
            Meta = new StockAnalysisMeta
            {
                ExpectedPrice = expectedPrice,
                ExpectedUpsidePercentage = expectedUpsidePercentage,
                RsRating = data.RsRating,
                DaysUntilEarnings = daysUntilEarnings,
                ShortInterestPercent = data.LatestTipRanks?.ShortInterestPercent,
            },
            Scores = dimensions,
            LatestZacks = data.LatestZacks,
            LatestTipRanks = data.LatestTipRanks,
            LatestPrice = data.LatestPrice,
            LatestFmp = data.LatestFmp,
            LatestYahoo = data.LatestYahoo,
        };
    }
}
