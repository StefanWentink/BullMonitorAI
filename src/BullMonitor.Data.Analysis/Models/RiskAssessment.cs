using System.Text.Json.Serialization;

namespace BullMonitor.Data.Analysis.Models;

/// <summary>Plain-language safety verdict. Ordered from safest to riskiest.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RiskVerdict
{
    /// <summary>No major warning signs.</summary>
    Go = 0,

    /// <summary>Worth buying only with care; read the reasons.</summary>
    Caution = 1,

    /// <summary>Higher chance of a sharp drop; consider waiting.</summary>
    Avoid = 2,
}

/// <summary>One understandable warning, written for non-experts.</summary>
public record RiskFlag(
    /// <summary>Stable key for the UI (e.g. "Earnings", "Swings").</summary>
    string Key,
    RiskVerdict Severity,
    /// <summary>Short label, e.g. "Earnings soon".</summary>
    string Title,
    /// <summary>One plain sentence explaining the concern.</summary>
    string Explanation,
    /// <summary>How strong this single warning is, 0 (none) to 1 (extreme).</summary>
    double Intensity = 0);

/// <summary>
/// Safety check for a pick. Kept separate from the score: it never changes the score,
/// it only tells the user how risky the entry looks right now.
/// </summary>
public record RiskAssessment(
    RiskVerdict Verdict,
    /// <summary>One-line summary, e.g. "Higher risk of a sharp drop — consider waiting".</summary>
    string Headline,
    IReadOnlyList<RiskFlag> Flags,
    /// <summary>Risk scale 1 (low) to 5 (very high). Go = 1, Caution = 2-3, Avoid = 4-5.</summary>
    int Level = 1,
    /// <summary>Label for Level: Low, Mild, Moderate, High, Very high.</summary>
    string Label = "Low",
    /// <summary>Suggested stop-loss price: current price minus 2x the typical daily move (ATR). Null when ATR or price is unknown.</summary>
    decimal? SuggestedStopPrice = null,
    /// <summary>Distance from price to the suggested stop as a fraction (0.08 = 8% below).</summary>
    double? SuggestedStopPercent = null);
