namespace BullMonitor.ML.Data;

/// <summary>
/// Sentinel float used for missing feature values.
/// FastTree treats this as a dedicated "missing" branch in every split,
/// so it learns the right behaviour for each missing feature independently.
/// Never use 0f for "missing" — 0 is a valid value for most features.
/// </summary>
public static class MlMissing
{
    public const float Value = -1f;

    public static float From(double? value)   => value.HasValue  ? (float)value.Value  : Value;
    public static float From(decimal? value)  => value.HasValue  ? (float)value.Value  : Value;
    public static float From(int? value)      => value.HasValue  ? (float)value.Value  : Value;
    public static float From(long? value)     => value.HasValue  ? (float)value.Value  : Value;
    public static float From(bool value)      => value ? 1f : 0f;
}
