using FluentAssertions;
using SignalForge.Infrastructure.Reference;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Reference;

public sealed class MassiveTickerDetailsParserTests
{
    private const string Valid = """
        {"status":"OK","results":{"ticker":"EX.A","name":"Example Class A","primary_exchange":"XNAS","type":"CS","active":true,"cik":"1234567890","share_class_figi":"FIGI123","sic_code":"7370","sic_description":"Software"}}
        """;

    [Fact]
    public void Parse_ValidCurrentSecurity_PreservesSourceFieldsWithoutTreatingNameAsIssuerName()
    {
        var result = MassiveTickerDetailsParser.Parse(Valid, "EX.A");

        result.Ticker.Should().Be("EX.A");
        result.SecurityName.Should().Be("Example Class A");
        result.Exchange.Should().Be("XNAS");
        result.IssuerCik.Should().Be("1234567890");
        result.ShareClassFigi.Should().Be("FIGI123");
        result.SicCode.Should().Be("7370");
    }

    [Fact]
    public void Parse_MissingOptionalIdentifiers_PreservesUnknowns()
    {
        const string json = """{"status":"OK","results":{"ticker":"EX","name":"Example","primary_exchange":"XNAS","type":"CS","active":true}}""";

        var result = MassiveTickerDetailsParser.Parse(json, "EX");

        result.IssuerCik.Should().BeNull();
        result.ShareClassFigi.Should().BeNull();
        result.SicCode.Should().BeNull();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"status\":\"ERROR\"}")]
    [InlineData("{\"status\":\"OK\",\"results\":{\"ticker\":\"EX.A\",\"type\":\"CS\",\"active\":false}}")]
    [InlineData("{\"status\":\"OK\",\"results\":{\"ticker\":\"EX.A\",\"type\":\"ETF\",\"active\":true}}")]
    [InlineData("{\"status\":\"OK\",\"results\":{\"ticker\":\"OTHER\",\"type\":\"CS\",\"active\":true}}")]
    [InlineData("{\"status\":\"OK\",\"results\":{\"ticker\":\"EX.A\",\"name\":\"Example\",\"type\":\"CS\",\"active\":true}}")]
    public void Parse_InvalidOrMismatchedResponse_RejectsRatherThanInventingEvidence(string json)
    {
        var action = () => MassiveTickerDetailsParser.Parse(json, "EX.A");

        action.Should().Throw<FormatException>();
    }
}
