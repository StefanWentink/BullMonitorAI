using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>Raw facts the risk gate needs. Fractions, not percents (0.05 = 5%).</summary>
public record RiskGateInput(
    DateOnly Today,
    DateOnly? NextEarningsDate,
    decimal? Price,
    decimal? Atr14,
    double? Beta,
    decimal? MarketCap,
    long? AverageVolume,
    double? Sma200Distance)
{
    /// <summary>Extracts the risk facts from already-loaded analysis data, as of <paramref name="today"/>.</summary>
    public static RiskGateInput From(StockAnalysisData data, DateOnly today)
    {
        var finviz = data.LatestFinviz;
        var marketCap = finviz?.MarketCap
            ?? (data.LatestTipRanks?.MarketCap is long tipRanksCap ? tipRanksCap : (decimal?)null);

        return new RiskGateInput(
            Today: today,
            NextEarningsDate: data.LatestZacks?.NextEarningsDate ?? finviz?.NextEarningsDate,
            Price: finviz?.Price ?? data.LatestPrice?.Close,
            Atr14: finviz?.Atr14,
            Beta: finviz?.Beta,
            MarketCap: marketCap,
            AverageVolume: finviz?.AverageVolume,
            Sma200Distance: finviz?.Sma200Distance);
    }
}

/// <summary>Thresholds for the risk gate. Caution = yellow, Avoid = red.</summary>
public record RiskGateOptions
{
    public int EarningsCautionDays { get; init; } = 14;
    public int EarningsAvoidDays { get; init; } = 3;
    public double DailySwingCaution { get; init; } = 0.04;
    public double DailySwingAvoid { get; init; } = 0.06;
    public double BetaCaution { get; init; } = 1.5;
    public double BetaAvoid { get; init; } = 2.0;
    public decimal MarketCapCaution { get; init; } = 2_000_000_000m;
    public decimal MarketCapAvoid { get; init; } = 300_000_000m;
    public decimal DailyTradedValueCaution { get; init; } = 5_000_000m;
    public decimal DailyTradedValueAvoid { get; init; } = 1_000_000m;
    public double BelowTrendCaution { get; init; }
    public double BelowTrendAvoid { get; init; } = -0.15;
}

/// <summary>
/// Pure evaluator: turns raw numbers into a Go / Caution / Avoid verdict with
/// plain-language reasons. Missing data never raises a flag (null is not zero).
/// </summary>
public static class RiskGateEvaluator
{
    public static RiskAssessment Evaluate(RiskGateInput input, RiskGateOptions? options = null)
    {
        options ??= new RiskGateOptions();

        var flags = new List<RiskFlag?>
        {
            CheckEarnings(input, options),
            CheckDailySwings(input, options),
            CheckBeta(input, options),
            CheckCompanySize(input, options),
            CheckTradingVolume(input, options),
            CheckTrend(input, options),
        }
        .OfType<RiskFlag>()
        .OrderByDescending(f => f.Severity)
        .ToList();

        var verdict = flags.Count == 0 ? RiskVerdict.Go : flags.Max(f => f.Severity);
        var level = ComputeLevel(verdict, flags);
        var (stopPrice, stopPercent) = ComputeStop(input);

        return new RiskAssessment(verdict, BuildHeadline(verdict, flags.Count), flags, level, LevelLabels[level - 1])
        {
            SuggestedStopPrice = stopPrice,
            SuggestedStopPercent = stopPercent,
        };
    }

    private const decimal StopAtrMultiple = 2m;

    private static (decimal? Price, double? Percent) ComputeStop(RiskGateInput input)
    {
        if (input.Atr14 is not { } atr || atr <= 0 || input.Price is not { } price || price <= 0)
            return (null, null);

        var distance = Math.Min(atr * StopAtrMultiple, price);
        return (Math.Round(price - distance, 2), (double)(distance / price));
    }

    private static readonly string[] LevelLabels = ["Low", "Mild", "Moderate", "High", "Very high"];

    /// <summary>
    /// Strongest single warning, plus a small bump for each extra warning, bucketed into 1-5.
    /// The level always agrees with the verdict: Go = 1, Caution = 2-3, Avoid = 4-5.
    /// </summary>
    private static int ComputeLevel(RiskVerdict verdict, List<RiskFlag> flags)
    {
        if (verdict == RiskVerdict.Go)
            return 1;

        var overall = Math.Min(1.0, flags.Max(f => f.Intensity) + 0.05 * (flags.Count - 1));
        var level = Math.Clamp((int)(overall * 5) + 1, 1, 5);

        return verdict == RiskVerdict.Caution
            ? Math.Clamp(level, 2, 3)
            : Math.Clamp(level, 4, 5);
    }

