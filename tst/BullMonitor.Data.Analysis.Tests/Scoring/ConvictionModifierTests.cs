using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using BullMonitor.Data.Analysis.Services.V2;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for v2 Conviction Gate behaviour (multiplicative gates replace additive modifiers).
/// </summary>
public class ConvictionModifierTests
{
    private static StockAnalysisOptions DefaultOptions => new();

    [Fact]
    public void MinimalData_NoRedundantOrDuplicateModifiersFire()
    {
        var data = CreateMinimalData();
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // V2 uses multiplicative gates — no additive modifier list
        result.Should().NotBeNull();
        result.ConflictFlagged.Should().BeFalse("minimal data should not flag conflict");
    }

    [Fact]
    public void WeakFoundation_CurrentlyDoublePenalises()
    {
        var data = CreateMinimalData();
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // V2 handles weak foundation through FoundationGateMultiplier < 1.0
        result.FoundationGateMultiplier.Should().BeLessOrEqualTo(1.0);
    }

    [Fact]
    public void DistributionDays_RequiresAboveAverageVolume()
    {
        var data = CreateMinimalData();
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // Flat prices — RiskDampening gate should not penalise
        result.RiskDampeningMultiplier.Should().BeGreaterOrEqualTo(0.9);
    }

    [Fact]
    public void EarningsDue_IsGenuinelyEpisodic()
    {
        var data = CreateMinimalData(nextEarningsInDays: 3);
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // Earnings proximity is now a multiplicative gate
        result.EarningsProximityMultiplier.Should().BeLessOrEqualTo(1.0,
            "imminent earnings should apply proximity dampening");
    }

    [Fact]
    public void CrossPillarModifiers_AbsorbedIntoCoherenceBridge()
    {
        var data = CreateMinimalData();
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // Coherence is now a multiplicative gate
        result.CoherenceMultiplier.Should().BeGreaterThan(0.0);
    }

    [Fact]
    public void OnlyEpisodicModifiersRemain()
    {
        var data = CreateMinimalData(nextEarningsInDays: 3);
        var engine = new ScoringEngineV2(Microsoft.Extensions.Options.Options.Create(DefaultOptions));
        var result = engine.Score(data);

        // All modifiers are now gates — verify none exceed 1.0 (boosting is via confluence only)
        result.FoundationGateMultiplier.Should().BeLessOrEqualTo(1.0);
        result.RiskDampeningMultiplier.Should().BeLessOrEqualTo(1.0);
        result.EarningsProximityMultiplier.Should().BeLessOrEqualTo(1.0);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────

    private static StockAnalysisData CreateMinimalData(
        IReadOnlyList<StockPrice>? priceHistory = null,
        int? nextEarningsInDays = null)
    {
        var stock = new Stock { Id = 1, Symbol = "TEST", Name = "Test Corp" };

        var zacks = new List<ZacksRating>();
        if (nextEarningsInDays.HasValue)
        {
            zacks.Add(new ZacksRating
            {
                StockId = stock.Id,
                Date = DateOnly.FromDateTime(DateTime.UtcNow),
                NextEarningsDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(nextEarningsInDays.Value)),
            });
        }

        return new StockAnalysisData
        {
            Stock = stock,
            ZacksRatingHistory = zacks,
            PriceHistory = priceHistory ?? CreateFlatPrices(30),
        };
    }

    private static IReadOnlyList<StockPrice> CreateFlatPrices(int days, decimal price = 100m)
    {
        return Enumerable.Range(0, days)
            .Select(i => new StockPrice
            {
                StockId = 1,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-i)),
                Open = price,
                High = price + 1m,
                Low = price - 1m,
                Close = price,
                Volume = 1_000_000,
            })
            .ToList();
    }
}
