using System.Net;
using FluentAssertions;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Finra;

public sealed class FinraSyncJobTests
{
    private static readonly DateOnly Monday = new(2026, 12, 21);
    private static readonly DateOnly Tuesday = new(2026, 12, 22);
    private static readonly DateOnly Wednesday = new(2026, 12, 23);
    private static readonly TimeProvider AfterDates = new FixedTimeProvider(new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task RunAsync_QueuedRangeBeforeSourceHistory_FailsWithoutProviderRequest()
    {
        var store = new FakeStore([]);
        var client = new FakeClient();
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var result = await job.RunAsync(CreateJob(new DateOnly(2018, 7, 31), new DateOnly(2018, 8, 1)), CancellationToken.None);

        result.Status.Should().Be(SyncJobStatus.Failed);
        result.ErrorCode.Should().Be("InvalidJobRequest");
        result.ErrorMessage.Should().Contain("2018-08-01");
        client.Requests.Should().BeEmpty();
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_QueuedReversedRange_FailsWithoutProviderRequest()
    {
        var store = new FakeStore([]);
        var client = new FakeClient();
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var result = await job.RunAsync(CreateJob(Tuesday, Monday), CancellationToken.None);

        result.Status.Should().Be(SyncJobStatus.Failed);
        result.ErrorCode.Should().Be("InvalidJobRequest");
        result.ErrorMessage.Should().Contain("must not be after");
        client.Requests.Should().BeEmpty();
        progress.Completed.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_AllDatesAlreadyImported_MakesNoProviderRequests()
    {
        var store = new FakeStore([Monday, Tuesday]);
        var client = new FakeClient();
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var outcome = await job.RunAsync(CreateJob(Monday, Tuesday), CancellationToken.None);

        outcome.Status.Should().Be(SyncJobStatus.Completed);
        outcome.Stage.Should().Contain("already present 2");
        client.Requests.Should().BeEmpty();
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0, 1, 2);
    }

    [Fact]
    public async Task RunAsync_InteriorGapThenRepeatedSync_DownloadsOnlyMissingDateOnce()
    {
        var store = new FakeStore([Monday, Wednesday]);
        var client = new FakeClient();
        var job = new FinraSyncJob(store, client, new FakeProgress(), AfterDates);
        var request = CreateJob(Monday, Wednesday);

        var first = await job.RunAsync(request, CancellationToken.None);
        var second = await job.RunAsync(request, CancellationToken.None);

        first.Status.Should().Be(SyncJobStatus.Completed);
        second.Status.Should().Be(SyncJobStatus.Completed);
        client.Requests.Should().Equal(Tuesday);
        store.SavedDates.Should().Equal(Tuesday);
        second.Stage.Should().Contain("already present 3");
    }

    [Fact]
    public async Task RunAsync_UnavailableDate_StopsWithoutSavingOrRequestingLaterDates()
    {
        var store = new FakeStore([Monday]);
        var client = new FakeClient { Failure = new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden) };
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var action = () => job.RunAsync(CreateJob(Monday, Wednesday), CancellationToken.None);

        var exception = await action.Should().ThrowAsync<HttpRequestException>();
        exception.Which.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        client.Requests.Should().Equal(Tuesday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0, 1);
    }

    [Fact]
    public async Task RunAsync_InvalidSourceData_DoesNotSaveOrMarkDateComplete()
    {
        var store = new FakeStore([]);
        var client = new FakeClient { Content = "invalid data" };
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var action = () => job.RunAsync(CreateJob(Monday, Monday), CancellationToken.None);

        await action.Should().ThrowAsync<FormatException>();
        client.Requests.Should().Equal(Monday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0);
    }

    [Fact]
    public async Task RunAsync_UnrepresentableVolume_DoesNotSaveOrMarkDateComplete()
    {
        var store = new FakeStore([]);
        var client = new FakeClient { Content = "Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market\n20261221|MSFT|0.0000001|0|20|Q\n1\n" };
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var action = () => job.RunAsync(CreateJob(Monday, Monday), CancellationToken.None);

        await action.Should().ThrowAsync<FormatException>().WithMessage("*line 2*2026-12-21*");
        client.Requests.Should().Equal(Monday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0);
    }

    [Fact]
    public async Task RunAsync_ClientRejectsInvalidEncoding_DoesNotSaveOrMarkDateComplete()
    {
        var store = new FakeStore([]);
        var client = new FakeClient { Failure = new FormatException("Invalid UTF-8") };
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var action = () => job.RunAsync(CreateJob(Monday, Monday), CancellationToken.None);

        await action.Should().ThrowAsync<FormatException>().WithMessage("Invalid UTF-8");
        client.Requests.Should().Equal(Monday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0);
    }

    [Fact]
    public async Task RunAsync_EmptyFile_DoesNotMarkDateCompleteAndCanRetry()
    {
        var store = new FakeStore([]);
        var client = new FakeClient { Content = "Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market\n0\n" };
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);
        var request = CreateJob(Monday, Monday);

        var action = () => job.RunAsync(request, CancellationToken.None);

        await action.Should().ThrowAsync<FormatException>().WithMessage("*zero-record*");
        client.Requests.Should().Equal(Monday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0);

        client.Content = null;
        var retry = await job.RunAsync(request, CancellationToken.None);

        retry.Status.Should().Be(SyncJobStatus.Completed);
        client.Requests.Should().Equal(Monday, Monday);
        store.SavedDates.Should().Equal(Monday);
        progress.Completed.Should().Equal(0, 0, 1);
    }