    /// <summary>
    /// Maps a position between the caution threshold (0) and the avoid threshold (1) to 0-1.
    /// Caution starts at 0.3, the avoid threshold sits at 0.7, and values beyond it climb towards 1.
    /// </summary>
    private static double Intensity(double position) => Math.Clamp(0.3 + 0.4 * position, 0.3, 1.0);

    private static string BuildHeadline(RiskVerdict verdict, int flagCount) => verdict switch
    {
        RiskVerdict.Go => "Looks steady — no major warning signs",
        RiskVerdict.Caution => flagCount == 1
            ? "Be careful — 1 thing to know before buying"
            : $"Be careful — {flagCount} things to know before buying",
        _ => "Higher risk of a sharp drop — consider waiting",
    };

    private static RiskFlag? CheckEarnings(RiskGateInput input, RiskGateOptions options)
    {
        if (input.NextEarningsDate is not { } date)
            return null;

        var days = date.DayNumber - input.Today.DayNumber;
        if (days < 0 || days > options.EarningsCautionDays)
            return null;

        var when = days switch
        {
            0 => "today",
            1 => "tomorrow",
            _ => $"in {days} days",
        };

        return new RiskFlag(
            "Earnings",
            days <= options.EarningsAvoidDays ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Results coming up",
            $"The company reports its results {when}. Prices often jump or drop sharply on the day.",
            Intensity((double)(options.EarningsCautionDays - days) / Math.Max(1, options.EarningsCautionDays - options.EarningsAvoidDays)));
    }

    private static RiskFlag? CheckDailySwings(RiskGateInput input, RiskGateOptions options)
    {
        if (input.Atr14 is not { } atr || input.Price is not { } price || price <= 0)
            return null;

        var swing = (double)(atr / price);
        if (swing < options.DailySwingCaution)
            return null;

        return new RiskFlag(
            "Swings",
            swing >= options.DailySwingAvoid ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Big daily swings",
            $"The price typically moves about {swing:P0} in a day. Expect a bumpy ride.",
            Intensity((swing - options.DailySwingCaution) / (options.DailySwingAvoid - options.DailySwingCaution)));
    }

    private static RiskFlag? CheckBeta(RiskGateInput input, RiskGateOptions options)
    {
        if (input.Beta is not { } beta || beta < options.BetaCaution)
            return null;

        return new RiskFlag(
            "Market",
            beta >= options.BetaAvoid ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Falls harder in a weak market",
            $"This stock tends to move about {beta:0.#} times as much as the overall market, in both directions.",
            Intensity((beta - options.BetaCaution) / (options.BetaAvoid - options.BetaCaution)));
    }

    private static RiskFlag? CheckCompanySize(RiskGateInput input, RiskGateOptions options)
    {
        if (input.MarketCap is not { } cap || cap <= 0 || cap >= options.MarketCapCaution)
            return null;

        return new RiskFlag(
            "Size",
            cap < options.MarketCapAvoid ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Small company",
            $"Worth about ${cap / 1_000_000m:0}M. Small companies are more fragile and swing more.",
            Intensity((double)((options.MarketCapCaution - cap) / (options.MarketCapCaution - options.MarketCapAvoid))));
    }

    private static RiskFlag? CheckTradingVolume(RiskGateInput input, RiskGateOptions options)
    {
        if (input.AverageVolume is not { } volume || input.Price is not { } price || price <= 0)
            return null;

        var tradedValue = volume * price;
        if (tradedValue >= options.DailyTradedValueCaution)
            return null;

        return new RiskFlag(
            "Liquidity",
            tradedValue < options.DailyTradedValueAvoid ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Hard to sell quickly",
            $"Only about ${tradedValue / 1_000_000m:0.0}M changes hands per day, so selling in a hurry can cost you.",
            Intensity((double)((options.DailyTradedValueCaution - tradedValue) / (options.DailyTradedValueCaution - options.DailyTradedValueAvoid))));
    }

    private static RiskFlag? CheckTrend(RiskGateInput input, RiskGateOptions options)
    {
        if (input.Sma200Distance is not { } distance || distance >= options.BelowTrendCaution)
            return null;

        return new RiskFlag(
            "Trend",
            distance <= options.BelowTrendAvoid ? RiskVerdict.Avoid : RiskVerdict.Caution,
            "Long-term trend is down",
            $"The price is {Math.Abs(distance):P0} below its 200-day average, which usually means a downtrend.",
            Intensity((options.BelowTrendCaution - distance) / (options.BelowTrendCaution - options.BelowTrendAvoid)));
    }
}
