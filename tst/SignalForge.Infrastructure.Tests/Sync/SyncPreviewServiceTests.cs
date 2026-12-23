using FluentAssertions;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;
using SignalForge.Infrastructure.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SyncPreviewServiceTests
{
    [Fact]
    public async Task PreviewAsync_InvalidRequest_ReturnsErrorsWithoutOpeningDatabase()
    {
        var reader = new FakeImportedDateReader([]);
        var service = new SyncPreviewService(reader, new FixedTimeProvider());
        var request = new SubmitSyncJobRequest("unknown", new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23));

        var result = await service.PreviewAsync(request, CancellationToken.None);

        result.Preview.Should().BeNull();
        result.Errors.Should().ContainKey(nameof(request.Source));
        reader.Calls.Should().Be(0);
    }

    [Fact]
    public async Task PreviewAsync_FutureEndDate_ReturnsErrorsWithoutOpeningDatabase()
    {
        var reader = new FakeImportedDateReader([]);
        var service = new SyncPreviewService(reader, new FixedTimeProvider());
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24));

        var result = await service.PreviewAsync(request, CancellationToken.None);

        result.Preview.Should().BeNull();
        result.Errors.Should().ContainKey(nameof(request.ToDate));
        reader.Calls.Should().Be(0);
    }

    [Fact]
    public async Task PreviewAsync_ValidRequest_UsesLocalCoverageAndReturnsMissingDates()
    {
        var fromDate = new DateOnly(2026, 12, 21);
        var toDate = new DateOnly(2026, 12, 23);
        using var cancellation = new CancellationTokenSource();
        var reader = new FakeImportedDateReader([fromDate, toDate]);
        var service = new SyncPreviewService(reader, new FixedTimeProvider());
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, fromDate, toDate);

        var result = await service.PreviewAsync(request, cancellation.Token);

        result.Errors.Should().BeEmpty();
        result.Preview.Should().NotBeNull();
        result.Preview!.AlreadyImportedDates.Should().Equal(fromDate, toDate);
        result.Preview.DatesToAttempt.Should().Equal(new DateOnly(2026, 12, 22));
        reader.Calls.Should().Be(1);
        reader.LastRequest.Should().Be((fromDate, toDate, cancellation.Token));
    }

    [Fact]
    public async Task PreviewAsync_MissingCurrentDate_ReturnsScheduledCheckTime()
    {
        var date = new DateOnly(2026, 12, 23);
        var reader = new FakeImportedDateReader([]);
        var service = new SyncPreviewService(reader, new FixedTimeProvider());
        var request = new SubmitSyncJobRequest(SyncSources.FinraDailyShortSaleVolume, date, date);

        var result = await service.PreviewAsync(request, CancellationToken.None);

        result.Errors.Should().BeEmpty();
        result.Preview.Should().NotBeNull();
        result.Preview!.DatesToAttempt.Should().BeEmpty();
        result.Preview.DeferredDates.Should().Equal(new DeferredSyncDate(date, new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero)));
        reader.Calls.Should().Be(1);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeImportedDateReader(IReadOnlyList<DateOnly> Dates) : IFinraImportedDateReader
    {
        public int Calls { get; private set; }
        public (DateOnly FromDate, DateOnly ToDate, CancellationToken Token) LastRequest { get; private set; }

        public Task<IReadOnlyList<DateOnly>> GetAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = (fromDate, toDate, cancellationToken);
            return Task.FromResult(Dates);
        }
    }
}
