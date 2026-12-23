using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;

namespace SignalForge.Infrastructure.Sync;

internal sealed class SyncPreviewService(
    IFinraImportedDateReader ImportedDates,
    TimeProvider TimeProvider) : ISyncPreviewService
{
    public async Task<SyncPreviewResult> PreviewAsync(SubmitSyncJobRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = TimeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var errors = SyncJobRequestValidator.Validate(request, today);
        if (errors.Count > 0)
        {
            return new SyncPreviewResult(null, errors);
        }

        if (request.Source != SyncSources.FinraDailyShortSaleVolume)
        {
            throw new InvalidOperationException($"No preview is available for source '{request.Source}'.");
        }

        var importedDates = await ImportedDates.GetAsync(request.FromDate, request.ToDate, cancellationToken);
        return new SyncPreviewResult(FinraSyncPreview.Build(request.FromDate, request.ToDate, importedDates, now), errors);
    }
}
