namespace SignalForge.Application.Sync;

public sealed record SyncJobView(
    Guid Id,
    string Source,
    SyncJobStatus Status,
    string Stage,
    long CompletedCount,
    long? TotalCount,
    DateOnly? FromDate,
    DateOnly? ToDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    bool CancellationRequested,
    string? ErrorCode,
    string? ErrorMessage);
