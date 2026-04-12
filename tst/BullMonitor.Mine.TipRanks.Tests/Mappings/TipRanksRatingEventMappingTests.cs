using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.TipRanks.Tests.Mappings;

/// <summary>
/// Unit tests for <see cref="TipRanksRatingExtensions.ToRatingEvents"/> and
/// <see cref="TipRanksInsiderExtensions.ToInsiderTransactionRecords"/>.
/// </summary>
public sealed class TipRanksRatingEventMappingTests
{
    private const string Symbol = "AAPL";

    // ── ToRatingEvents ────────────────────────────────────────────────────────

    [Fact]
    public void ToRatingEvents_MapsExternalIdFromRatingDtoId()
    {
        var models = BuildModelsWithRating("rating-001", "buy");

        var events = models.ToRatingEvents(Symbol, null);

        events.Should().ContainSingle();
        events[0].ExternalId.Should().Be("rating-001");
    }

    [Fact]
    public void ToRatingEvents_SkipsRatingsWithNullOrEmptyPosition()
    {
        var models = BuildModelsWithRating("r-null", null);

        var events = models.ToRatingEvents(Symbol, null);

        events.Should().BeEmpty();
    }

    [Fact]
    public void ToRatingEvents_MapsAnalystFirmAndNameFromExpertLookup()
    {
        var models = new TipRanksPayloadModelsDto
        {
            Ratings =
            [
                new TipRanksRatingDto
                {
                    Id       = "r-1",
                    Date     = "2025-03-15T00:00:00",
                    Position = "buy",
                    Action   = "upgraded",
                    Expert   = new TipRanksRatingExpertRefDto { Uid = "expert-1" },
                },
            ],
            Experts =
            [
                new TipRanksExpertDto
                {
                    Uid       = "expert-1",
                    Name      = "Jane Smith",
                    Firm      = "Goldman",
                    Rank      = new TipRanksRankValueDto { Value = 42 },
                    AvgReturn = 0.18,
                    Distribution = new TipRanksDistributionDto { RatioGood = 0.75 },
                },
            ],
            Stocks = [new TipRanksStockPayloadDto { Ticker = Symbol }],
        };

        var events = models.ToRatingEvents(Symbol, null);

        events.Should().ContainSingle();
        var e = events[0];
        e.AnalystFirm.Should().Be("Goldman");
        e.AnalystName.Should().Be("Jane Smith");
        e.AnalystRank.Should().Be(42);
        e.AnalystAvgReturn.Should().Be(0.18);
        e.AnalystSuccessRate.Should().Be(0.75);
    }

    [Fact]
    public void ToRatingEvents_MapsPriceTargetAndPreviousPriceTarget()
    {
        var models = new TipRanksPayloadModelsDto
        {
            Ratings =
            [
                new TipRanksRatingDto
                {
                    Id              = "r-pt",
                    Date            = "2025-04-01T00:00:00",
                    Position        = "hold",
                    Action          = "reiterated",
                    PriceTarget     = new TipRanksPriceValueDto { Value = 195m },
                    OldPriceTarget  = new TipRanksPriceValueDto { Value = 180m },
                },
            ],
            Stocks = [new TipRanksStockPayloadDto { Ticker = Symbol }],
        };

        var events = models.ToRatingEvents(Symbol, null);

        events[0].PriceTarget.Should().Be(195m);
        events[0].PreviousPriceTarget.Should().Be(180m);
    }

    [Fact]
    public void ToRatingEvents_StartDateFilter_ExcludesOlderEvents()
    {
        var models = new TipRanksPayloadModelsDto
        {
            Ratings =
            [
                new TipRanksRatingDto { Id = "old", Date = "2024-01-01", Position = "buy" },
                new TipRanksRatingDto { Id = "new", Date = "2025-06-01", Position = "buy" },
            ],
            Stocks = [new TipRanksStockPayloadDto { Ticker = Symbol }],
        };

        var events = models.ToRatingEvents(Symbol, new DateTime(2025, 1, 1));

        events.Should().ContainSingle();
        events[0].ExternalId.Should().Be("new");
    }

    [Fact]
    public void ToRatingEvents_EmptyRatings_ReturnsEmpty()
    {
        var models = new TipRanksPayloadModelsDto
        {
            Ratings = [],
            Stocks  = [new TipRanksStockPayloadDto { Ticker = Symbol }],
        };

        models.ToRatingEvents(Symbol, null).Should().BeEmpty();
    }

    // ── ToInsiderTransactionRecords ───────────────────────────────────────────

    [Fact]
    public void ToInsiderTransactionRecords_MapsExternalIdAndFields()
    {
        var ratings = new List<TipRanksRatingDto>
        {
            new()
            {
                Id     = "txn-99",
                Date   = "2025-02-14T00:00:00",
                Action = "informativeBuy",
                Expert = new TipRanksRatingExpertRefDto { Uid = "e1" },
                Holding = new TipRanksRatingHoldingDto { Description = "buy", Shares = 5_000L },
            },
        };

        var experts = new Dictionary<string, TipRanksExpertDto>
        {
            ["e1"] = new TipRanksExpertDto { Uid = "e1", Name = "John CEO", Role = "Officer" },
        };

        var records = ratings.ToInsiderTransactionRecords(Symbol, experts);

        records.Should().ContainSingle();
        var r = records[0];
        r.ExternalId.Should().Be("txn-99");
        r.TransactionType.Should().Be("buy");
        r.SharesAmount.Should().Be(5_000L);
        r.InsiderName.Should().Be("John CEO");
        r.InsiderRole.Should().Be("Officer");
    }

    [Fact]
    public void ToInsiderTransactionRecords_SkipsTransactionsWithNullHolding()
    {
        var ratings = new List<TipRanksRatingDto>
        {
            new() { Id = "t-1", Date = "2025-01-01", Action = "informativeBuy", Holding = null },
        };

        ratings.ToInsiderTransactionRecords(Symbol, []).Should().BeEmpty();
    }

    [Fact]
    public void ToInsiderTransactionRecords_SkipsTransactionsWithUnparsableDate()
    {
        var ratings = new List<TipRanksRatingDto>
        {
            new() { Id = "t-bad", Date = "not-a-date", Holding = new TipRanksRatingHoldingDto { Description = "sell" } },
        };

        ratings.ToInsiderTransactionRecords(Symbol, []).Should().BeEmpty();
    }

    [Fact]
    public void ToInsiderTransactionRecords_NullList_ReturnsEmpty()
    {
        ((List<TipRanksRatingDto>?)null)
            .ToInsiderTransactionRecords(Symbol, [])
            .Should().BeEmpty();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static TipRanksPayloadModelsDto BuildModelsWithRating(string id, string? position)
        => new()
        {
            Ratings =
            [
                new TipRanksRatingDto
                {
                    Id       = id,
                    Date     = "2025-04-01T00:00:00",
                    Position = position,
                    Action   = "reiterated",
                },
            ],
            Stocks = [new TipRanksStockPayloadDto { Ticker = Symbol }],
        };
}
