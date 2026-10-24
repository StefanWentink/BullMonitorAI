namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// Adjusted (split/dividend-consistent) daily series of one stock. High/Low are scaled by AdjustedClose/Close.
/// </summary>
internal sealed class PriceSeries(int[] Days, double[] Adjusted, double[] High, double[] Low, double[] Close, double[] Volume)
{
    internal int[] Days { get; } = Days;
    internal double[] Adjusted { get; } = Adjusted;
    internal double[] High { get; } = High;
    internal double[] Low { get; } = Low;
    internal double[] Close { get; } = Close;
    internal double[] Volume { get; } = Volume;
    internal int Length => Days.Length;
}

/// <summary>
/// Turns price series into Monday observations (features known at the Monday close + forward outcomes).
/// Only liquid observations are kept (close >= $5, 20-day average dollar volume >= $5M).
/// </summary>
internal sealed class ObservationCollector
{
    private const int Lookback = 252;
    private const double MinPrice = 5.0;
    private const double MinDollarVolume = 5_000_000;
    private const double MinVolatility = 1e-6;

    private readonly List<int> _stockIds = [];
    private readonly List<int> _days = [];
    private readonly List<float> _features = [];
    private readonly List<float> _outcomes = [];

    internal void AddStock(int stockId, PriceSeries series)
    {
        var count = series.Length;
        var features = new float[EarlyTrendFeatures.Count];
        var outcomes = new float[EarlyTrendOutcomes.Count];

        for (var i = Lookback; i < count; i++)
        {
            var date = DateOnly.FromDayNumber(series.Days[i]);
            if (date.DayOfWeek != DayOfWeek.Monday)
            {
                continue;
            }

            if (series.Days[i] - series.Days[i - Lookback] > (Lookback * 1.4) + 30)
            {
                continue;
            }

            if (!TryComputeFeatures(series, i, features))
            {
                continue;
            }

            ComputeOutcomes(series, i, features[EarlyTrendFeatures.Vol60], outcomes);

            _stockIds.Add(stockId);
            _days.Add(series.Days[i]);
            _features.AddRange(features);
            _outcomes.AddRange(outcomes);
        }
    }

    internal ObservationSet ToSet()
    {
        var days = _days.ToArray();
        var order = Enumerable.Range(0, days.Length).ToArray();
        Array.Sort((int[])days.Clone(), order);

        var stockIds = new int[days.Length];
        var sortedDays = new int[days.Length];
        var features = new float[days.Length * EarlyTrendFeatures.Count];
        var outcomes = new float[days.Length * EarlyTrendOutcomes.Count];

        var featureSource = _features.ToArray();
        var outcomeSource = _outcomes.ToArray();

        for (var row = 0; row < order.Length; row++)
        {
            var source = order[row];
            stockIds[row] = _stockIds[source];
            sortedDays[row] = days[source];
            Array.Copy(featureSource, source * EarlyTrendFeatures.Count, features, row * EarlyTrendFeatures.Count, EarlyTrendFeatures.Count);
            Array.Copy(outcomeSource, source * EarlyTrendOutcomes.Count, outcomes, row * EarlyTrendOutcomes.Count, EarlyTrendOutcomes.Count);
        }

        return new ObservationSet(stockIds, sortedDays, features, outcomes);
    }

