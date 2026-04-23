using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Assigns cross-sectional labels to a batch of <see cref="MlFeatureVector"/>s.
///
/// "Top quintile" means the stock's 30-day forward return ranked in the top 20%
/// of all stocks in the universe <b>on the same snapshot date</b>.
/// This is the correct label for a relative-performance model — a stock that
/// rises 5% when the market rises 15% is NOT a winner; a stock that rises 12%
/// when peers average 3% IS a winner.
/// </summary>
public static class LabelAssigner
{
    /// <summary>
    /// Pairs each raw row's forward return data with its computed feature vector
    /// and assigns <see cref="MlFeatureVector.IsTopQuintileRiser28D"/> in-place.
    /// Must be called after <see cref="FeatureBuilder.Build"/> on a full date batch.
    /// </summary>
    public static void Assign(
        IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        // Group by snapshot date — percentile rank is computed per date, not globally.
        var byDate = batch
            .Where(x => x.Raw.PriceAtSnapshot.HasValue && x.Raw.PriceAt28Days.HasValue)
            .GroupBy(x => x.Raw.SnapshotDate);

        foreach (var group in byDate)
        {
            var rows = group
                .Select(x => (
                    x.Features,
                    Return30D: (double)(x.Raw.PriceAt28Days!.Value - x.Raw.PriceAtSnapshot!.Value)
                               / (double)x.Raw.PriceAtSnapshot!.Value))
                .OrderByDescending(x => x.Return30D)
                .ToList();

            var topCutoff = (int)Math.Ceiling(rows.Count * 0.20);

            for (var i = 0; i < rows.Count; i++)
                rows[i].Features.IsTopQuintileRiser28D = i < topCutoff;
        }
    }

    /// <summary>
    /// Returns the raw 30-day forward return for diagnostic / validation use.
    /// </summary>
    public static double? ForwardReturn28D(MlRawTrainingRow row)
    {
        if (row.PriceAtSnapshot is null || row.PriceAt28Days is null
            || row.PriceAtSnapshot.Value == 0)
            return null;

        return (double)(row.PriceAt28Days.Value - row.PriceAtSnapshot.Value)
               / (double)row.PriceAtSnapshot.Value;
    }
}
