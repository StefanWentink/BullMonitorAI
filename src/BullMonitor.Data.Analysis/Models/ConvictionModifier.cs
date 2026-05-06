namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A bonus or penalty applied to <see cref="RingScoreResult.AdjustedConvictionScore"/>
/// for display ranking on the Command Centre.
/// <para>
/// Modifiers do NOT change <see cref="RingScoreResult.FoundationScore"/> or
/// <see cref="RingScoreResult.OpportunityScore"/> — they are a separate signal layer
/// that captures episodic events (squeeze setups, fresh earnings beats, earnings risk)
/// that don't fit cleanly into the structural ring nodes.
/// </para>
/// </summary>
/// <param name="Key">Machine key used for de-duplication and toggling (e.g. "SqueezeSetup").</param>
/// <param name="Label">Short human label shown on the card chip (e.g. "Squeeze Setup").</param>
/// <param name="Icon">Single emoji icon shown on the chip.</param>
/// <param name="Tooltip">Full explanation shown on hover — why this modifier fired and what it means.</param>
/// <param name="Points">Score adjustment: positive = bonus, negative = penalty.</param>
/// <param name="SignalType">Actionable classification: Buy, TakeProfit, Exit, etc.</param>
public record ConvictionModifier(
    string Key,
    string Label,
    string Icon,
    string Tooltip,
    double Points,
    ConvictionSignalType SignalType)
{
    public bool IsBonus  => Points > 0;
    public bool IsMalus  => Points < 0;
    public bool IsSellSignal => SignalType is ConvictionSignalType.TakeProfit
        or ConvictionSignalType.ReducePosition or ConvictionSignalType.Exit;
}
