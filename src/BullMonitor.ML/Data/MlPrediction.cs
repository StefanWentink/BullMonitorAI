using Microsoft.ML.Data;

namespace BullMonitor.ML.Data;

/// <summary>Inference output from the rise-prediction model.</summary>
public sealed class MlPrediction
{
    [ColumnName("PredictedLabel")]
    public bool IsTopQuintileRiser { get; set; }

    /// <summary>
    /// Probability the stock will be a top-quintile relative performer in the next 30 days.
    /// Maps directly to 0–100 scoring scale: <c>Probability * 100</c>.
    /// </summary>
    public float Probability { get; set; }

    /// <summary>Raw model score (log-odds). Positive = bullish lean.</summary>
    public float Score { get; set; }
}