    private static void ComputeOutcomes(PriceSeries s, int i, float vol60, float[] outcomes)
    {
        var reference = s.Adjusted[i];

        for (var window = 0; window < EarlyTrendOutcomes.Windows.Length; window++)
        {
            var (start, end) = EarlyTrendOutcomes.Windows[window];

            if (i + end >= s.Length || s.Days[i + end] - s.Days[i] > (end * 1.4) + 15)
            {
                for (var kind = 0; kind < EarlyTrendOutcomes.KindCount; kind++)
                {
                    outcomes[(kind * 3) + window] = float.NaN;
                }

                continue;
            }

            var maxHigh = double.MinValue;
            var minLow = double.MaxValue;
            var sum = 0.0;
            for (var j = i + start; j <= i + end; j++)
            {
                maxHigh = Math.Max(maxHigh, s.High[j]);
                minLow = Math.Min(minLow, s.Low[j]);
                sum += s.Adjusted[j];
            }

            var mean = sum / (end - start + 1);
            var scale = vol60 * Math.Sqrt(end);
            var potential = maxHigh / reference - 1;
            var downside = minLow / reference - 1;
            var range = maxHigh - minLow;

            outcomes[(EarlyTrendOutcomes.Potential * 3) + window] = (float)Math.Min(potential, 3.0);
            outcomes[(EarlyTrendOutcomes.Spread * 3) + window] = (float)Math.Min(range / reference, 4.0);
            outcomes[(EarlyTrendOutcomes.Downside * 3) + window] = (float)Math.Max(downside, -0.95);
            outcomes[(EarlyTrendOutcomes.PotentialNorm * 3) + window] = (float)Math.Clamp(potential / scale, -10, 10);
            outcomes[(EarlyTrendOutcomes.UpsideShare * 3) + window] =
                range > 0 ? (float)Math.Clamp((maxHigh - reference) / range, 0, 1) : float.NaN;
            outcomes[(EarlyTrendOutcomes.MeanNorm * 3) + window] = (float)Math.Clamp((mean / reference - 1) / scale, -5, 5);
            outcomes[(EarlyTrendOutcomes.DownsideNorm * 3) + window] = (float)Math.Clamp(downside / scale, -10, 10);
        }
    }

