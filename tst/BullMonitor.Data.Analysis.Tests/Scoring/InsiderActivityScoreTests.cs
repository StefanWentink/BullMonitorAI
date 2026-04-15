using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the Insider Activity scoring dimension in <see cref="StockScoringEngine"/>.
///
/// Formula (log-ratio centred at 0.5):
///   NetBuyerRatio = 0.55  logRatio = ln((buyers+1)/(sellers+1)); netScore = 0.5 + (logRatio/4.0) × sqrt(total/InsiderCoverageReference(6))
///                          clamped to [0,1].  0/0 = 0.5 (neutral); more sellers → below 0.5; more buyers → above 0.5.
///   ClusterSignal = 0.45  buyers≥3→1.0, 2→0.7, 1→0.4, 0→null (missing, not zero; triggers coverage penalty)
///
/// Null guard: returns null if BOTH InsiderBuyCount3M AND InsiderSellCount3M are null.
/// Zero guard: returns null if total (buys+sells) = 0.
/// Note: uses InsiderBuyersCount3M / InsiderSellersCount3M (distinct insiders) for ratio/cluster.
///
/// 3 buyers, 0 sellers, 3 buys total: netScore=0.5+ln(4)/4×√(3/6)=0.745 → leaf=74.5; cluster=1.0→leaf=100
///   weighted=(0.55×74.5+0.45×100)/1.0=86.0; coverage penalty=0 → score=86.0
/// </summary>
public sealed class InsiderActivityScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Null / zero guards ────────────────────────────────────────────────────────

    [Fact]
    public void NullTipRanks_ReturnsInsiderNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void BothCountsNull_ReturnsInsiderNull()
    {
        // InsiderBuyCount3M null AND InsiderSellCount3M null → early return
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = null,
                InsiderSellCount3M = null,
            },
        };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void TotalZero_BothExplicitlyZero_ReturnsInsiderNull()
    {
        // Even when both counts are set to 0 → total=0 → null
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = 0,
                InsiderSellCount3M = 0,
            },
        };

        Dimension(data).Should().BeNull();
    }

    // ── ClusterSignal thresholds ──────────────────────────────────────────────────

    [Theory]
    [InlineData(1, 49.4)]   // 1 buyer:  netScore=0.5+ln(2)/4×√(1/6)=0.571 → leaf=57.1; cluster=0.4 → leaf=40; score=0.55×57.1+0.45×40≈49.4
    [InlineData(2, 67.7)]   // 2 buyers: netScore=0.5+ln(3)/4×√(2/6)=0.659 → leaf=65.9; cluster=0.7 → leaf=70; score=0.55×65.9+0.45×70≈67.7
    [InlineData(3, 86.0)]   // 3 buyers: netScore=0.5+ln(4)/4×√(3/6)=0.745 → leaf=74.5; cluster=1.0 → leaf=100; score=0.55×74.5+0.45×100≈86.0
    [InlineData(5, 95.0)]   // 5 buyers: netScore=0.5+ln(6)/4×√(5/6)=0.909 → leaf=90.9; cluster=1.0 → leaf=100; score=0.55×90.9+0.45×100≈95.0
    public void ClusterSignal_BuyerCount_MapToExpectedScore(int buyers, double expectedScore)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = buyers,
                InsiderSellCount3M = 0,
                InsiderBuyersCount3M = buyers,
                InsiderSellersCount3M = 0,
            },
        };

        Dimension(data)!.Value.Should().BeApproximately(expectedScore, precision: 0.3);
    }

    [Fact]
    public void ClusterSignal_ThreePlusBuyers_ScoresHigherThanOneBuyer()
    {
        var cluster3 = DataWithBuyers(buyers: 3, buys: 3);
        var cluster1 = DataWithBuyers(buyers: 1, buys: 1);

        Dimension(cluster3)!.Value.Should().BeGreaterThan(Dimension(cluster1)!.Value);
    }

    // ── Net buyer ratio ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(86.0)]  // 3 buyers / 3 buys / 0 sells: netScore=0.5+ln(4)/4×√(3/6)=0.745 → leaf=74.5; cluster=100; score=86.0
    public void ThreeBuyers_ZeroSellers_ReturnsExpectedScore(double expected)
    {
        var data = DataWithBuyers(buyers: 3, buys: 3);

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 0.3);
    }

    [Fact]
    public void PureSellers_ZeroBuyers_ScoresLow()
    {
        // 0 buyers, 5 sellers: netScore=0.5+ln(1/6)/4×√(5/6)≈0.091 → leaf=9.1;
        // cluster returns null (0 buyers) — triggers 45% coverage penalty.
        // WeightedScore = 9.1×(1−0.45^1.5) ≈ 6.4  (low, not zero)
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = 0,
                InsiderSellCount3M = 5,
                InsiderBuyersCount3M = 0,
                InsiderSellersCount3M = 5,
            },
        };

        Dimension(data).Should().HaveValue();
        Dimension(data)!.Value.Should().BeLessThan(15.0);
    }

    [Fact]
    public void SellPenalty_SellersReduceScore()
    {
        // 3 buyers only vs 3 buyers + 3 sellers
        var noSells = DataWithBuyers(buyers: 3, buys: 3);
        var withSells = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = 3, InsiderSellCount3M = 3,
                InsiderBuyersCount3M = 3, InsiderSellersCount3M = 3,
            },
        };

        Dimension(noSells)!.Value.Should().BeGreaterThan(Dimension(withSells)!.Value);
    }

    [Fact]
    public void Coverage_MoreTransactions_ScoresHigherThanSameRatioFewer()
    {
        // Same ratio (all buyers) but different total transaction count
        var thin = DataWithBuyers(buyers: 1, buys: 1);   // coverage=sqrt(1/6)=0.408
        var thick = DataWithBuyers(buyers: 6, buys: 6);  // coverage=sqrt(6/6)=1.0

        Dimension(thick)!.Value.Should().BeGreaterThan(Dimension(thin)!.Value);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "InsiderActivity")?.Score;

    private static StockAnalysisData DataWithBuyers(int buyers, int buys) =>
        new()
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InsiderBuyCount3M = buys,
                InsiderSellCount3M = 0,
                InsiderBuyersCount3M = buyers,
                InsiderSellersCount3M = 0,
            },
        };
}
