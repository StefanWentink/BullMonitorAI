using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One drug pipeline entry from TipRanks stock-drug-pipeline.
/// Natural key: StockId + Name + Stage.
/// New entries are appended on each sync; existing rows are never modified.
/// </summary>
public class TipRanksDrugPipelineEntry : IStockIdEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public Stock Stock { get; set; } = null!;

    /// <summary>Drug / compound name.</summary>
    public string? Name { get; set; }

    /// <summary>Disease / condition being treated.</summary>
    public string? Condition { get; set; }

    /// <summary>"phase1" | "phase2" | "phase3" | "approved" | "discontinued" etc.</summary>
    public required string Stage { get; set; }

    /// <summary>"notYetRecruiting" | "recruiting" | "active" | "completed" | "terminated" etc.</summary>
    public string? Status { get; set; }

    public string? StudyName { get; set; }

    /// <summary>Estimated start / announcement date.</summary>
    public DateOnly? Date { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
