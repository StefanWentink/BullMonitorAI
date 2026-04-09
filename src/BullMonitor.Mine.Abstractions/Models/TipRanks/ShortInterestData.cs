namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Short interest data sourced from the TipRanks <c>stock-statistics/payload.json</c> endpoint.
/// </summary>
public sealed class ShortInterestData
{
    public string Symbol { get; init; } = "";

    /// <summary>
    /// Short interest as a fraction of the float (e.g. 0.085 = 8.5 %).
    /// Null when the endpoint does not report a value.
    /// </summary>
    public decimal? ShortInterestPercent { get; init; }

    /// <summary>
    /// Short-interest ratio — days to cover (shares short ÷ average daily volume).
    /// Null when the endpoint does not report a value.
    /// </summary>
    public double? ShortRatioDays { get; init; }
}
