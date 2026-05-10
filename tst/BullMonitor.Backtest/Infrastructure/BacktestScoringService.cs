using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Runs the current scoring engine against historical <see cref="StockAnalysisData"/> snapshots.
/// Produces scored and ranked universes for backtesting.
/// </summary>
internal static class BacktestScoringService
{
    /// <summary>
    /// Scores all stocks in the universe using the Factor Ring engine and returns ranked results.
    /// RS ratings must be pre-computed and injected into each <see cref="StockAnalysisData.RsRating"/>.
    /// </summary>
    internal static List<ScoredStock> ScoreUniverse(
        IReadOnlyList<StockAnalysisData> universe,
        StockAnalysisOptions options)
    {
        var results = new List<ScoredStock>(universe.Count);

        foreach (var data in universe)
        {
            var ring = FactorRingEngine.Compute(data, options);

            results.Add(new ScoredStock(
                StockId: data.Stock.Id,
                Symbol: data.Stock.Symbol,
                Name: data.Stock.Name,
                ConvictionScore: ring.ConvictionScore,
                AdjustedConvictionScore: ring.AdjustedConvictionScore,
                FoundationScore: ring.FoundationScore,
                OpportunityScore: ring.OpportunityScore,
                FourPillar: ring.FourPillar,
                OverallRingScore: ring.OverallRingScore?.Score,
                ForwardMomentumScore: ring.ForwardMomentumScore?.Score));
        }

        return results;
    }
}

/// <summary>
/// A single stock with all its computed scores for one reference date.
/// </summary>
internal sealed record ScoredStock(
    int StockId,
    string Symbol,
    string Name,
    double? ConvictionScore,
    double? AdjustedConvictionScore,
    double? FoundationScore,
    double? OpportunityScore,
    FourPillarResult? FourPillar,
    double? OverallRingScore,
    double? ForwardMomentumScore);
