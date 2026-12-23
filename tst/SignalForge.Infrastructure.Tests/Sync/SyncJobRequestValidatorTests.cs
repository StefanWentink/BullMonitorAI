using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SyncJobRequestValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 23);

    [Fact]
    public void Validate_ValidRequest_ReturnsNoErrors()
    {
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, new DateOnly(2026, 12, 1), Today);

        SyncJobRequestValidator.Validate(request, Today).Should().BeEmpty();
    }

    [Fact]
    public void Validate_UnknownSource_ReportsSource()
    {
        var request = new SubmitSyncJobRequest("unknown", new DateOnly(2026, 12, 1), Today);

        SyncJobRequestValidator.Validate(request, Today).Should().ContainKey(nameof(SubmitSyncJobRequest.Source));
    }

    [Fact]
    public void Validate_FutureEndDate_ReportsToDate()
    {
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, Today, Today.AddDays(1));

        SyncJobRequestValidator.Validate(request, Today).Should().ContainKey(nameof(SubmitSyncJobRequest.ToDate));
    }

    [Fact]
    public void Validate_StartAfterEnd_ReportsFromDate()
    {
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, Today, Today.AddDays(-1));

        SyncJobRequestValidator.Validate(request, Today).Should().ContainKey(nameof(SubmitSyncJobRequest.FromDate));
    }

    [Fact]
    public void Validate_RangeBeyondMaximum_ReportsToDate()
    {
        var request = new SubmitSyncJobRequest(
            SyncSources.FinraDailyShortSaleVolume,
            Today.AddDays(-SyncJobRequestValidator.MaximumRangeDays),
            Today);

        SyncJobRequestValidator.Validate(request, Today).Should().ContainKey(nameof(SubmitSyncJobRequest.ToDate));
    }

    [Fact]
    public void Validate_StartBeforeEarliestDate_ReportsFromDate()
    {
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, new DateOnly(1999, 12, 31), new DateOnly(2000, 1, 5));

        SyncJobRequestValidator.Validate(request, Today).Should().ContainKey(nameof(SubmitSyncJobRequest.FromDate));
    }

    [Theory]
    [InlineData(2018, 7, 31, false)]
    [InlineData(2018, 8, 1, true)]
    public void Validate_FinraHistoryBoundary_EnforcesDocumentedEarliestDate(int year, int month, int day, bool valid)
    {
        var date = new DateOnly(year, month, day);
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, date, date);

        var errors = SyncJobRequestValidator.Validate(request, Today);

        if (valid)
        {
            errors.Should().BeEmpty();
        }
        else
        {
            errors[nameof(request.FromDate)].Should().ContainSingle().Which.Should().Contain("2018-08-01");
        }
    }
}
