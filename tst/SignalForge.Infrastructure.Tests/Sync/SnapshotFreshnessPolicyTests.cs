using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotFreshnessPolicyTests
{
    private static readonly SnapshotCheckScope QuarterlyValues = new("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
    private static readonly DateTimeOffset SuccessAt = new(2026, 12, 24, 8, 0, 0, TimeSpan.FromHours(-5));

    [Fact]
    public void GetNextDueAt_UsesConfiguredIntervalAndPreservesInstant()
    {
        var policy = new SnapshotFreshnessPolicy("source-a", "quarterly-financials", TimeSpan.FromHours(12));

        var nextDueAt = policy.GetNextDueAt(QuarterlyValues, SuccessAt);

        nextDueAt.Should().Be(SuccessAt.AddHours(12));
        nextDueAt.Offset.Should().Be(SuccessAt.Offset);
    }

    [Fact]
    public void GetNextDueAt_DoesNotAssumeQuarterlyReportingMeansQuarterlyRefresh()
    {
        var dailyCheckPolicy = new SnapshotFreshnessPolicy("source-a", "quarterly-financials", TimeSpan.FromHours(8));

        var nextDueAt = dailyCheckPolicy.GetNextDueAt(QuarterlyValues, SuccessAt);

        nextDueAt.Should().Be(SuccessAt.AddHours(8));
    }

    [Fact]
    public void GetNextDueAt_MismatchedSourceOrDataset_RejectsPolicy()
    {
        var sourcePolicy = new SnapshotFreshnessPolicy("source-b", "quarterly-financials", TimeSpan.FromHours(12));
        var datasetPolicy = new SnapshotFreshnessPolicy("source-a", "annual-financials", TimeSpan.FromHours(12));
        var sourceAction = () => sourcePolicy.GetNextDueAt(QuarterlyValues, SuccessAt);
        var datasetAction = () => datasetPolicy.GetNextDueAt(QuarterlyValues, SuccessAt);

        sourceAction.Should().Throw<ArgumentException>();
        datasetAction.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveRefreshInterval_RejectsPolicy(int seconds)
    {
        var action = () => new SnapshotFreshnessPolicy("source-a", "quarterly-financials", TimeSpan.FromSeconds(seconds));

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Constructor_MissingSourceOrDataset_RejectsPolicy()
    {
        var missingSource = () => new SnapshotFreshnessPolicy(" ", "quarterly-financials", TimeSpan.FromHours(1));
        var missingDataset = () => new SnapshotFreshnessPolicy("source-a", "", TimeSpan.FromHours(1));

        missingSource.Should().Throw<ArgumentException>();
        missingDataset.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetNextDueAt_IntervalBeyondMaximumDate_ThrowsClearRangeError()
    {
        var policy = new SnapshotFreshnessPolicy("source-a", "quarterly-financials", TimeSpan.FromHours(1));
        var action = () => policy.GetNextDueAt(QuarterlyValues, DateTimeOffset.MaxValue);

        action.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("lastSuccessfulCheckAt")
            .WithMessage("*supported date range*");
    }
}
