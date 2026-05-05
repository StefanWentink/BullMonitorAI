namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Head-to-head switch analysis result: "Should I replace <see cref="FromSymbol"/> with <see cref="ToSymbol"/>?"
/// </summary>
public record SwitchAnalysisResult
{
    // ── From (held) position ──────────────────────────────────────────────────────
    public required int FromStockId { get; init; }
    public required string FromSymbol { get; init; }
    public required string FromName { get; init; }
    public double? FromOverallScore { get; init; }
    public double? FromScoreVelocity28d { get; init; }
    public string FromBuyAdvice { get; init; } = "";

    // ── To (candidate) position ───────────────────────────────────────────────────
    public required int ToStockId { get; init; }
    public required string ToSymbol { get; init; }
    public required string ToName { get; init; }
    public double? ToOverallScore { get; init; }
    public double? ToScoreVelocity28d { get; init; }
    public string ToBuyAdvice { get; init; } = "";

    // ── Switch verdict ────────────────────────────────────────────────────────────

    /// <summary>
    /// Composite switch benefit:
    /// <c>(toScore − fromScore) + max(0, toVelocity28d − fromVelocity28d) × 2.0 − TransactionCostPenalty</c>.
    /// Positive = upgrade candidate.
    /// </summary>
    public double SwitchScore { get; init; }

    /// <summary>"Upgrade", "Marginal", or "Hold current position".</summary>
    public string Recommendation { get; init; } = "";

    /// <summary>Natural language rationale for the recommendation.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}
