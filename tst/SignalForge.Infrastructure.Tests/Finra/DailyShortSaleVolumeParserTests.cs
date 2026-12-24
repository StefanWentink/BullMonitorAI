using FluentAssertions;
using SignalForge.Infrastructure.Finra;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Finra;

public sealed class DailyShortSaleVolumeParserTests
{
    private const string Header = "Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market";
    private static readonly DateOnly TradeDate = new(2026, 12, 18);

    [Fact]
    public void Parse_FractionalAndIntegerVolumes_ReturnsExactRecords()
    {
        using var reader = new StringReader($"{Header}\n20261218|MSFT|5111164.931577|7271|11754391.943049|B,Q,N\n20261218|AAPL|10|2|50|Q\n2\n");

        var result = DailyShortSaleVolumeParser.Parse(reader, TradeDate);

        result.Should().Equal(
            new DailyShortSaleVolume(TradeDate, "MSFT", 5111164.931577m, 7271m, 11754391.943049m, "B,Q,N"),
            new DailyShortSaleVolume(TradeDate, "AAPL", 10m, 2m, 50m, "Q"));
    }

    [Fact]
    public void Parse_ExactStorageBoundariesAndTrailingZeros_PreservesVolumes()
    {
        using var reader = new StringReader($"{Header}\n20261218|MSFT|9999999999999999999999.999999|0.000001000|1.230000000|Q\n1\n");

        var result = DailyShortSaleVolumeParser.Parse(reader, TradeDate);

        result.Should().Equal(new DailyShortSaleVolume(TradeDate, "MSFT", 9999999999999999999999.999999m, 0.000001m, 1.23m, "Q"));
    }

    [Theory]
    [InlineData("0.0000001", "0", "20")]
    [InlineData("10", "0.1234567", "20")]
    [InlineData("10", "0", "20.0000001")]
    [InlineData("10000000000000000000000", "0", "20")]
    [InlineData("10", "10000000000000000000000", "20")]
    [InlineData("10", "0", "10000000000000000000000")]
    [InlineData("0.000000000000000000000000000001", "0", "20")]
    public void Parse_VolumeOutsideExactStoragePrecision_RejectsFile(string shortVolume, string exemptVolume, string totalVolume)
    {
        using var reader = new StringReader($"{Header}\n20261218|MSFT|{shortVolume}|{exemptVolume}|{totalVolume}|Q\n1\n");

        var action = () => DailyShortSaleVolumeParser.Parse(reader, TradeDate);

        action.Should().Throw<FormatException>().WithMessage("*line 2*2026-12-18*");
    }

    [Fact]
    public void Parse_ValidEmptyFile_ReturnsEmptyCollection()
    {
        using var reader = new StringReader($"{Header}\n0\n");

        var result = DailyShortSaleVolumeParser.Parse(reader, TradeDate);

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineData("wrong header\n0\n")]
    [InlineData(Header + "\n20261218|MSFT|10|0|20|Q\n")]
    [InlineData(Header + "\n20261218|MSFT|10|0|20|Q\n2\n")]
    [InlineData(Header + "\n0\nextra\n")]
    [InlineData(Header + "\n20261217|MSFT|10|0|20|Q\n1\n")]
    [InlineData(Header + "\n20261218||10|0|20|Q\n1\n")]
    [InlineData(Header + "\n20261218|MSFT|-1|0|20|Q\n1\n")]
    [InlineData(Header + "\n20261218|MSFT|not-a-number|0|20|Q\n1\n")]
    [InlineData(Header + "\n20261218|MSFT|10|0|20|\n1\n")]
    public void Parse_InvalidOrIncompleteFile_ThrowsFormatException(string content)
    {
        using var reader = new StringReader(content);

        var action = () => DailyShortSaleVolumeParser.Parse(reader, TradeDate);

        action.Should().Throw<FormatException>();
    }

    [Fact]
    public void Parse_CancelledToken_ThrowsOperationCanceledException()
    {
        using var reader = new StringReader($"{Header}\n0\n");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var action = () => DailyShortSaleVolumeParser.Parse(reader, TradeDate, cancellation.Token);

        action.Should().Throw<OperationCanceledException>();
    }
}
