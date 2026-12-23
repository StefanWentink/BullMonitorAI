namespace SignalForge.Infrastructure.Persistence;

internal sealed class FinraFileRecord
{
    public Guid Id { get; set; }
    public DateOnly TradeDate { get; set; }
    public Guid RetrievalId { get; set; }
    public RetrievalRecord Retrieval { get; set; } = null!;
    public ICollection<FinraVolumeRecord> Volumes { get; set; } = [];
}
