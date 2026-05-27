using System.Text.Json;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Analysis.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// F27.6 — Thesis Tracker implementation.
/// Captures top scoring leaves at buy time and monitors for degradation.
/// </summary>
internal sealed class ThesisTrackerService(
    IEntityRepositoryService<PositionThesisSnapshot> ThesisRepo,
    IEntityQueryService<PositionThesisSnapshot> ThesisQuery,
    IStockAnalysisService AnalysisService,
    ILogger<ThesisTrackerService> Logger) : IThesisTrackerService
{
    private const int TopLeafCount = 5;
    private const double DegradationThreshold = 15.0; // points drop to trigger alert

    public async Task CaptureThesisAsync(int stockId, decimal entryPrice, DateOnly entryDate, CancellationToken cancellationToken)
    {
        // Get current scores for this stock
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);
        var stock = ranked.FirstOrDefault(r => r.StockId == stockId);
        if (stock?.Scores.FourPillar is null) return;

        var fourPillar = stock.Scores.FourPillar;
        var finalScore = fourPillar.ConvictionScore ?? stock.Scores.EffectiveScore ?? 0;

        // Extract top leaves from all pillars
        var topLeaves = fourPillar.Pillars
            .SelectMany(p => (p.SubScores ?? [])
                .SelectMany(sp => (sp.SubScores ?? [])
                    .Where(leaf => leaf.Score.HasValue)
                    .Select(leaf => new
                    {
                        Name = leaf.Name,
                        Pillar = p.Label,
                        Score = leaf.Score!.Value,
                        Weight = leaf.Weight,
                    })))
            .OrderByDescending(l => l.Score * l.Weight)
            .Take(TopLeafCount)
            .Select(l => new { l.Name, l.Pillar, l.Score, l.Weight })
            .ToList();

        var topLeavesJson = JsonSerializer.Serialize(topLeaves);

        // Build full breakdown JSON
        var breakdownJson = JsonSerializer.Serialize(new
        {
            foundation = fourPillar.Pillars.ElementAtOrDefault(0)?.Score,
            currentSignal = fourPillar.Pillars.ElementAtOrDefault(1)?.Score,
            signalMomentum = fourPillar.Pillars.ElementAtOrDefault(2)?.Score,
            relativePositioning = fourPillar.Pillars.ElementAtOrDefault(3)?.Score,
        });

        var thesis = new PositionThesisSnapshot
        {
            StockId = stockId,
            EntryDate = entryDate,
            EntryPrice = entryPrice,
            EntryScore = finalScore,
            FoundationScore = fourPillar.Pillars.ElementAtOrDefault(0)?.Score,
            CurrentSignalScore = fourPillar.Pillars.ElementAtOrDefault(1)?.Score,
            SignalMomentumScore = fourPillar.Pillars.ElementAtOrDefault(2)?.Score,
            RelativePositioningScore = fourPillar.Pillars.ElementAtOrDefault(3)?.Score,
            TopLeavesJson = topLeavesJson,
            FullBreakdownJson = breakdownJson,
        };

        await ThesisRepo.Insert(thesis, cancellationToken);

        Logger.LogInformation("Thesis captured for stock {StockId} at score {Score}", stockId, finalScore);
    }

    public async Task<IReadOnlyList<ThesisDegradationAlert>> EvaluateAllAsync(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<PositionThesisSnapshot>();
        command.AddCondition(t => t.IsActive);
        command.AddIncludes(t => t.Stock);
        var activeTheses = await ThesisQuery.Get(command, cancellationToken);

        if (activeTheses.Count == 0) return [];

        // Get current scores for all stocks with active theses
        var ranked = await AnalysisService.GetRankedStocks(null, cancellationToken);
        var currentScores = ranked.ToDictionary(r => r.StockId);

        var alerts = new List<ThesisDegradationAlert>();

        foreach (var thesis in activeTheses)
        {
            if (!currentScores.TryGetValue(thesis.StockId, out var current)) continue;

            var currentScore = current.Scores.FourPillar?.ConvictionScore
                ?? current.Scores.EffectiveScore ?? 0;

            var scoreDrop = thesis.EntryScore - currentScore;
            if (scoreDrop < DegradationThreshold) continue;

            // Compare pillar-level degradation
            var degradedLeaves = new List<LeafDegradation>();

            ComparePillar(degradedLeaves, "Foundation", thesis.FoundationScore,
                current.Scores.FourPillar?.Pillars.ElementAtOrDefault(0)?.Score);
            ComparePillar(degradedLeaves, "Current Signal", thesis.CurrentSignalScore,
                current.Scores.FourPillar?.Pillars.ElementAtOrDefault(1)?.Score);
            ComparePillar(degradedLeaves, "Signal Momentum", thesis.SignalMomentumScore,
                current.Scores.FourPillar?.Pillars.ElementAtOrDefault(2)?.Score);
            ComparePillar(degradedLeaves, "Relative Positioning", thesis.RelativePositioningScore,
                current.Scores.FourPillar?.Pillars.ElementAtOrDefault(3)?.Score);

            var summary = BuildAlertSummary(thesis, currentScore, scoreDrop, degradedLeaves);

            alerts.Add(new ThesisDegradationAlert(
                StockId: thesis.StockId,
                Symbol: thesis.Stock.Symbol,
                StockName: thesis.Stock.Name,
                EntryDate: thesis.EntryDate,
                EntryScore: thesis.EntryScore,
                CurrentScore: currentScore,
                ScoreDrop: scoreDrop,
                DegradedLeaves: degradedLeaves,
                Summary: summary));
        }

        return alerts;
    }

    public async Task CloseThesisAsync(int stockId, DateOnly exitDate, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<PositionThesisSnapshot>();
        command.AddCondition(t => t.StockId == stockId && t.IsActive);
        var thesis = await ThesisQuery.Single(command, cancellationToken);

        if (thesis is null) return;

        thesis.IsActive = false;
        thesis.ExitDate = exitDate;
        await ThesisRepo.Update(thesis, cancellationToken);
    }

    private static void ComparePillar(List<LeafDegradation> list, string pillarName, double? entryScore, double? currentScore)
    {
        if (!entryScore.HasValue || !currentScore.HasValue) return;
        var drop = entryScore.Value - currentScore.Value;
        if (drop >= 10) // 10-point pillar drop is significant
        {
            list.Add(new LeafDegradation(pillarName, pillarName, entryScore.Value, currentScore.Value, drop));
        }
    }

    private static string BuildAlertSummary(PositionThesisSnapshot thesis, double currentScore, double scoreDrop, List<LeafDegradation> degraded)
    {
        var worstPillar = degraded.OrderByDescending(d => d.Drop).FirstOrDefault();
        var summary = $"Score dropped {scoreDrop:F0} points since entry ({thesis.EntryScore:F0} → {currentScore:F0}).";
        if (worstPillar is not null)
            summary += $" Worst: {worstPillar.Pillar} fell {worstPillar.Drop:F0} pts.";
        return summary;
    }
}
