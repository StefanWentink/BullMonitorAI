using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Labels a row positive when the stock beat its sector ETF by at least <paramref name="threshold"/> over 28 days.
/// Requires sector ETF price data. Rows without it are labelled false.
/// This model captures within-sector alpha (stocks where the stock itself is outperforming its peers,
/// independently of whether the sector as a whole is hot or cold).
/// </summary>
public sealed class SectorRelativeReturnStrategy(
    double threshold = 0.05,
    decimal minPrice = 10m) : ILabelStrategy
{
    public string ModelName => $"sector_relative_28d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Sector-relative outperformer: stock beat its SPDR sector ETF by ≥{threshold:P0} over 28 days. " +
        $"Applies to stocks priced ≥ ${minPrice}. " +
        "Captures within-sector rotation and individual stock alpha.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{threshold:P0} more than its sector ETF over 28 days from the snapshot date.";

    public int TrainingWindowDays => 1825; // 5Y — sector ETF prices available from 2020
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= minPrice
        && row.PriceAt28Days is not null
        && !string.IsNullOrEmpty(row.SectorEtfSymbol)
        && row.SectorPriceAtSnapshot is not null
        && row.SectorPriceAt28Days is not null;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.SectorPriceAtSnapshot is null or <= 0m || raw.SectorPriceAt28Days is null
                || raw.PriceAtSnapshot is null or <= 0m || raw.PriceAt28Days is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var stockReturn  = (double)(raw.PriceAt28Days.Value - raw.PriceAtSnapshot.Value)
                             / (double)raw.PriceAtSnapshot.Value;
            var sectorReturn = (double)(raw.SectorPriceAt28Days.Value - raw.SectorPriceAtSnapshot.Value)
                             / (double)raw.SectorPriceAtSnapshot.Value;
            features.IsTopQuintileRiser28D = (stockReturn - sectorReturn) >= threshold;
        }
    }
}
