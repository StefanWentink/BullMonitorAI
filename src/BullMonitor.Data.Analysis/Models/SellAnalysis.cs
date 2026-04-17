namespace BullMonitor.Data.Analysis.Models;

/// <summary>A single evaluated sell condition with its human-readable assessment.</summary>
/// <param name="Name">Short machine-friendly key (e.g. "PriceDropSharp7d").</param>
/// <param name="Description">One-line explanation shown to the user.</param>
/// <param name="IsMet">True when this condition alone warrants a review/sell.</param>
/// <param name="Detail">Current value vs threshold, e.g. "−9.2 % vs −7 % threshold".</param>
public record SellCondition(string Name, string Description, bool IsMet, string Detail);

/// <summary>
/// Aggregated sell analysis for a stock the user owns.
/// <see cref="ShouldConsiderSelling"/> is true when at least one condition is met.
/// Individual <see cref="Conditions"/> explain why.
/// </summary>
public record SellAnalysis(bool ShouldConsiderSelling, IReadOnlyList<SellCondition> Conditions);