    [Fact]
    public async Task RunAsync_SaveFails_DoesNotMarkDateCompleteAndCanRetry()
    {
        var store = new FakeStore([]) { FailSave = true };
        var client = new FakeClient();
        var progress = new FakeProgress();
        var job = new FinraSyncJob(store, client, progress, AfterDates);
        var request = CreateJob(Monday, Monday);

        var action = () => job.RunAsync(request, CancellationToken.None);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("Save failed");
        client.Requests.Should().Equal(Monday);
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0);

        store.FailSave = false;
        var retry = await job.RunAsync(request, CancellationToken.None);

        retry.Status.Should().Be(SyncJobStatus.Completed);
        client.Requests.Should().Equal(Monday, Monday);
        store.SavedDates.Should().Equal(Monday);
        progress.Completed.Should().Equal(0, 0, 1);
    }

    [Fact]
    public async Task RunAsync_CancellationRequested_DoesNotContactProvider()
    {
        var store = new FakeStore([]);
        var client = new FakeClient();
        var progress = new FakeProgress { Cancel = true };
        var job = new FinraSyncJob(store, client, progress, AfterDates);

        var outcome = await job.RunAsync(CreateJob(Monday, Tuesday), CancellationToken.None);

        outcome.Status.Should().Be(SyncJobStatus.Cancelled);
        client.Requests.Should().BeEmpty();
        store.SavedDates.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_BeforeScheduledCheck_StopsWithoutRequestAndRetrySkipsStoredDates()
    {
        var store = new FakeStore([Tuesday]);
        var client = new FakeClient();
        var progress = new FakeProgress();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 23, 22, 59, 59, TimeSpan.Zero));
        var job = new FinraSyncJob(store, client, progress, clock);
        var request = CreateJob(Tuesday, Wednesday);

        var first = await job.RunAsync(request, CancellationToken.None);

        first.Status.Should().Be(SyncJobStatus.Failed);
        first.ErrorCode.Should().Be("BeforePublicationCheck");
        first.ErrorMessage.Should().Contain("2026-12-23").And.Contain("23:00:00");
        client.Requests.Should().BeEmpty();
        store.SavedDates.Should().BeEmpty();
        progress.Completed.Should().Equal(0, 1);

        clock.Now = new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero);
        var retry = await job.RunAsync(request, CancellationToken.None);

        retry.Status.Should().Be(SyncJobStatus.Completed);
        client.Requests.Should().Equal(Wednesday);
        store.SavedDates.Should().Equal(Wednesday);
        progress.Completed.Should().Equal(0, 1, 0, 1, 2);
    }

    [Fact]
    public async Task RunAsync_StoredBeforeScheduledCheck_CompletesWithoutProviderRequest()
    {
        var store = new FakeStore([Wednesday]);
        var client = new FakeClient();
        var progress = new FakeProgress();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        var job = new FinraSyncJob(store, client, progress, clock);

        var result = await job.RunAsync(CreateJob(Wednesday, Wednesday), CancellationToken.None);

        result.Status.Should().Be(SyncJobStatus.Completed);
        result.Stage.Should().Contain("already present 1");
        client.Requests.Should().BeEmpty();
        progress.Completed.Should().Equal(0, 1);
    }

    [Fact]
    public async Task RunAsync_DateImportedAfterPreview_RechecksAndDoesNotDownload()
    {
        var now = AfterDates.GetUtcNow();
        var preview = FinraSyncPreview.Build(Tuesday, Tuesday, [], now);
        var store = new FakeStore([Tuesday]);
        var client = new FakeClient();
        var job = new FinraSyncJob(store, client, new FakeProgress(), AfterDates);

        var outcome = await job.RunAsync(CreateJob(Tuesday, Tuesday), CancellationToken.None);

        preview.DatesToAttempt.Should().Equal(Tuesday);
        outcome.Status.Should().Be(SyncJobStatus.Completed);
        outcome.Stage.Should().Contain("already present 1");
        client.Requests.Should().BeEmpty();
        store.SavedDates.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_PreviewBeforeDueAndWorkerAtDue_AttemptsOnce()
    {
        var beforeDue = new DateTimeOffset(2026, 12, 23, 22, 59, 59, TimeSpan.Zero);
        var preview = FinraSyncPreview.Build(Wednesday, Wednesday, [], beforeDue);
        var store = new FakeStore([]);
        var client = new FakeClient();
        var clock = new FixedTimeProvider(beforeDue.AddSeconds(1));
        var job = new FinraSyncJob(store, client, new FakeProgress(), clock);

        var outcome = await job.RunAsync(CreateJob(Wednesday, Wednesday), CancellationToken.None);

        preview.DeferredDates.Should().ContainSingle().Which.EarliestAttemptAt.Should().Be(clock.Now);
        outcome.Status.Should().Be(SyncJobStatus.Completed);
        client.Requests.Should().Equal(Wednesday);
        store.SavedDates.Should().Equal(Wednesday);
    }

    private sealed class FixedTimeProvider(DateTimeOffset InitialTime) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = InitialTime;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static SyncJobRecord CreateJob(DateOnly fromDate, DateOnly toDate) => new()
    {
        Id = Guid.NewGuid(),
        Source = SyncSources.FinraDailyShortSaleVolume,
        Stage = "Queued",
        FromDate = fromDate,
        ToDate = toDate
    };

    private sealed class FakeStore(IEnumerable<DateOnly> InitialDates) : IFinraImportStore
    {
        private readonly HashSet<DateOnly> _dates = [.. InitialDates];
        internal List<DateOnly> SavedDates { get; } = [];
        internal bool FailSave { get; set; }

        public Task<bool> IsAlreadyImportedAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult(_dates.Contains(day));

        public Task SaveAsync(Guid jobId, DateOnly day, FinraDownloadedFile file, IReadOnlyList<DailyShortSaleVolume> records, CancellationToken cancellationToken)
        {
            if (FailSave)
            {
                throw new InvalidOperationException("Save failed");
            }

            _dates.Add(day);
            SavedDates.Add(day);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeClient : IFinraDailyFileClient
    {
        internal List<DateOnly> Requests { get; } = [];
        internal Exception? Failure { get; init; }
        internal string? Content { get; set; }

        public Task<FinraDownloadedFile> DownloadAsync(DateOnly tradeDate, CancellationToken cancellationToken)
        {
            Requests.Add(tradeDate);
            if (Failure is not null)
            {
                throw Failure;
            }

            var content = Content ?? $"Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market\n{tradeDate:yyyyMMdd}|MSFT|10|0|20|Q\n1\n";
            return Task.FromResult(new FinraDownloadedFile(new Uri("https://example.invalid/finra"), content, [], content.Length));
        }
    }

    private sealed class FakeProgress : ISyncJobProgress
    {
        internal bool Cancel { get; init; }
        internal List<long> Completed { get; } = [];

        public Task ReportProgressAsync(Guid jobId, long completed, long total, string stage, CancellationToken cancellationToken)
        {
            Completed.Add(completed);
            return Task.CompletedTask;
        }

        public Task<bool> IsCancellationRequestedAsync(Guid jobId, CancellationToken cancellationToken) => Task.FromResult(Cancel);
    }
}
