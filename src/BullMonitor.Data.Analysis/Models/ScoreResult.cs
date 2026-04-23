namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Result from a single <see cref="Interfaces.IScoreContributor"/>.
/// Score is 0–100; null means data was unavailable (not zero — zero is a bearish signal).
/// </summary>
public sealed record ScoreResult(double Score);
