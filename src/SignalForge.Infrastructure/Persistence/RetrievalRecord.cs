namespace SignalForge.Infrastructure.Persistence;

/// <summary>One fetch of external content, shared by all source adapters.</summary>
internal sealed class RetrievalRecord
{
    public Guid Id { get; set; }
    public required string SourceKey { get; set; }
    public required string Origin { get; set; }
    public DateTimeOffset RetrievedAt { get; set; }
    public DateTimeOffset? SourcePublishedAt { get; set; }
    public required byte[] ContentHash { get; set; }
    public long ContentLength { get; set; }
    public int RecordCount { get; set; }
    public Guid JobId { get; set; }
    public DataSourceRecord Source { get; set; } = null!;
    public SyncJobRecord Job { get; set; } = null!;
}
