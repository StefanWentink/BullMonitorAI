using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Drug-pipeline specialist model: cross-sectional top-20% label restricted to
/// stocks that have at least one active drug pipeline entry.
/// Uses the same relative-performance label as <see cref="CrossSectionalTopQuintileStrategy"/>
/// but the cohort is the drug-pipeline universe only — so a biotech that rises 40%
/// when peers average 5% is labelled positive, even if generic stocks did better.
/// </summary>
public sealed class DrugPipelineStrategy : ILabelStrategy
{
    public string ModelName => "drug_pipeline";

    /// <summary>
    /// 5 years — drug approval cycles are 2–4 years. A 1-year window misses full
    /// FDA pipeline rhythms and produces insufficient positive examples for the niche cohort.
    /// </summary>
    public int      TrainingWindowDays => 1825;
    public DateOnly DataAvailableFrom  => new(2019, 1, 1);

    public string Description =>
        "Biotech/pharma specialist. Positive = top-20% 28-day return within the drug-pipeline cohort only. " +
        "Cross-sectional ranking is computed against other drug-pipeline stocks, not the general market.";

    public string PositiveLabelDescription =>
        "Stock ranked top 20% by 28-day forward return within the drug-pipeline universe on its snapshot date.";

    public bool Applies(MlRawTrainingRow row) => row.HasDrugPipeline;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        // Same cross-sectional logic as the general model — cohort is already filtered.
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
