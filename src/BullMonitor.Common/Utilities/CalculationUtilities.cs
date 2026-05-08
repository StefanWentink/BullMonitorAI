namespace BullMonitor.Common.Utilities;

public static class CalculationUtilities
{
    public static double GetSigmoidValue(
        double x,
        double exponent,
        double midvalue)
    {
        // De formule: y = 100 / (1 + e^(-0.3 * (x - 50)))
        return 100.0 / (1.0 + Math.Exp(-exponent * (x - midvalue)));
    }

    /// <summary>
    /// Ordinary least-squares slope for evenly-spaced sequential values (x = 0, 1, 2, …).
    /// Returns the slope in y-units per index step.
    /// </summary>
    public static double OlsSlope(IReadOnlyList<double> values)
    {
        int n = values.Count;
        double xMean = (n - 1) / 2.0;
        double yMean = values.Average();
        double ssXx = 0, ssXy = 0;
        for (int i = 0; i < n; i++)
        {
            ssXx += (i - xMean) * (i - xMean);
            ssXy += (i - xMean) * (values[i] - yMean);
        }
        return ssXx == 0 ? 0 : ssXy / ssXx;
    }

    /// <summary>
    /// Ordinary least-squares slope for arbitrary (X, Y) pairs.
    /// Returns slope in Y-units per X-unit (e.g., score points per day).
    /// </summary>
    public static double? OlsSlope(IReadOnlyList<(double X, double Y)> points)
    {
        if (points.Count < 2) return null;

        var n = points.Count;
        var meanX = points.Average(p => p.X);
        var meanY = points.Average(p => p.Y);

        double numerator = 0.0;
        double denominator = 0.0;

        foreach (var (x, y) in points)
        {
            numerator += (x - meanX) * (y - meanY);
            denominator += (x - meanX) * (x - meanX);
        }

        return denominator == 0 ? 0.0 : numerator / denominator;
    }
}
