using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Cross-sectional relative-performance label with configurable forward window and minimum price.
///
/// Positive = stock's return ranked in the top 20% of all qualifying stocks on the same
/// snapshot date, measured over <paramref name="days"/> days forward.
///
/// A minimum price floor is applied to exclude penny stocks whose sparse features
/// (missing TipRanks coverage, no analyst ratings) would contaminate the training signal
/// for well-covered mid/large-cap equities.
/// </summary>
public sealed class CrossSectionalRiseStrategy(int days, decimal minPrice = 10m) : ILabelStrategy
{
    public string   ModelName          => $"rise_{days}d";
    public int      TrainingWindowDays  => 1825; // 5Y — retired; fix kept for re-registration consistency
    public DateOnly DataAvailableFrom   => new(2020, 1, 1);

    public string Description =>
        $"Cross-sectional top-20% relative performer over {days} days. " +
        $"Ranking is computed against all qualifying stocks on the same snapshot date " +
        $"so a rising market does not inflate the label. " +
        $"Only stocks priced ≥ ${minPrice} are included (better feature coverage).";

    public string PositiveLabelDescription =>
        $"Stock ranked in the top 20% by {days}-day forward return vs the full universe on its snapshot date.";

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot >= minPrice
        && ForwardPrice(row) is not null;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        var byDate = batch
            .Where(x => x.Raw.PriceAtSnapshot.HasValue && ForwardPrice(x.Raw) is not null)
            .GroupBy(x => x.Raw.SnapshotDate);

        foreach (var group in byDate)
        {
            var rows = group
                .Select(x => (
                    x.Features,
                    Return: (double)(ForwardPrice(x.Raw)!.Value - x.Raw.PriceAtSnapshot!.Value)
                            / (double)x.Raw.PriceAtSnapshot!.Value))
                .OrderByDescending(x => x.Return)
                .ToList();

            var topCutoff = (int)Math.Ceiling(rows.Count * 0.20);
            for (var i = 0; i < rows.Count; i++)
                rows[i].Features.IsTopQuintileRiser28D = i < topCutoff;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow row) => days switch
    {
        7  => row.PriceAt7Days,
        14 => row.PriceAt14Days,
        _  => row.PriceAt28Days,
    };
}
