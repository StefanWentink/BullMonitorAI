namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// Feature indices of the weekly (stock, Monday) observation matrix. Order must match <see cref="Names"/>.
/// Features 0-25 are the original price/volume set, 26-50 are volatility-normalised, trend-quality,
/// accumulation, squeeze and lottery/skew features designed to be independent of plain volatility.
/// </summary>
internal static class EarlyTrendFeatures
{
    internal const int Ret4w = 0;
    internal const int Ret13w = 1;
    internal const int Ret26w = 2;
    internal const int Ret52w = 3;
    internal const int Ret12m1 = 4;
    internal const int DistSma50 = 5;
    internal const int DistSma200 = 6;
    internal const int Sma50Slope = 7;
    internal const int DistHigh52 = 8;
    internal const int RangePos52 = 9;
    internal const int BaseTight60 = 10;
    internal const int DaysSinceHigh = 11;
    internal const int NewHigh52 = 12;
    internal const int VolRatio5v50 = 13;
    internal const int VolTrend20v60 = 14;
    internal const int DollarVolLog = 15;
    internal const int Vol20 = 16;
    internal const int Vol60 = 17;
    internal const int AtrPct14 = 18;
    internal const int AvgRange20 = 19;
    internal const int MaxDd60 = 20;
    internal const int LogPrice = 21;
    internal const int BigMoveCount60 = 22;
    internal const int BelowSma50 = 23;
    internal const int Sma50BelowSma200 = 24;
    internal const int RedDayVolSpike10 = 25;
    internal const int Ret4wNorm = 26;
    internal const int Ret13wNorm = 27;
    internal const int Ret26wNorm = 28;
    internal const int Ret12m1Norm = 29;
    internal const int DistSma50Norm = 30;
    internal const int DistSma200Norm = 31;
    internal const int DistHigh52Norm = 32;
    internal const int Efficiency13w = 33;
    internal const int Efficiency26w = 34;
    internal const int SignedR2_26w = 35;
    internal const int TStat60 = 36;
    internal const int UpDayRatio60 = 37;
    internal const int UpDownVolume20 = 38;
    internal const int CloseLocation20 = 39;
    internal const int MoneyFlow20 = 40;
    internal const int VolContraction = 41;
    internal const int RangeContraction = 42;
    internal const int SqueezeNorm = 43;
    internal const int MaxDailyGain20 = 44;
    internal const int Skew60 = 45;
    internal const int DownsideVolRatio60 = 46;
    internal const int Ret1w = 47;
    internal const int Accel = 48;
    internal const int VolumeDryUp10v50 = 49;
    internal const int PullbackInUptrend = 50;
    internal const int Ret26wLag13 = 51;
    internal const int Ret39wLag13 = 52;

    internal const int Count = 53;

    internal static readonly string[] Names =
    [
        "Ret4w", "Ret13w", "Ret26w", "Ret52w", "Ret12m1",
        "DistSma50", "DistSma200", "Sma50Slope",
        "DistHigh52", "RangePos52", "BaseTight60", "DaysSinceHigh", "NewHigh52",
        "VolRatio5v50", "VolTrend20v60", "DollarVolLog",
        "Vol20", "Vol60", "AtrPct14", "AvgRange20", "MaxDd60", "LogPrice", "BigMoveCount60",
        "BelowSma50", "Sma50BelowSma200", "RedDayVolSpike10",
        "Ret4wNorm", "Ret13wNorm", "Ret26wNorm", "Ret12m1Norm",
        "DistSma50Norm", "DistSma200Norm", "DistHigh52Norm",
        "Efficiency13w", "Efficiency26w", "SignedR2_26w", "TStat60", "UpDayRatio60",
        "UpDownVolume20", "CloseLocation20", "MoneyFlow20",
        "VolContraction", "RangeContraction", "SqueezeNorm",
        "MaxDailyGain20", "Skew60", "DownsideVolRatio60",
        "Ret1w", "Accel", "VolumeDryUp10v50", "PullbackInUptrend",
                "Ret26wLag13", "Ret39wLag13"
            ];
}

/// <summary>
/// Outcome layout: index = kind * 3 + window. Windows are trading days after the Monday and may overlap
/// (user-defined: wk3-5, wk6-10, wk10-15).
/// Kinds 0-2 are raw (volatility dependent). Kinds 3-6 are scale free:
/// potential / downside / mean return divided by Vol60 * sqrt(horizon), and the share of the window range that lies above the start price.
/// </summary>
internal static class EarlyTrendOutcomes
{
    internal const int Potential = 0;
    internal const int Spread = 1;
    internal const int Downside = 2;
    internal const int PotentialNorm = 3;
    internal const int UpsideShare = 4;
    internal const int MeanNorm = 5;
    internal const int DownsideNorm = 6;

    internal const int KindCount = 7;
    internal const int Count = KindCount * 3;

    internal static readonly (int Start, int End)[] Windows = [(11, 25), (26, 50), (46, 75)];

    private static readonly string[] WindowNames = ["W1(wk3-5)", "W2(wk6-10)", "W3(wk10-15)"];
    private static readonly string[] KindNames =
        ["Potential", "Spread", "Downside", "PotentialNorm", "UpsideShare", "MeanNorm", "DownsideNorm"];

    private static readonly double[][] AbsoluteEdges =
    [
        [0.0, 0.10, 0.20, 0.30, 0.45, 0.65],
        [0.10, 0.20, 0.30, 0.45, 0.65],
        [-0.40, -0.25, -0.15, -0.08, -0.03],
        [0.5, 1.0, 1.5, 2.0, 3.0],
        [0.2, 0.4, 0.5, 0.6, 0.8],
        [-1.0, -0.5, 0.0, 0.5, 1.0],
        [-3.0, -2.0, -1.5, -1.0, -0.5]
    ];

    internal static int Kind(int outcome) => outcome / 3;

    internal static int Window(int outcome) => outcome % 3;

    internal static string Name(int outcome) => $"{KindNames[Kind(outcome)]} {WindowNames[Window(outcome)]}";

    internal static int AbsoluteBucketCount(int outcome) => AbsoluteEdges[Kind(outcome)].Length + 1;

    internal static int AbsoluteBucket(int outcome, double value)
    {
        var edges = AbsoluteEdges[Kind(outcome)];
        var bucket = 0;
        while (bucket < edges.Length && value >= edges[bucket])
        {
            bucket++;
        }

        return bucket;
    }

    internal static string[] AbsoluteLabels(int outcome)
    {
        var kind = Kind(outcome);
        var edges = AbsoluteEdges[kind];
        var labels = new string[edges.Length + 1];
        labels[0] = $"<{Format(kind, edges[0])}";
        for (var i = 1; i < edges.Length; i++)
        {
            labels[i] = $"{Format(kind, edges[i - 1])}..{Format(kind, edges[i])}";
        }

        labels[^1] = $">={Format(kind, edges[^1])}";
        return labels;
    }

    internal static string FormatValue(int outcome, double value) => Format(Kind(outcome), value);

    private static string Format(int kind, double value)
        => kind < 3 ? $"{value * 100:0}%" : $"{value:0.0#}";
}
