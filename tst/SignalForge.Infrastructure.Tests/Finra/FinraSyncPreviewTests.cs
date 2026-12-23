using FluentAssertions;
using SignalForge.Infrastructure.Finra;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Finra;

public sealed class FinraSyncPreviewTests
{
    private static readonly DateTimeOffset AfterDates = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Build_InteriorGap_OnlyAttemptsMissingWeekday()
    {
        var friday = new DateOnly(2026, 12, 18);
        var monday = new DateOnly(2026, 12, 21);
        var tuesday = new DateOnly(2026, 12, 22);

        var preview = FinraSyncPreview.Build(friday, tuesday, [friday, tuesday], AfterDates);

        preview.AlreadyImportedDates.Should().Equal(friday, tuesday);
        preview.DatesToAttempt.Should().Equal(monday);
    }

    [Fact]
    public void Build_AllWeekdaysImported_DoesNotPlanAnyRequests()
    {
        var friday = new DateOnly(2026, 12, 18);
        var monday = new DateOnly(2026, 12, 21);

        var preview = FinraSyncPreview.Build(friday, monday, [friday, friday, monday], AfterDates);

        preview.AlreadyImportedDates.Should().Equal(friday, monday);
        preview.DatesToAttempt.Should().BeEmpty();
    }

    [Fact]
    public void Build_HolidayWithoutFile_RemainsAnAttemptRatherThanAssumedEmpty()
    {
        var christmas = new DateOnly(2026, 12, 25);

        var preview = FinraSyncPreview.Build(christmas, christmas, [], AfterDates);

        preview.DatesToAttempt.Should().Equal(christmas);
        preview.AlreadyImportedDates.Should().BeEmpty();
    }

    [Fact]
    public void Build_WeekendOnly_DoesNotPlanAnyRequests()
    {
        var preview = FinraSyncPreview.Build(new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 20), [], AfterDates);

        preview.DatesToAttempt.Should().BeEmpty();
        preview.AlreadyImportedDates.Should().BeEmpty();
    }

    [Fact]
    public void Build_MissingBeforeScheduledCheck_ReportsWaitingWithoutAttempting()
    {
        var date = new DateOnly(2026, 12, 23);
        var now = new DateTimeOffset(2026, 12, 23, 22, 59, 59, TimeSpan.Zero);

        var preview = FinraSyncPreview.Build(date, date, [], now);

        preview.AlreadyImportedDates.Should().BeEmpty();
        preview.DatesToAttempt.Should().BeEmpty();
        preview.DeferredDates.Should().ContainSingle()
            .Which.Should().Be(new SignalForge.Application.Sync.DeferredSyncDate(date, new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Build_StoredBeforeScheduledCheck_ReportsStoredInsteadOfWaiting()
    {
        var date = new DateOnly(2026, 12, 23);
        var preview = FinraSyncPreview.Build(date, date, [date], new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

        preview.AlreadyImportedDates.Should().Equal(date);
        preview.DeferredDates.Should().BeEmpty();
        preview.DatesToAttempt.Should().BeEmpty();
    }
}
