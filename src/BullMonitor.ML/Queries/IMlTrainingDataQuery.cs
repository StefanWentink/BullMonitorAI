using BullMonitor.ML.Data;

namespace BullMonitor.ML.Queries;

/// <summary>
/// Loads the raw multi-source snapshots needed to build <see cref="MlRawTrainingRow"/>s.
/// The implementation lives in <c>BullMonitor.Data.EF</c> and is registered via
/// <c>AddMlScoring()</c> in the Api/Worker DI setup.
/// </summary>
public interface IMlTrainingDataQuery
{
    /// <summary>
    /// Returns one raw row per stock per date in <paramref name="dateRange"/>.
    /// Each row includes T-5 / T-10 rating snapshots, all event windows,
    /// and forward prices for cross-sectional label computation.
    /// </summary>
    Task<List<MlRawTrainingRow>> GetTrainingRowsAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns one raw row per active stock for <paramref name="referenceDate"/>.
    /// Forward prices are null (unknown); label computation is skipped.
    /// Used at inference time only.
    /// </summary>
    Task<List<MlRawTrainingRow>> GetInferenceRowsAsync(
        DateOnly referenceDate,
        CancellationToken cancellationToken);
}
