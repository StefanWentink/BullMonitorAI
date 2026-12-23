using Microsoft.EntityFrameworkCore;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Persistence.Configurations;

namespace SignalForge.Infrastructure.Finra;

internal interface IFinraImportStore
{
    Task<bool> IsAlreadyImportedAsync(DateOnly day, CancellationToken cancellationToken);

    Task SaveAsync(Guid jobId, DateOnly day, FinraDownloadedFile file, IReadOnlyList<DailyShortSaleVolume> records, CancellationToken cancellationToken);
}

internal sealed class FinraImportStore(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    TimeProvider TimeProvider) : IFinraImportStore
{
    public async Task<bool> IsAlreadyImportedAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FinraFiles.AnyAsync(file => file.TradeDate == day, cancellationToken);
    }

    public async Task SaveAsync(Guid jobId, DateOnly day, FinraDownloadedFile file, IReadOnlyList<DailyShortSaleVolume> records, CancellationToken cancellationToken)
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
            JobId = jobId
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
}
