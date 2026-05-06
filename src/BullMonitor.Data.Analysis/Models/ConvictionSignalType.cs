namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Classifies the actionable intent of a <see cref="ConvictionModifier"/>.
/// Used by the portfolio layer and UI to distinguish between "good stock, bad timing"
/// (TakeProfit) and "thesis is broken" (Exit).
/// </summary>
public enum ConvictionSignalType
{
    /// <summary>Strong multi-factor buy signal (TrendConfirmed, SqueezeSetup).</summary>
    Buy,

    /// <summary>Moderate accumulation signal (InsiderCluster, FoundationRising, PostEarningsCatalyst).</summary>
    Accumulate,

    /// <summary>Stock is fundamentally sound but technically overextended. Tighten stops or take partial profits.</summary>
    TakeProfit,

    /// <summary>Multiple warning signals converging. Reduce position size.</summary>
    ReducePosition,

    /// <summary>Fundamental thesis is broken. Exit the position.</summary>
    Exit,

    /// <summary>Binary event upcoming — adjust position sizing for gap risk.</summary>
    EventRisk,
}