    private static bool TryComputeFeatures(PriceSeries s, int i, float[] f)
    {
        var adj = s.Adjusted;
        var price = adj[i];

        if (s.Close[i] < MinPrice)
        {
            return false;
        }

        var dollar20 = 0.0;
        for (var j = i - 19; j <= i; j++)
        {
            dollar20 += s.Close[j] * s.Volume[j];
        }

        dollar20 /= 20;
        if (dollar20 < MinDollarVolume)
        {
            return false;
        }

        var sma50 = Mean(adj, i - 49, i);
        var sma200 = Mean(adj, i - 199, i);
        var sma50Prev = Mean(adj, i - 69, i - 20);

        var high252 = double.MinValue;
        var low252 = double.MaxValue;
        var highIndex = i;
        for (var j = i - 251; j <= i; j++)
        {
            if (adj[j] >= high252)
            {
                high252 = adj[j];
                highIndex = j;
            }

            low252 = Math.Min(low252, adj[j]);
        }

        var priorHigh = double.MinValue;
        for (var j = i - 252; j < i; j++)
        {
            priorHigh = Math.Max(priorHigh, adj[j]);
        }

        var baseHigh = double.MinValue;
        var baseLow = double.MaxValue;
        for (var j = i - 60; j < i; j++)
        {
            baseHigh = Math.Max(baseHigh, s.High[j]);
            baseLow = Math.Min(baseLow, s.Low[j]);
        }

        var volume5 = Mean(s.Volume, i - 4, i);
        var volume10 = Mean(s.Volume, i - 9, i);
        var volume20 = Mean(s.Volume, i - 19, i);
        var volume50 = Mean(s.Volume, i - 50, i - 1);
        var volume60 = Mean(s.Volume, i - 59, i);
        if (volume50 <= 0 || volume60 <= 0 || baseLow <= 0)
        {
            return false;
        }

        var vol20 = LogReturnStdDev(adj, i, 20);
        var vol60 = LogReturnStdDev(adj, i, 60);
        var vol126 = LogReturnStdDev(adj, i, 126);
        var vol252 = LogReturnStdDev(adj, i, 252);
        if (vol20 < MinVolatility || vol60 < MinVolatility || vol126 < MinVolatility || vol252 < MinVolatility)
        {
            return false;
        }

        var trueRange = 0.0;
        for (var j = i - 13; j <= i; j++)
        {
            trueRange += Math.Max(s.High[j] - s.Low[j], Math.Max(Math.Abs(s.High[j] - adj[j - 1]), Math.Abs(s.Low[j] - adj[j - 1])));
        }

        var range20 = RangeMean(s, i - 19, i);
        var range10 = RangeMean(s, i - 9, i);
        var range50 = RangeMean(s, i - 49, i);

        var peak = double.MinValue;
        var maxDrawdown = 0.0;
        var bigMoves = 0;
        var upDays = 0;
        var redSpike = 0.0;
        for (var j = i - 59; j <= i; j++)
        {
            peak = Math.Max(peak, adj[j]);
            maxDrawdown = Math.Min(maxDrawdown, adj[j] / peak - 1);

            var dailyReturn = adj[j] / adj[j - 1] - 1;
            if (Math.Abs(dailyReturn) > 0.05)
            {
                bigMoves++;
            }

            if (dailyReturn > 0)
            {
                upDays++;
            }

            if (j > i - 10 && dailyReturn < 0)
            {
                redSpike = Math.Max(redSpike, s.Volume[j] / volume50);
            }
        }

        double upVolume = 0, downVolume = 0, closeLocation = 0, moneyFlow = 0, volumeSum = 0, maxGain = double.MinValue;
        for (var j = i - 19; j <= i; j++)
        {
            var dailyReturn = adj[j] / adj[j - 1] - 1;
            maxGain = Math.Max(maxGain, dailyReturn);

            if (dailyReturn > 0)
            {
                upVolume += s.Volume[j];
            }
            else
            {
                downVolume += s.Volume[j];
            }

            var dayRange = s.High[j] - s.Low[j];
            if (dayRange > 0)
            {
                closeLocation += (adj[j] - s.Low[j]) / dayRange;
                moneyFlow += ((adj[j] - s.Low[j]) - (s.High[j] - adj[j])) / dayRange * s.Volume[j];
            }
            else
            {
                closeLocation += 0.5;
            }

            volumeSum += s.Volume[j];
        }

        var ret4w = price / adj[i - 20] - 1;
        var ret13w = price / adj[i - 65] - 1;
        var ret26w = price / adj[i - 130] - 1;
        var ret12m1 = adj[i - 21] / adj[i - 252] - 1;
        var distSma50 = price / sma50 - 1;
        var distSma200 = price / sma200 - 1;
        var distHigh = price / high252 - 1;
        var baseTight = (baseHigh - baseLow) / baseLow;

        var (_, r2, _) = Regress(adj, i, 130);
        var (slope130, _, _) = Regress(adj, i, 130);
        var (_, _, tStat60) = Regress(adj, i, 60);
        var uptrend = price > sma200 && sma50 > sma200;

        f[EarlyTrendFeatures.Ret4w] = (float)ret4w;
        f[EarlyTrendFeatures.Ret13w] = (float)ret13w;
        f[EarlyTrendFeatures.Ret26w] = (float)ret26w;
        f[EarlyTrendFeatures.Ret52w] = (float)(price / adj[i - 252] - 1);
        f[EarlyTrendFeatures.Ret12m1] = (float)ret12m1;
        f[EarlyTrendFeatures.DistSma50] = (float)distSma50;
        f[EarlyTrendFeatures.DistSma200] = (float)distSma200;
        f[EarlyTrendFeatures.Sma50Slope] = (float)(sma50 / sma50Prev - 1);
        f[EarlyTrendFeatures.DistHigh52] = (float)distHigh;
        f[EarlyTrendFeatures.RangePos52] = high252 > low252 ? (float)((price - low252) / (high252 - low252)) : 0.5f;
        f[EarlyTrendFeatures.BaseTight60] = (float)baseTight;
        f[EarlyTrendFeatures.DaysSinceHigh] = i - highIndex;
        f[EarlyTrendFeatures.NewHigh52] = price > priorHigh ? 1f : 0f;
        f[EarlyTrendFeatures.VolRatio5v50] = (float)(volume5 / volume50);
        f[EarlyTrendFeatures.VolTrend20v60] = (float)(volume20 / volume60);
        f[EarlyTrendFeatures.DollarVolLog] = (float)Math.Log10(dollar20);
        f[EarlyTrendFeatures.Vol20] = (float)vol20;
        f[EarlyTrendFeatures.Vol60] = (float)vol60;
        f[EarlyTrendFeatures.AtrPct14] = (float)(trueRange / 14 / price);
        f[EarlyTrendFeatures.AvgRange20] = (float)range20;
        f[EarlyTrendFeatures.MaxDd60] = (float)maxDrawdown;
        f[EarlyTrendFeatures.LogPrice] = (float)Math.Log(s.Close[i]);
        f[EarlyTrendFeatures.BigMoveCount60] = bigMoves;
        f[EarlyTrendFeatures.BelowSma50] = price < sma50 ? 1f : 0f;
        f[EarlyTrendFeatures.Sma50BelowSma200] = sma50 < sma200 ? 1f : 0f;
        f[EarlyTrendFeatures.RedDayVolSpike10] = (float)redSpike;

        f[EarlyTrendFeatures.Ret4wNorm] = (float)(ret4w / (vol20 * Math.Sqrt(20)));
        f[EarlyTrendFeatures.Ret13wNorm] = (float)(ret13w / (vol60 * Math.Sqrt(65)));
        f[EarlyTrendFeatures.Ret26wNorm] = (float)(ret26w / (vol126 * Math.Sqrt(130)));
        f[EarlyTrendFeatures.Ret12m1Norm] = (float)(ret12m1 / (vol252 * Math.Sqrt(231)));
        f[EarlyTrendFeatures.DistSma50Norm] = (float)(distSma50 / (vol60 * Math.Sqrt(25)));
        f[EarlyTrendFeatures.DistSma200Norm] = (float)(distSma200 / (vol126 * Math.Sqrt(100)));
        f[EarlyTrendFeatures.DistHigh52Norm] = (float)(distHigh / (vol60 * Math.Sqrt(20)));
        f[EarlyTrendFeatures.Efficiency13w] = (float)Efficiency(adj, i, 65);
        f[EarlyTrendFeatures.Efficiency26w] = (float)Efficiency(adj, i, 130);
        f[EarlyTrendFeatures.SignedR2_26w] = (float)(Math.Sign(slope130) * r2);
        f[EarlyTrendFeatures.TStat60] = (float)tStat60;
        f[EarlyTrendFeatures.UpDayRatio60] = upDays / 60f;
        f[EarlyTrendFeatures.UpDownVolume20] = (float)Math.Log((upVolume + 1) / (downVolume + 1));
        f[EarlyTrendFeatures.CloseLocation20] = (float)(closeLocation / 20);
        f[EarlyTrendFeatures.MoneyFlow20] = volumeSum > 0 ? (float)(moneyFlow / volumeSum) : 0f;
        f[EarlyTrendFeatures.VolContraction] = (float)(vol20 / vol60);
        f[EarlyTrendFeatures.RangeContraction] = range50 > 0 ? (float)(range10 / range50) : 1f;
        f[EarlyTrendFeatures.SqueezeNorm] = (float)(baseTight / (vol60 * Math.Sqrt(60)));
        f[EarlyTrendFeatures.MaxDailyGain20] = (float)maxGain;
        f[EarlyTrendFeatures.Skew60] = (float)Skewness(adj, i, 60);
        f[EarlyTrendFeatures.DownsideVolRatio60] = (float)DownsideRatio(adj, i, 60);
        f[EarlyTrendFeatures.Ret1w] = (float)(price / adj[i - 5] - 1);
        f[EarlyTrendFeatures.Accel] = (float)(ret4w - (adj[i - 20] / adj[i - 40] - 1));
        f[EarlyTrendFeatures.VolumeDryUp10v50] = (float)(volume10 / volume50);
        f[EarlyTrendFeatures.PullbackInUptrend] = uptrend ? (float)-distHigh : -1f;
        f[EarlyTrendFeatures.Ret26wLag13] = (float)(adj[i - 65] / adj[i - 195] - 1);
        f[EarlyTrendFeatures.Ret39wLag13] = (float)(adj[i - 65] / adj[i - 252] - 1);

        return true;
    }

