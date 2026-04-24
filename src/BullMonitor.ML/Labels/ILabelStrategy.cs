using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Encapsulates the labelling logic for a specific ML model variant.
/// A strategy both filters which rows belong to this model and assigns their binary label.
/// </summary>
public interface ILabelStrategy
{
    /// <summary>Stable identifier — used as the model's sub-folder name under <c>models/</c>.</summary>
    string ModelName { get; }

    /// <summary>Human-readable description shown in the admin page.</summary>
    string Description { get; }

    /// <summary>Returns true when this row is in scope for this model.</summary>
    bool Applies(MlRawTrainingRow row);

    /// <summary>
    /// Assigns <see cref="MlFeatureVector.IsTopQuintileRiser28D"/> (the label column)
    /// in-place across the filtered batch.
    /// Only called with rows that passed <see cref="Applies"/>.
    /// </summary>
    void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch);

    /// <summary>
    /// Plain-language description of what a positive label means for this strategy.
    /// Shown in the admin page next to the label distribution.
    /// </summary>
    string PositiveLabelDescription { get; }

    /// <summary>
    /// How many calendar days to look back for training data.
    /// Default 365 (1 year). Long-cycle models (drug pipeline, penny stocks) use 1825 (5 years).
    /// </summary>
    int TrainingWindowDays { get; }

    /// <summary>
    /// The earliest date for which real data exists for this strategy.
    /// The training window <c>from</c> date is clamped to this floor so we never
    /// request rows that don't exist in the database.
    ///
    /// Most models: 2025-04-01 (rating + price data imported from that date).
    /// Drug pipeline: 2019-01-01 (prices and pipeline data available since 2019).
    /// </summary>
    DateOnly DataAvailableFrom { get; }

    /// <summary>
    /// Feature columns this model trains on. Null = use <c>FeatureColumns.All</c>.
    /// Specify a focused subset to prevent irrelevant features from diluting tree splits
    /// and to produce a model that generalises better on its specific signal type.
    /// </summary>
    string[]? FeatureColumns => null;
}
