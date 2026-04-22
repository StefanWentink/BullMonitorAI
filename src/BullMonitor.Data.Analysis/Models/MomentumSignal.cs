namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A single detected momentum event for a stock.
/// Strength is 0–100 — higher means a stronger / more convincing signal.
/// </summary>
public record MomentumSignal(
    /// <summary>Machine-readable signal type identifier (e.g. "SmartScoreLift").</summary>
    string Type,
    /// <summary>Short human-readable label (e.g. "SmartScore ↑ 7→9").</summary>
    string Label,
    /// <summary>One-sentence explanation of why this signal fired.</summary>
    string Detail,
    /// <summary>Signal conviction, 0–100.</summary>
    double Strength,
    /// <summary>CSS modifier class for colouring the chip in the UI (e.g. "signal--smart-score").</summary>
    string CssClass);
