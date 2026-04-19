namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// One drug-pipeline entry from TipRanks stock-drug-pipeline/payload.json.
/// </summary>
public sealed class DrugPipelineData
{
    public required string Symbol { get; init; }

    /// <summary>Drug / compound name.</summary>
    public string? Name { get; init; }

    /// <summary>Disease / condition being treated.</summary>
    public string? Condition { get; init; }

    /// <summary>"phase1" | "phase2" | "phase3" | "approved" | "discontinued" etc.</summary>
    public string? Stage { get; init; }

    /// <summary>"notYetRecruiting" | "recruiting" | "active" | "completed" | "terminated" etc.</summary>
    public string? Status { get; init; }

    public string? StudyName { get; init; }

    /// <summary>Estimated start / announcement date.</summary>
    public DateOnly? Date { get; init; }
}
