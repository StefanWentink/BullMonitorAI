using FluentAssertions;
using SignalForge.Infrastructure.Finra;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Finra;

public sealed class FinraPublicationScheduleTests
{
    [Theory]
    [InlineData(2026, 1, 5, 23)]
    [InlineData(2026, 7, 6, 22)]
    [InlineData(2026, 11, 2, 23)]
    public void GetEarliestAttempt_DifferentSeasons_UsesEasternTime(int year, int month, int day, int expectedUtcHour)
    {
        var date = new DateOnly(year, month, day);

        var result = FinraPublicationSchedule.GetEarliestAttempt(date);

        result.Should().Be(new DateTimeOffset(year, month, day, expectedUtcHour, 0, 0, TimeSpan.Zero));
    }
}
