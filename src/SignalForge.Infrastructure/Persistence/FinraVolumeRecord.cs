namespace SignalForge.Infrastructure.Persistence;

internal sealed class FinraVolumeRecord
{
    public long Id { get; set; }
    public Guid FileId { get; set; }
    public FinraFileRecord File { get; set; } = null!;
    public required string Symbol { get; set; }
    public decimal ShortVolume { get; set; }
    public decimal ShortExemptVolume { get; set; }
    public decimal TotalVolume { get; set; }
    public required string Market { get; set; }
}
