namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// A single quarter's EPS and revenue actuals vs. estimates from TipRanks earnings calendar.
/// Used to compute EPS beat streaks and estimate reliability signals.
/// </summary>
public sealed class EarningsRecordData
{
    public required string Symbol { get; init; }
    public int? FiscalYear { get; init; }
    public int? FiscalQuarter { get; init; }
    public DateOnly? ReportedDate { get; init; }

    public double? EpsEstimate { get; init; }
    public double? EpsActual { get; init; }

    public double? RevenueEstimate { get; init; }
    public double? RevenueActual { get; init; }
}
