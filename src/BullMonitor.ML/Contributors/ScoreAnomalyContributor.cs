using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML;

namespace BullMonitor.ML.Contributors;

/// <summary>
/// Detects when a stock's score is behaving unlike its own historical pattern.
/// Uses ML.NET <c>SrCnnAnomalyDetector</c> on the stock's <c>OverallScore</c> time series.
///
/// A high anomaly score (close to 100) means the current score deviates strongly from
/// the stock's own baseline — it is NOT a buy/sell signal on its own, but when combined
/// with a falling <see cref="ScoreVelocity"/> it becomes a powerful early-exit signal
/// in <see cref="PortfolioIntelligenceService"/>.
///
/// Returns <see langword="null"/> when fewer than <see cref="MinWindowDays"/> history
/// snapshots exist (insufficient baseline for anomaly detection).
/// </summary>
public sealed class ScoreAnomalyContributor : IScoreContributor
{
    private const int MinWindowDays = 30;

    private readonly IStockScoreHistoryQueryService _historyQuery;
    private readonly int _windowDays;
    private readonly double _sensitivity;
    private readonly ILogger<ScoreAnomalyContributor> _logger;

    public string Name     => "ScoreAnomaly";
    public double Weight   { get; }
    public bool   IsLoaded => true; // no model file — always active

    public ScoreAnomalyContributor(
        IStockScoreHistoryQueryService historyQuery,
        IOptions<MlOptions> options,
        ILogger<ScoreAnomalyContributor> logger)
    {
        _historyQuery = historyQuery;
        _windowDays   = options.Value.AnomalyWindowDays;
        _sensitivity  = options.Value.AnomalySensitivity;
        _logger       = logger;
        Weight        = options.Value.AnomalyWeight;
    }

    public async Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken)
    {
        var stockId = data.Stock.Id;
        var snapshots = await _historyQuery.GetHistoryForStockAsync(stockId, _windowDays, cancellationToken);

        // Need at least MinWindowDays data points for SrCnn to produce a reliable baseline.
        var scores = snapshots
            .Where(s => s.ConvictionScore.HasValue)
            .OrderBy(s => s.SnapshotDate)
            .Select(s => s.ConvictionScore!.Value)
            .ToList();

        if (scores.Count < MinWindowDays)
        {
            _logger.LogDebug(
                "ScoreAnomaly: stock {Id} has only {Count} history points — need {Min}; skipping",
                stockId, scores.Count, MinWindowDays);
            return null;
        }

        var anomalyScore = DetectAnomaly(scores, _sensitivity);
        var score = Math.Round(anomalyScore * 100.0, 1);

        var subScores = new List<ScoreSubResult>
        {
            new("AnomalyMagnitude", "Anomaly Magnitude",
                score,
                1.0),
        };

        return new ScoreResult(score, subScores);
    }

    // ── SrCnn detection ───────────────────────────────────────────────────────

    /// <summary>
    /// Runs SrCnn anomaly detection on the series and returns the anomaly score
    /// of the <b>last</b> data point (the most recent snapshot), normalised to [0, 1].
    /// 0 = perfectly normal; 1 = extreme anomaly.
    /// </summary>
    private static double DetectAnomaly(IReadOnlyList<double> series, double sensitivity)
    {
        var mlContext = new MLContext();

        var rows = series.Select(v => new ScoreRow { Score = (float)v }).ToList();
        var data  = mlContext.Data.LoadFromEnumerable(rows);

        // SrCnn outputs three columns per row: alert (1/0), raw score, p-value.
        // We read the raw anomaly score from column index 1.
        var pipeline = mlContext.Transforms.DetectAnomalyBySrCnn(
            outputColumnName:  "Prediction",
            inputColumnName:   nameof(ScoreRow.Score),
            windowSize:        Math.Min(series.Count, 64),
            backAddWindowSize: 5,
            lookaheadWindowSize: 5,
            averagingWindowSize: 3,
            judgementWindowSize: Math.Min(series.Count, 21),
            threshold: sensitivity);

        var transformed = pipeline.Fit(data).Transform(data);
        var predictions = mlContext.Data
            .CreateEnumerable<SrCnnPredictionRow>(transformed, reuseRowObject: false)
            .ToList();

        if (predictions.Count == 0) return 0.0;

        // Return the anomaly score of the last point (most recent snapshot).
        var last = predictions[^1];
        return Math.Clamp(last.Prediction[1], 0.0, 1.0);
    }

    // ── Inner types ───────────────────────────────────────────────────────────

    private sealed class ScoreRow
    {
        public float Score { get; set; }
    }

    private sealed class SrCnnPredictionRow
    {
        [Microsoft.ML.Data.VectorType(3)]
        public double[] Prediction { get; set; } = [];
    }
}
