using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Cross-sectional top-20% label: a stock is positive if its 28-day forward return
/// ranks in the top quintile of all stocks in the universe on the same snapshot date.
/// Excludes drug-pipeline stocks and rows within 28 days of earnings.
/// </summary>
public sealed class CrossSectionalTopQuintileStrategy : ILabelStrategy
{
    public string   ModelName         => "rise_prediction";
    public int      TrainingWindowDays => 1825; // 5Y — retired; fix kept for re-registration consistency
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        "General rise predictor. Positive = top-20% 28-day relative return vs the full universe on the same date. " +
        "Excludes drug-pipeline and pre-earnings rows.";

    public string PositiveLabelDescription =>
        "Stock ranked in the top 20% of all stocks by 28-day forward return on its snapshot date.";

    public bool Applies(MlRawTrainingRow row)
        => !row.HasDrugPipeline
        && (row.Earnings.NextExpectedDate is null
            || row.Earnings.NextExpectedDate.Value > row.SnapshotDate.AddDays(28));

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        var byDate = batch
            .Where(x => x.Raw.PriceAtSnapshot.HasValue && x.Raw.PriceAt28Days.HasValue)
            .GroupBy(x => x.Raw.SnapshotDate);

        foreach (var group in byDate)
        {
            var rows = group
                .Select(x => (
                    x.Features,
                    Return: (double)(x.Raw.PriceAt28Days!.Value - x.Raw.PriceAtSnapshot!.Value)
                            / (double)x.Raw.PriceAtSnapshot!.Value))
                .OrderByDescending(x => x.Return)
                .ToList();

            var topCutoff = (int)Math.Ceiling(rows.Count * 0.20);
            for (var i = 0; i < rows.Count; i++)
                rows[i].Features.IsTopQuintileRiser28D = i < topCutoff;
        }
    }
}
