namespace BullMonitor.Data.Analysis.Interfaces;

public enum SignalType
{
    None = 0,
    Bullish = 1,
    Bearish = 2,
    Neutral = 3
}

public class StockDistribution
{
    public int Days { get; set; }
    public SignalType Signal { get; set; }
    public double? Quantile { get; set; }
    public double? StandardDeviation { get; set; }
}

public class QuarterTrend
{
    public int Quarter { get; set; }
    public int Year { get; set; }
    public double? Revenue { get; set; }
    public double? Earnings { get; set; }
    public double? CashFlow { get; set; }
    public double? Dividend { get; set; }
}
