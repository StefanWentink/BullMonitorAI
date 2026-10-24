namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// A variant predicts one number per observation as a weighted mean of cross-sectional feature ranks.
/// Negative weights invert the feature (low value = high score).
/// </summary>
internal sealed record VariantDefinition(string Name, bool IsComposite, (int Feature, double Weight)[] Parts)
{
    internal float[] Score(ObservationSet set)
    {
        var ranks = set.Ranks ?? throw new InvalidOperationException("Call EnsureRanks first.");
        var scores = new float[set.Count];
        var totalWeight = Parts.Sum(part => Math.Abs(part.Weight));

        Parallel.For(0, set.Count, row =>
        {
            var sum = 0.0;
            var weight = 0.0;
            foreach (var (feature, partWeight) in Parts)
            {
                var rank = ranks[(row * EarlyTrendFeatures.Count) + feature];
                if (float.IsNaN(rank))
                {
                    continue;
                }

                var absolute = Math.Abs(partWeight);
                sum += absolute * (partWeight > 0 ? rank : 1 - rank);
                weight += absolute;
            }

            scores[row] = weight >= totalWeight * 0.5 ? (float)(sum / weight) : float.NaN;
        });

        return scores;
    }
}

internal static class EarlyTrendVariants
{
    internal static IReadOnlyList<VariantDefinition> All { get; } = Build();

