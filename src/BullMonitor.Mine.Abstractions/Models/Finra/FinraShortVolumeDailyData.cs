namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Aggregated FINRA <c>regShoDaily</c> record for one stock and one trade date.
/// All venue-level rows (marketCode B/Q/N) for the same date are summed before this
/// model is created, so there is exactly one instance per stock per trading day.
/// </summary>
public sealed class FinraShortVolumeDailyData
{
    public DateOnly TradeDate { get; init; }
    public decimal ShortParQuantity { get; init; }
    public decimal TotalParQuantity { get; init; }
    public decimal ShortVolumeRatio { get; init; }
}
