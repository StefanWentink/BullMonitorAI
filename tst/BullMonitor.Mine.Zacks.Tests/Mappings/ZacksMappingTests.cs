using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Zacks;
using BullMonitor.Mine.Zacks.Dtos;
using BullMonitor.Mine.Zacks.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.Zacks.Tests.Mappings;

/// <summary>
/// Unit tests verifying that <see cref="ZacksQuoteEntryDto"/> maps correctly to
/// <see cref="RatingConsensus"/>, <see cref="RatingEvent"/>, and <see cref="ZacksSnapshotData"/>.
/// Uses representative JSON matching the real Zacks quote-feed API shape — no network calls needed.
/// </summary>
public sealed class ZacksMappingTests
{
    private const string Symbol = "BMY";

    // The real Zacks quote-feed wraps each entry under the ticker key: { "BMY": {...} }
    private static ZacksQuoteEntryDto Deserialize(string entryJson)
    {
        var wrapped = $$"""{"{{Symbol}}":{{entryJson}}}""";
        var dict = JsonSerializer.Deserialize<Dictionary<string, ZacksQuoteEntryDto>>(wrapped)!;
        return dict[Symbol];
    }

    // ── Rank → consensus label ────────────────────────────────────────────────

    [Theory]
    [InlineData("1", "strongBuy", 1, 0, 0)]
    [InlineData("2", "moderateBuy", 1, 0, 0)]
    [InlineData("3", "hold", 0, 1, 0)]
    [InlineData("4", "moderateSell", 0, 0, 1)]
    [InlineData("5", "strongSell", 0, 0, 1)]
    public void ToRatingConsensus_EachRank_MapsToCorrectLabelAndCounts(
        string rank, string expectedLabel, int buy, int hold, int sell)
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = rank };
        var consensus = dto.ToRatingConsensus(Symbol);

        consensus.Should().NotBeNull();
        consensus!.ConsensusRating.Should().Be(expectedLabel);
        consensus.BuyCount.Should().Be(buy);
        consensus.HoldCount.Should().Be(hold);
        consensus.SellCount.Should().Be(sell);
        consensus.Symbol.Should().Be(Symbol);
    }

    [Theory]
    [InlineData("1", "Strong Buy")]
    [InlineData("2", "Buy")]
    [InlineData("3", "Hold")]
    [InlineData("4", "Sell")]
    [InlineData("5", "Strong Sell")]
    public void ToRatingEvent_EachRank_FallsBackToHumanReadableText(string rank, string expectedText)
    {
        // ZacksRankText not set → MapRankText used
        var dto = new ZacksQuoteEntryDto { ZacksRank = rank };
        var ev = dto.ToRatingEvent(Symbol);

        ev.NewRating.Should().Be(expectedText);
    }

    [Fact]
    public void ToRatingEvent_WhenRankTextIsSet_UsesThatValueDirectly()
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = "1", ZacksRankText = "Strong Buy" };
        var ev = dto.ToRatingEvent(Symbol);

        ev.NewRating.Should().Be("Strong Buy");
        ev.AnalystFirm.Should().Be("Zacks Investment Research");
        ev.Action.Should().Be(RatingAction.Reiterated);
        ev.Symbol.Should().Be(Symbol);
    }

    [Fact]
    public void ToRatingConsensus_InvalidRank_ReturnsNull()
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = "N/A" };
        dto.ToRatingConsensus(Symbol).Should().BeNull();
    }

    // ── Snapshot field mapping (full JSON round-trip) ─────────────────────────

    [Fact]
    public void ToSnapshotData_FullEntry_MapsAllFieldsCorrectly()
    {
        const string json = """
            {
              "ticker": "BMY",
              "zacks_rank": "1",
              "zacks_rank_text": "Strong Buy",
              "last": "54.12",
              "previous_close": "53.85",
              "net_change": "0.27",
              "percent_net_change": "0.50",
              "volume": "12345678",
              "pe_f1": "8.23",
              "market_cap": 60000000000,
              "dividend_yield": "5.10",
              "earnings": "2.85",
              "confirmed_reporting_date": "04/30/2026",
              "pre_after_percent_net_change": "-0.15",
              "source": {
                "sungard": {
                  "yrhigh": "62.50",
                  "yrlow": "42.00",
                  "volatility": ".26"
                },
                "bats": {
                  "pre_after_price": "54.20"
                }
              }
            }
            """;

        var dto = Deserialize(json);
        var data = dto.ToSnapshotData(Symbol);

        data.Symbol.Should().Be(Symbol);
        data.ZacksRank.Should().Be(1);
        data.ZacksRankText.Should().Be("Strong Buy");
        data.Last.Should().Be(54.12m);
        data.PreviousClose.Should().Be(53.85m);
        data.Change.Should().Be(0.27m);
        data.ChangePercent.Should().Be(0.50m);
        data.Volume.Should().Be(12_345_678L);
        data.ForwardPeRatio.Should().Be(8.23m);
        data.MarketCap.Should().Be(60_000_000_000m);
        data.DividendYield.Should().Be(0.051m);   // Zacks sends "5.10" as a %; mapping stores fraction
        data.TrailingEps.Should().Be(2.85m);
        data.NextEarningsDate.Should().Be(new DateTime(2026, 4, 30, 0, 0, 0, DateTimeKind.Local));
        data.FiftyTwoWeekHigh.Should().Be(62.50m);
        data.FiftyTwoWeekLow.Should().Be(42.00m);
        data.Volatility.Should().Be(0.26m);
        data.AfterHoursPrice.Should().Be(54.20m);
        data.AfterHoursChangePercent.Should().Be(-0.15m);
    }

    [Fact]
    public void ToSnapshotData_NaStringValues_MapToNull()
    {
        const string json = """
            {
              "zacks_rank": "3",
              "pe_f1": "N/A",
              "earnings": "N/A",
              "dividend_yield": "N/A"
            }
            """;

        var dto = Deserialize(json);
        var data = dto.ToSnapshotData(Symbol);

        data.ForwardPeRatio.Should().BeNull();
        data.TrailingEps.Should().BeNull();
        data.DividendYield.Should().BeNull();
    }

    [Fact]
    public void ToSnapshotData_MarketCapAsJsonString_IsParsed()
    {
        const string json = """{ "zacks_rank": "2", "market_cap": "45000000000" }""";

        var dto = Deserialize(json);
        var data = dto.ToSnapshotData(Symbol);

        data.MarketCap.Should().Be(45_000_000_000m);
    }

    [Fact]
    public void ToSnapshotData_MissingEarningsDate_IsNull()
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = "2" };
        var data = dto.ToSnapshotData(Symbol);

        data.NextEarningsDate.Should().BeNull();
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("3")]
    [InlineData("4")]
    [InlineData("5")]
    public void ToSnapshotData_ValidRank_ZacksRankIsSet(string rank)
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = rank };
        var data = dto.ToSnapshotData(Symbol);

        data.ZacksRank.Should().Be(byte.Parse(rank));
    }

    [Fact]
    public void ToSnapshotData_InvalidRank_ZacksRankIsNull()
    {
        var dto = new ZacksQuoteEntryDto { ZacksRank = "N/A" };
        var data = dto.ToSnapshotData(Symbol);

        data.ZacksRank.Should().BeNull();
    }
}
