namespace BullMonitor.Data.Abstractions.Entities;

public class Industry
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public int SectorId { get; set; }
    public Sector Sector { get; set; } = null!;
    
    public ICollection<Stock> Stocks { get; set; } = [];
}
