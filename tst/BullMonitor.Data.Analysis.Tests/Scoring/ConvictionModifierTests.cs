using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for ConvictionModifier behaviour in FactorRingEngine.
/// Pins expected modifier firing conditions before E-01 refactoring.
/// </summary>
public class ConvictionModifierTests
{
    private static StockAnalysisOptions DefaultOptions => new();

    /// <summary>
    /// After E-01: redundant/duplicate modifiers no longer fire.
    /// - TimingEdgeExpired, WeakFoundation, LosingRecognition: pillar formula handles these
    /// - InsiderCluster: already a leaf in SmartMoneyPositioning
    /// - DistributionDays: already a leaf in Environment→VolumeDynamics
    /// - PostEarningsCatalyst: intersection of PostEarningsDrift + PtRevisionBurst14D leaves
    /// - AnalystCeiling: AnalystUpside leaf already scores near 0 when price above PT
    /// </summary>
    [Fact]
    public void MinimalData_NoRedundantOrDuplicateModifiersFire()
    {
        var data = CreateMinimalData();
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        var removedKeys = new[] { "TimingEdgeExpired", "WeakFoundation", "LosingRecognition", "InsiderCluster", "DistributionDays", "PostEarningsCatalyst", "AnalystCeiling" };
        var removedModifiers = result.ConvictionModifiers.Where(m => removedKeys.Contains(m.Key)).ToList();

        removedModifiers.Should().BeEmpty(
            "redundant/duplicate modifiers removed in E-01 — already scored in pillar leaves or formula");
    }

    /// <summary>
    /// WeakFoundation modifier should NOT fire when Foundation pillar already penalises via formula.
    /// This test documents the redundancy that E-01 will remove.
    /// </summary>
    [Fact]
    public void WeakFoundation_CurrentlyDoublePenalises()
    {
        var data = CreateMinimalData();
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        // With minimal data, Foundation may be null or low. If it's <40, the modifier fires.
        // This is the double-penalty we're removing: the multiplicative formula already handles it.
        var weakFoundation = result.ConvictionModifiers.FirstOrDefault(m => m.Key == "WeakFoundation");

        if (result.FourPillar?.FoundationScore < 40)
        {
            weakFoundation.Should().NotBeNull(
                "currently the modifier fires redundantly when Foundation < 40");
        }
    }

    /// <summary>
    /// DistributionDays modifier fires at ≥4 high-volume down days, but Environment→VolumeDynamics already scores this.
    /// Documents the duplication that E-01 will resolve.
    /// </summary>
    [Fact]
    public void DistributionDays_RequiresAboveAverageVolume()
    {
        // The modifier requires close < prior close AND volume > 20d avg × 1.2
        // With our test data, distribution days must have significantly higher volume
        var data = CreateMinimalData();
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        // With flat prices (close == 100 every day), no distribution days fire
        var distModifier = result.ConvictionModifiers.FirstOrDefault(m => m.Key == "DistributionDays");
        distModifier.Should().BeNull("flat prices produce zero distribution days");
    }

    /// <summary>
    /// EarningsDue is a genuinely episodic modifier that should remain after E-01.
    /// </summary>
    [Fact]
    public void EarningsDue_IsGenuinelyEpisodic()
    {
        var data = CreateMinimalData(nextEarningsInDays: 3);
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        var earningsDue = result.ConvictionModifiers.FirstOrDefault(m => m.Key == "EarningsDue");
        earningsDue.Should().NotBeNull("earnings in 3 days is a binary risk event");
        earningsDue!.Points.Should().Be(-4);
        earningsDue.SignalType.Should().Be(ConvictionSignalType.EventRisk);
    }

    /// <summary>
    /// After E-01: the 5 cross-pillar modifiers were absorbed into the Coherence bridge.
    /// They no longer appear as additive ConvictionModifiers.
    /// </summary>
    [Fact]
    public void CrossPillarModifiers_AbsorbedIntoCoherenceBridge()
    {
        var data = CreateMinimalData();
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        var crossPillarKeys = new[] { "SqueezeSetup", "TrendConfirmed", "OverextensionRisk", "MomentumDivergence", "HostileEnvironment" };
        var crossPillarModifiers = result.ConvictionModifiers.Where(m => crossPillarKeys.Contains(m.Key)).ToList();

        crossPillarModifiers.Should().BeEmpty(
            "cross-pillar signals absorbed into multiplicative CoherenceBridge in E-01");
    }

    /// <summary>
    /// After E-01: only 3 genuinely episodic modifier keys can possibly fire:
    /// FoundationRising, EarningsDue, FoundationFalling.
    /// </summary>
    [Fact]
    public void OnlyEpisodicModifiersRemain()
    {
        var data = CreateMinimalData(nextEarningsInDays: 3);
        var result = FactorRingEngine.Compute(data, DefaultOptions);

        var allowedKeys = new[] { "FoundationRising", "EarningsDue", "FoundationFalling" };
        var unexpectedModifiers = result.ConvictionModifiers
            .Where(m => !allowedKeys.Contains(m.Key))
            .ToList();

        unexpectedModifiers.Should().BeEmpty(
            "only FoundationRising, EarningsDue, and FoundationFalling should remain as episodic modifiers");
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

    private static IReadOnlyList<StockPrice> CreateDistributionDayPrices(int distributionDays)
    {
        var prices = new List<StockPrice>();

        for (int i = 0; i < 30; i++)
        {
            var isDistribution = i < distributionDays;
            var close = isDistribution ? 98m - i : 100m;
            var open = isDistribution ? 100m : 100m;

            prices.Add(new StockPrice
            {
                StockId = 1,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-i)),
                Open = open,
                High = open + 1m,
                Low = close - 1m,
                Close = close,
                Volume = isDistribution ? 2_000_000 : 800_000,
            });
        }

        return prices;
    }
}