    private static double Mean(double[] values, int from, int to)
    {
        var sum = 0.0;
        for (var j = from; j <= to; j++)
        {
            sum += values[j];
        }

        return sum / (to - from + 1);
    }

    private static double RangeMean(PriceSeries s, int from, int to)
    {
        var sum = 0.0;
        for (var j = from; j <= to; j++)
        {
            sum += (s.High[j] - s.Low[j]) / s.Adjusted[j];
        }

        return sum / (to - from + 1);
    }

    private static double LogReturnStdDev(double[] adj, int i, int window)
    {
        var sum = 0.0;
        var sumSquares = 0.0;
        for (var j = i - window + 1; j <= i; j++)
        {
            var r = Math.Log(adj[j] / adj[j - 1]);
            sum += r;
            sumSquares += r * r;
        }

        var mean = sum / window;
        return Math.Sqrt(Math.Max(0, (sumSquares / window) - (mean * mean)));
    }

    private static double Efficiency(double[] adj, int i, int window)
    {
        var net = Math.Log(adj[i] / adj[i - window]);
        var path = 0.0;
        for (var j = i - window + 1; j <= i; j++)
        {
            path += Math.Abs(Math.Log(adj[j] / adj[j - 1]));
        }

        return path > 0 ? net / path : 0;
    }

