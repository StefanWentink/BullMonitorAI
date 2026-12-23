using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Persistence.Configurations;
using SignalForge.Infrastructure.Sync;

namespace SignalForge.Infrastructure.Finra;

internal sealed class FinraSyncJob(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    FinraDailyFileClient Client,
    SyncJobQueue Queue,
    TimeProvider TimeProvider) : ISyncSourceJob
{
    private const int MinimumRequestsForAccessSuspicion = 5;
    private static readonly TimeSpan RequestDelay = TimeSpan.FromMilliseconds(250);

    public string Source => SyncSources.FinraDailyShortSaleVolume;

    public async Task<SyncJobOutcome> RunAsync(SyncJobRecord job, CancellationToken cancellationToken)
    {
        if (job.FromDate is not { } fromDate || job.ToDate is not { } toDate)
        {
            return new SyncJobOutcome(SyncJobStatus.Failed, "Invalid job", "MissingDateRange", "The job has no date range.");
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

            await ProcessDayAsync(job, days[index], counts, cancellationToken);
            await Queue.ReportProgressAsync(job.Id, index + 1, days.Count, $"{days[index]:yyyy-MM-dd} done. {counts.Describe()}", cancellationToken);
        }

        return Finish(counts);
    }

    private async Task ProcessDayAsync(SyncJobRecord job, DateOnly day, Counts counts, CancellationToken cancellationToken)
    {
        if (await IsAlreadyImportedAsync(day, cancellationToken))
        {
            counts.AlreadyImported++;
            return;
        }

        var file = await Client.DownloadAsync(day, cancellationToken);
        if (file is null)
        {
            counts.NotPublished++;
        }
        else
        {
            var records = DailyShortSaleVolumeParser.Parse(new StringReader(file.Content), day, cancellationToken);
            await SaveAsync(job, day, file, records, cancellationToken);
            counts.Imported++;
        }

        await Task.Delay(RequestDelay, cancellationToken);
    }

    private static SyncJobOutcome Finish(Counts counts)
    {
        var requests = counts.Imported + counts.NotPublished;
        if (counts.Imported == 0 && requests >= MinimumRequestsForAccessSuspicion)
        {
            return new SyncJobOutcome(
                SyncJobStatus.Failed,
                counts.Describe(),
                "NoFilesAvailable",
                $"All {requests} requests returned 403 or 404. The range may predate the archive, or access may have changed; verify before trusting this source.");
        }

        return new SyncJobOutcome(SyncJobStatus.Completed, counts.Describe());
    }

    private async Task<bool> IsAlreadyImportedAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FinraFiles.AnyAsync(file => file.TradeDate == day, cancellationToken);
    }

    private async Task SaveAsync(
        SyncJobRecord job,
        DateOnly day,
        FinraDownloadedFile file,
        IReadOnlyList<DailyShortSaleVolume> records,
        CancellationToken cancellationToken)
    {
        var retrieval = new RetrievalRecord
        {
            Id = Guid.NewGuid(),
            SourceKey = DataSourceConfiguration.FinraDailyShortSaleVolumeKey,
            Origin = file.Origin.ToString(),
            RetrievedAt = TimeProvider.GetUtcNow(),
            ContentHash = file.ContentHash,
            ContentLength = file.ContentLength,
            RecordCount = records.Count,
            JobId = job.Id
        };
        var fileRecord = new FinraFileRecord { Id = Guid.NewGuid(), TradeDate = day, RetrievalId = retrieval.Id };

        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        context.Retrievals.Add(retrieval);
        context.FinraFiles.Add(fileRecord);
        context.FinraVolumes.AddRange(records.Select(record => new FinraVolumeRecord
        {
            FileId = fileRecord.Id,
            Symbol = record.Symbol,
            ShortVolume = record.ShortVolume,
            ShortExemptVolume = record.ShortExemptVolume,
            TotalVolume = record.TotalVolume,
            Market = record.Market
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private sealed class Counts
    {
        internal int Imported { get; set; }
        internal int AlreadyImported { get; set; }
        internal int NotPublished { get; set; }

        internal string Describe() =>
            $"Imported {Imported}, already present {AlreadyImported}, no file (holiday or unpublished) {NotPublished}.";
    }
}
