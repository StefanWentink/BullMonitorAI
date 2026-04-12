using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.TipRanks.Tests.Mappings;

/// <summary>
/// Unit tests for <see cref="TipRanksRatingExtensions.ToConsensusHistory"/>.
/// Verifies that both the All-analyst series (IsTopAnalysts=false) and the
/// Best-analyst series (IsTopAnalysts=true) are emitted, that each entry's
/// counts and label map correctly, and that the startDate filter works.
/// </summary>
public sealed class TipRanksConsensusHistoryMappingTests
{
    private const string Symbol = "MSFT";

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static TipRanksConsensusSnapshotDto MakeSnap(
        string date, int buy = 10, int hold = 4, int sell = 2, string id = "moderateBuy")
        => new() { Date = date, Buy = buy, Hold = hold, Sell = sell, Id = id };

    private static TipRanksPayloadModelsDto BuildModels(
        List<TipRanksConsensusSnapshotDto>? all = null,
        List<TipRanksConsensusSnapshotDto>? best = null)
        => new()
        {
            StocksExtra =
            [
                new TipRanksStockExtraDto
                {
                    Ticker = Symbol,
                    Analysts = new TipRanksStockExtraAnalystsDto
                    {
                        Consensus = new TipRanksConsensusHistoryDto
                        {
                            Month = new TipRanksConsensusSeriesDto
                            {
                                All  = all,
                                Best = best,
                            },
                        },
                    },
                },
            ],
        };

    // ── IsTopAnalysts discriminator ───────────────────────────────────────────

    [Fact]
    public void ToConsensusHistory_AllSeries_HasIsTopAnalystsFalse()
    {
        var models = BuildModels(
            all:  [MakeSnap("2025-01-01"), MakeSnap("2025-02-01")],
            best: null);

        var result = models.ToConsensusHistory(Symbol, null);

        result.Should().HaveCount(2);
        result.Should().OnlyContain(s => s.IsTopAnalysts == false);
    }

    [Fact]
    public void ToConsensusHistory_BestSeries_HasIsTopAnalystsTrue()
    {
        var models = BuildModels(
            all:  null,
            best: [MakeSnap("2025-01-01"), MakeSnap("2025-02-01")]);

        var result = models.ToConsensusHistory(Symbol, null);

        result.Should().HaveCount(2);
        result.Should().OnlyContain(s => s.IsTopAnalysts == true);
    }

    [Fact]
    public void ToConsensusHistory_BothSeries_EmitsCombinedCount()
    {
        var models = BuildModels(
            all:  [MakeSnap("2025-01-01"), MakeSnap("2025-02-01"), MakeSnap("2025-03-01")],
            best: [MakeSnap("2025-01-01"), MakeSnap("2025-02-01")]);

        var result = models.ToConsensusHistory(Symbol, null);

        result.Should().HaveCount(5);
        result.Count(s => !s.IsTopAnalysts).Should().Be(3);
        result.Count(s => s.IsTopAnalysts).Should().Be(2);
    }

    // ── Field mapping ─────────────────────────────────────────────────────────

    [Fact]
    public void ToConsensusHistory_AllEntry_MapsCountsAndLabel()
    {
        var models = BuildModels(
            all: [MakeSnap("2025-03-15", buy: 12, hold: 5, sell: 3, id: "moderateBuy")]);

        var entry = models.ToConsensusHistory(Symbol, null).Single(s => !s.IsTopAnalysts);

        entry.Buy.Should().Be(12);
        entry.Hold.Should().Be(5);
        entry.Sell.Should().Be(3);
        entry.ConsensusRating.Should().Be("Moderate Buy");
        entry.Date.Should().Be(new DateTime(2025, 3, 15));
    }

    [Theory]
    [InlineData("strongBuy",    "Strong Buy")]
    [InlineData("moderateBuy",  "Moderate Buy")]
    [InlineData("hold",         "Hold")]
    [InlineData("moderateSell", "Moderate Sell")]
    [InlineData("strongSell",   "Strong Sell")]
    public void ToConsensusHistory_ConsensusId_NormalisedToHumanLabel(string apiId, string expected)
    {
        var models = BuildModels(all: [MakeSnap("2025-01-01", id: apiId)]);

        var result = models.ToConsensusHistory(Symbol, null);

        result.Single().ConsensusRating.Should().Be(expected);
    }

    // ── startDate filter ──────────────────────────────────────────────────────

    [Fact]
    public void ToConsensusHistory_StartDateFilter_ExcludesOlderEntries()
    {
        var models = BuildModels(
            all: [
                MakeSnap("2024-06-01"),
                MakeSnap("2025-01-01"),
                MakeSnap("2025-04-01"),
            ]);

        var result = models.ToConsensusHistory(Symbol, new DateTime(2025, 1, 1));

        result.Should().HaveCount(2);
        result.Should().OnlyContain(s => s.Date >= new DateTime(2025, 1, 1));
    }

    // ── Edge cases ────────────────────────────────────────────────────────────

    [Fact]
    public void ToConsensusHistory_UnparsableDateEntry_IsSkipped()
    {
        var models = BuildModels(
            all: [
                new TipRanksConsensusSnapshotDto { Date = "not-a-date", Buy = 5, Hold = 2, Sell = 1 },
                MakeSnap("2025-05-01"),
            ]);

        var result = models.ToConsensusHistory(Symbol, null);

        result.Should().ContainSingle();
        result[0].Date.Should().Be(new DateTime(2025, 5, 1));
    }

    [Fact]
    public void ToConsensusHistory_BothSeriesNull_ReturnsEmpty()
    {
        var models = BuildModels(all: null, best: null);

        models.ToConsensusHistory(Symbol, null).Should().BeEmpty();
    }

    [Fact]
    public void ToConsensusHistory_NoStocksExtra_ReturnsEmpty()
    {
        var models = new TipRanksPayloadModelsDto { StocksExtra = null };

        models.ToConsensusHistory(Symbol, null).Should().BeEmpty();
    }

    [Fact]
    public void ToConsensusHistory_DifferentTickerInStocksExtra_ReturnsEmpty()
    {
        var models = BuildModels(all: [MakeSnap("2025-01-01")]);
        // Replace ticker with a different symbol
        models.StocksExtra![0] = new TipRanksStockExtraDto
        {
            Ticker = "AAPL",
            Analysts = models.StocksExtra[0].Analysts,
        };

        models.ToConsensusHistory(Symbol, null).Should().BeEmpty();
    }
}
