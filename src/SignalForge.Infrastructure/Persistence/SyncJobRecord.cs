using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SyncJobRecord
{
    public Guid Id { get; set; }
    public required string Source { get; set; }
    public SyncJobStatus Status { get; set; }
    public required string Stage { get; set; }
    public long CompletedCount { get; set; }
    public long? TotalCount { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public DateTimeOffset? CancellationRequestedAt { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public byte[] Version { get; set; } = [];
}