    private static double Skewness(double[] adj, int i, int window)
    {
        double m1 = 0, m2 = 0, m3 = 0;
        for (var j = i - window + 1; j <= i; j++)
        {
            m1 += Math.Log(adj[j] / adj[j - 1]);
        }

        m1 /= window;
        for (var j = i - window + 1; j <= i; j++)
        {
            var d = Math.Log(adj[j] / adj[j - 1]) - m1;
            m2 += d * d;
            m3 += d * d * d;
        }

        m2 /= window;
        m3 /= window;
        return m2 > 0 ? m3 / Math.Pow(m2, 1.5) : 0;
    }

    private static double DownsideRatio(double[] adj, int i, int window)
    {
        double down = 0, total = 0;
        for (var j = i - window + 1; j <= i; j++)
        {
            var r = Math.Log(adj[j] / adj[j - 1]);
            total += r * r;
            if (r < 0)
            {
                down += r * r;
            }
        }

        return total > 0 ? Math.Sqrt(down / total) : 0;
    }

    private static (double Slope, double R2, double TStat) Regress(double[] adj, int i, int n)
    {
        double sx = 0, sy = 0, sxx = 0, sxy = 0, syy = 0;
        for (var k = 0; k < n; k++)
        {
            var y = Math.Log(adj[i - n + 1 + k]);
            sx += k;
            sy += y;
            sxx += (double)k * k;
            sxy += k * y;
            syy += y * y;
        }

        var varX = sxx - (sx * sx / n);
        var cov = sxy - (sx * sy / n);
        var varY = syy - (sy * sy / n);
        if (varX <= 0 || varY <= 1e-12)
        {
            return (0, 0, 0);
        }

        var slope = cov / varX;
        var r2 = cov * cov / (varX * varY);
        var sse = Math.Max(varY - (slope * cov), 0);
        var standardError = Math.Sqrt(sse / (n - 2) / varX);
        return (slope, r2, standardError > 1e-12 ? slope / standardError : 0);
    }
}
