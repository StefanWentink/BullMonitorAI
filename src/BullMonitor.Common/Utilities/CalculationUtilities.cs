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
}
