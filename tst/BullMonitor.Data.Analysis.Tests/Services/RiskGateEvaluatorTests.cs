using BullMonitor.Data.Analysis.Models;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Services;

public class RiskGateEvaluatorTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    [Fact]
    public void Evaluate_NoData_IsGo()
    {
        var result = RiskGateEvaluator.Evaluate(Input());

        result.Verdict.Should().Be(RiskVerdict.Go);
        result.Flags.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_CalmLargeStock_IsGo()
    {
        var result = RiskGateEvaluator.Evaluate(Input(
            earnings: Today.AddDays(60), price: 100m, atr: 2m, beta: 1.0,
            marketCap: 50_000_000_000m, avgVolume: 5_000_000, sma200: 0.10));

        result.Verdict.Should().Be(RiskVerdict.Go);
    }

    [Theory]
    [InlineData(1, RiskVerdict.Avoid)]
    [InlineData(10, RiskVerdict.Caution)]
    [InlineData(30, RiskVerdict.Go)]
    public void Evaluate_Earnings_ByDistance(int days, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(earnings: Today.AddDays(days))).Verdict.Should().Be(expected);
    }

    [Fact]
    public void Evaluate_EarningsInPast_NoFlag()
    {
        RiskGateEvaluator.Evaluate(Input(earnings: Today.AddDays(-2))).Verdict.Should().Be(RiskVerdict.Go);
    }

    [Theory]
    [InlineData(5.0, RiskVerdict.Avoid)]
    [InlineData(4.0, RiskVerdict.Caution)]
    [InlineData(2.0, RiskVerdict.Go)]
    public void Evaluate_DailySwings(double atr, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(price: 75m, atr: (decimal)atr)).Verdict.Should().Be(expected);
    }

    [Theory]
    [InlineData(2.4, RiskVerdict.Avoid)]
    [InlineData(1.7, RiskVerdict.Caution)]
    [InlineData(1.1, RiskVerdict.Go)]
    public void Evaluate_Beta(double beta, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(beta: beta)).Verdict.Should().Be(expected);
    }

    [Theory]
    [InlineData(100_000_000, RiskVerdict.Avoid)]
    [InlineData(1_000_000_000, RiskVerdict.Caution)]
    [InlineData(10_000_000_000, RiskVerdict.Go)]
    public void Evaluate_CompanySize(long marketCap, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(marketCap: marketCap)).Verdict.Should().Be(expected);
    }

    [Theory]
    [InlineData(10_000, RiskVerdict.Avoid)]
    [InlineData(100_000, RiskVerdict.Caution)]
    [InlineData(1_000_000, RiskVerdict.Go)]
    public void Evaluate_Liquidity_PriceTen(long avgVolume, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(price: 10m, avgVolume: avgVolume)).Verdict.Should().Be(expected);
    }

    [Theory]
    [InlineData(-0.25, RiskVerdict.Avoid)]
    [InlineData(-0.05, RiskVerdict.Caution)]
    [InlineData(0.05, RiskVerdict.Go)]
    public void Evaluate_Trend(double sma200, RiskVerdict expected)
    {
        RiskGateEvaluator.Evaluate(Input(sma200: sma200)).Verdict.Should().Be(expected);
    }

    [Fact]
    public void Evaluate_MultipleFlags_WorstWinsAndSortedBySeverity()
    {
        var result = RiskGateEvaluator.Evaluate(Input(earnings: Today.AddDays(10), beta: 2.5));

        result.Verdict.Should().Be(RiskVerdict.Avoid);
        result.Flags.Select(f => f.Key).Should().ContainInOrder("Market", "Earnings");
    }

    [Fact]
    public void Evaluate_Explanations_ArePlainLanguage()
    {
        var result = RiskGateEvaluator.Evaluate(Input(earnings: Today.AddDays(5)));

        result.Flags.Single().Explanation.Should().Contain("in 5 days");
        result.Headline.Should().Contain("1 thing");
    }

    [Fact]
    public void Evaluate_NoFlags_IsLevelOneLow()
    {
        var result = RiskGateEvaluator.Evaluate(Input());

        result.Level.Should().Be(1);
        result.Label.Should().Be("Low");
    }

    [Theory]
    [InlineData(14, 2)]
    [InlineData(1, 4)]
    public void Evaluate_Level_FollowsEarningsDistance(int days, int expectedLevel)
    {
        RiskGateEvaluator.Evaluate(Input(earnings: Today.AddDays(days))).Level.Should().Be(expectedLevel);
    }

    [Fact]
    public void Evaluate_Level_IncreasesAsBetaRises()
    {
        var mild = RiskGateEvaluator.Evaluate(Input(beta: 1.55)).Level;
        var strong = RiskGateEvaluator.Evaluate(Input(beta: 1.95)).Level;
        var extreme = RiskGateEvaluator.Evaluate(Input(beta: 3.5)).Level;

        mild.Should().BeLessThan(strong);
        strong.Should().BeLessThan(extreme);
        extreme.Should().Be(5);
    }

    [Fact]
    public void Evaluate_Level_AlwaysAgreesWithVerdict()
    {
        var caution = RiskGateEvaluator.Evaluate(Input(
            earnings: Today.AddDays(5), price: 100m, atr: 5.5m, beta: 1.9, sma200: -0.10, marketCap: 1_000_000_000m));

        caution.Verdict.Should().Be(RiskVerdict.Caution);
        caution.Level.Should().BeInRange(2, 3);

        var avoid = RiskGateEvaluator.Evaluate(Input(beta: 2.0));

        avoid.Verdict.Should().Be(RiskVerdict.Avoid);
        avoid.Level.Should().BeInRange(4, 5);
    }

    private static RiskGateInput Input(
        DateOnly? earnings = null,
        decimal? price = null,
        decimal? atr = null,
        double? beta = null,
        decimal? marketCap = null,
        long? avgVolume = null,
        double? sma200 = null)
        => new(Today, earnings, price, atr, beta, marketCap, avgVolume, sma200);
}
