using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Sync;

namespace SignalForge.Infrastructure.Finra;

internal sealed class FinraSyncJob(
    IFinraImportStore Store,
    IFinraDailyFileClient Client,
    ISyncJobProgress Queue,
    TimeProvider TimeProvider) : ISyncSourceJob
{
    private static readonly TimeSpan RequestDelay = TimeSpan.FromMilliseconds(250);

    public string Source => SyncSources.FinraDailyShortSaleVolume;

    public async Task<SyncJobOutcome> RunAsync(SyncJobRecord job, CancellationToken cancellationToken)
    {
        if (job.FromDate is not { } fromDate || job.ToDate is not { } toDate)
        {
            return new SyncJobOutcome(SyncJobStatus.Failed, "Invalid job", "MissingDateRange", "The job has no date range.");
        }

        var request = new SubmitSyncJobRequest(job.Source, fromDate, toDate);
        var today = DateOnly.FromDateTime(TimeProvider.GetUtcNow().UtcDateTime);
        var errors = SyncJobRequestValidator.Validate(request, today);
        if (errors.Count > 0)
        {
            var message = string.Join(" ", errors.SelectMany(error => error.Value));
            return new SyncJobOutcome(SyncJobStatus.Failed, "Invalid job", "InvalidJobRequest", message);
        }

        var days = WeekdayRange.Enumerate(fromDate, toDate);
        var counts = new Counts();
        await Queue.ReportProgressAsync(job.Id, 0, days.Count, "Starting", cancellationToken);

        for (var index = 0; index < days.Count; index++)
        {
            if (await Queue.IsCancellationRequestedAsync(job.Id, cancellationToken))
            {
                return new SyncJobOutcome(SyncJobStatus.Cancelled, $"Cancelled. {counts.Describe()}");
            }

            var earliestAttempt = await ProcessDayAsync(job, days[index], counts, cancellationToken);
            if (earliestAttempt is { } due)
            {
                return new SyncJobOutcome(
                    SyncJobStatus.Failed,
                    $"Before scheduled check. {counts.Describe()}",
                    "BeforePublicationCheck",
                    $"The scheduled FINRA check for {days[index]:yyyy-MM-dd} starts at {due:O}; the file may be published earlier. Submit another job after that time.");
            }

            await Queue.ReportProgressAsync(job.Id, index + 1, days.Count, $"{days[index]:yyyy-MM-dd} done. {counts.Describe()}", cancellationToken);
        }

        return new SyncJobOutcome(SyncJobStatus.Completed, counts.Describe());
    }

    private async Task<DateTimeOffset?> ProcessDayAsync(SyncJobRecord job, DateOnly day, Counts counts, CancellationToken cancellationToken)
    {
        var alreadyImported = await Store.IsAlreadyImportedAsync(day, cancellationToken);
        var decision = FinraDateEligibility.Decide(day, alreadyImported, TimeProvider.GetUtcNow());
        switch (decision.Action)
        {
            case FinraDateAction.AlreadyImported:
                counts.AlreadyImported++;
                return null;
            case FinraDateAction.Wait:
                return decision.EarliestAttempt!.Value;
            case FinraDateAction.Fetch:
                break;
            default:
                throw new InvalidOperationException("Unknown FINRA date eligibility decision.");
        }

        var file = await Client.DownloadAsync(day, cancellationToken);
        var records = DailyShortSaleVolumeParser.Parse(new StringReader(file.Content), day, cancellationToken);
        if (records.Count == 0)
        {
            throw new FormatException($"FINRA returned a zero-record file for {day:yyyy-MM-dd}; it cannot be treated as a complete trading-day file.");
        }

        await Store.SaveAsync(job.Id, day, file, records, cancellationToken);
        counts.Imported++;

        await Task.Delay(RequestDelay, cancellationToken);
        return null;
    }

    private sealed class Counts
    {
        internal int Imported { get; set; }
        internal int AlreadyImported { get; set; }

        internal string Describe() =>
            $"Imported {Imported}, already present {AlreadyImported}.";
    }
}
