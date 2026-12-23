namespace SignalForge.Application.Sync;

public sealed record DeferredSyncDate(DateOnly Date, DateTimeOffset EarliestAttemptAt);

public sealed record SyncPreview(
    IReadOnlyList<DateOnly> AlreadyImportedDates,
    IReadOnlyList<DateOnly> DatesToAttempt,
    IReadOnlyList<DeferredSyncDate> DeferredDates);

public sealed record SyncPreviewResult(
    SyncPreview? Preview,
    IReadOnlyDictionary<string, string[]> Errors);

public interface ISyncPreviewService
{
    Task<SyncPreviewResult> PreviewAsync(SubmitSyncJobRequest request, CancellationToken cancellationToken);
}