    private static List<VariantDefinition> Build()
    {
        var variants = new List<VariantDefinition>();

        for (var feature = 0; feature < EarlyTrendFeatures.Count; feature++)
        {
            variants.Add(new VariantDefinition(EarlyTrendFeatures.Names[feature], false, [(feature, 1.0)]));
        }

        variants.Add(Composite("Combo EarlyBreakout",
            (EarlyTrendFeatures.BaseTight60, -1), (EarlyTrendFeatures.DistHigh52, 1), (EarlyTrendFeatures.NewHigh52, 1),
            (EarlyTrendFeatures.VolRatio5v50, 1), (EarlyTrendFeatures.DistSma50, -0.5), (EarlyTrendFeatures.Ret26w, 1)));

        variants.Add(Composite("Combo Momentum",
            (EarlyTrendFeatures.Ret12m1, 1), (EarlyTrendFeatures.Ret26w, 1), (EarlyTrendFeatures.DistSma200, 1)));

        variants.Add(Composite("Combo Risk",
            (EarlyTrendFeatures.Vol20, 1), (EarlyTrendFeatures.Vol60, 1), (EarlyTrendFeatures.AtrPct14, 1),
            (EarlyTrendFeatures.AvgRange20, 1), (EarlyTrendFeatures.LogPrice, -1), (EarlyTrendFeatures.BigMoveCount60, 1)));

        variants.Add(Composite("Combo Warning",
            (EarlyTrendFeatures.BelowSma50, 1), (EarlyTrendFeatures.Sma50BelowSma200, 1),
            (EarlyTrendFeatures.RedDayVolSpike10, 1), (EarlyTrendFeatures.MaxDd60, -1), (EarlyTrendFeatures.DistHigh52, -1)));

        variants.Add(Composite("Combo NormMomentum",
            (EarlyTrendFeatures.Ret13wNorm, 1), (EarlyTrendFeatures.Ret26wNorm, 1), (EarlyTrendFeatures.Ret12m1Norm, 1)));

        variants.Add(Composite("Combo TrendQuality",
            (EarlyTrendFeatures.Efficiency26w, 1), (EarlyTrendFeatures.SignedR2_26w, 1),
            (EarlyTrendFeatures.TStat60, 1), (EarlyTrendFeatures.UpDayRatio60, 1)));

        variants.Add(Composite("Combo Accumulation",
            (EarlyTrendFeatures.UpDownVolume20, 1), (EarlyTrendFeatures.CloseLocation20, 1), (EarlyTrendFeatures.MoneyFlow20, 1)));

        variants.Add(Composite("Combo SqueezeBreakout",
            (EarlyTrendFeatures.VolContraction, -1), (EarlyTrendFeatures.RangeContraction, -1),
            (EarlyTrendFeatures.SqueezeNorm, -1), (EarlyTrendFeatures.DistHigh52Norm, 1)));

        variants.Add(Composite("Combo QuietUptrendPullback",
            (EarlyTrendFeatures.PullbackInUptrend, 1), (EarlyTrendFeatures.VolumeDryUp10v50, -1),
            (EarlyTrendFeatures.Efficiency26w, 1), (EarlyTrendFeatures.DistSma200Norm, 1)));

        variants.Add(Composite("Combo EarlyQuality",
            (EarlyTrendFeatures.Efficiency26w, 1), (EarlyTrendFeatures.TStat60, 1), (EarlyTrendFeatures.UpDownVolume20, 1),
            (EarlyTrendFeatures.DistSma50Norm, -0.5), (EarlyTrendFeatures.DistHigh52Norm, 1), (EarlyTrendFeatures.SqueezeNorm, -0.5)));

        variants.Add(Composite("Combo Lottery(inverse)",
            (EarlyTrendFeatures.MaxDailyGain20, -1), (EarlyTrendFeatures.Skew60, -1), (EarlyTrendFeatures.LogPrice, 1)));

        variants.Add(Composite("Combo CrashSafe",
            (EarlyTrendFeatures.DownsideVolRatio60, -1), (EarlyTrendFeatures.MaxDd60, 1), (EarlyTrendFeatures.Skew60, 1)));

        variants.Add(Composite("Combo ReversalInTrend",
            (EarlyTrendFeatures.Ret1w, -1), (EarlyTrendFeatures.Ret4wNorm, -0.5),
            (EarlyTrendFeatures.Ret26wNorm, 1), (EarlyTrendFeatures.Efficiency26w, 1)));

        variants.Add(Composite("Combo Everything",
            (EarlyTrendFeatures.Efficiency26w, 1), (EarlyTrendFeatures.TStat60, 1), (EarlyTrendFeatures.Ret26wNorm, 1),
            (EarlyTrendFeatures.UpDownVolume20, 1), (EarlyTrendFeatures.DistHigh52Norm, 1), (EarlyTrendFeatures.DistSma50Norm, -0.5),
            (EarlyTrendFeatures.SqueezeNorm, -0.5), (EarlyTrendFeatures.MaxDailyGain20, -0.5), (EarlyTrendFeatures.DownsideVolRatio60, -0.5)));

        variants.Add(Composite("Combo MomHigh",
            (EarlyTrendFeatures.Ret12m1, 1), (EarlyTrendFeatures.DistHigh52Norm, 1)));

        variants.Add(Composite("Combo MomHigh+Ret52w",
            (EarlyTrendFeatures.Ret12m1, 1), (EarlyTrendFeatures.Ret52w, 1), (EarlyTrendFeatures.DistHigh52Norm, 1)));

        variants.Add(Composite("Combo MomHighNorm",
            (EarlyTrendFeatures.Ret12m1Norm, 1), (EarlyTrendFeatures.DistHigh52Norm, 1)));

        variants.Add(Composite("Combo RankRise26w",
            (EarlyTrendFeatures.Ret26w, 1), (EarlyTrendFeatures.Ret26wLag13, -1)));

        variants.Add(Composite("Combo RankRise39w",
            (EarlyTrendFeatures.Ret13w, 1), (EarlyTrendFeatures.Ret39wLag13, -1)));

        variants.Add(Composite("Combo LaggardToLeader",
            (EarlyTrendFeatures.Ret26w, 1), (EarlyTrendFeatures.Ret26wLag13, -1), (EarlyTrendFeatures.Ret12m1, 0.5)));

        variants.Add(Composite("Combo EmergingLeader",
            (EarlyTrendFeatures.Ret26w, 1), (EarlyTrendFeatures.Ret26wLag13, -1),
            (EarlyTrendFeatures.DistHigh52Norm, 1), (EarlyTrendFeatures.Ret12m1, 1)));

        return variants;
    }

    private static VariantDefinition Composite(string name, params (int Feature, double Weight)[] parts)
        => new(name, true, parts);
}
