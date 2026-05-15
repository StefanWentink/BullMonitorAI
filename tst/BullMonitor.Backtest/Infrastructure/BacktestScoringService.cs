using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services.V2;
using Microsoft.Extensions.Options;

namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Runs the current scoring engine against historical <see cref="StockAnalysisData"/> snapshots.
/// Produces scored and ranked universes for backtesting.
/// </summary>
internal static class BacktestScoringService
{
    /// <summary>
    /// Scores all stocks in the universe using the v2 scoring engine and returns ranked results.
    /// RS ratings must be pre-computed and injected into each <see cref="StockAnalysisData.RsRating"/>.
    /// </summary>
    internal static List<ScoredStock> ScoreUniverse(
        IReadOnlyList<StockAnalysisData> universe,
        StockAnalysisOptions options)
    {
        var engine = new ScoringEngineV2(Options.Create(options));
        var results = new List<ScoredStock>(universe.Count);

        foreach (var data in universe)
        {
            var result = engine.Score(data);
            var fourPillar = FourPillarResult.FromScoringResult(result);

            results.Add(new ScoredStock(
                StockId: data.Stock.Id,
                Symbol: data.Stock.Symbol,
                Name: data.Stock.Name,
                ConvictionScore: result.FinalScore,
                FoundationScore: result.FoundationScore,
                CurrentSignalScore: result.CurrentSignalScore,
                SignalMomentumScore: result.SignalMomentumScore,
                RelativePositioningScore: result.RelativePositioningScore,
                FourPillar: fourPillar));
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
    double? FoundationScore,
    double? CurrentSignalScore,
    double? SignalMomentumScore,
    double? RelativePositioningScore,
    FourPillarResult? FourPillar);
