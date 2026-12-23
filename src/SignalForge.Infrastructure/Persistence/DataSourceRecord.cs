namespace SignalForge.Infrastructure.Persistence;

internal sealed class DataSourceRecord
{
    public required string Key { get; set; }
    public required string DisplayName { get; set; }
    public bool IsRetired { get; set; }
    public DateTimeOffset? RetiredAt { get; set; }
    public string? Notes { get; set; }
}
