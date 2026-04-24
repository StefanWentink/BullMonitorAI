using System.Text.Json;
using BullMonitor.ML.Configuration;
using BullMonitor.ML.Data;
using BullMonitor.ML.Labels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.ML.Registry;

/// <summary>
/// Knows about every registered ML model variant.
/// Resolves model paths, loads sidecar metrics, and exposes descriptors
/// for the admin API and Angular admin page.
/// </summary>
public sealed class MlModelRegistry(
    IOptions<MlOptions> Options,
    ILogger<MlModelRegistry> Logger)
{
    // ── All registered strategies ─────────────────────────────────────────────
    // Organised into 5 groups. Add new models here.
    // To determine the final set: train all, compare AUC and positive-rate.
    // Keep the highest-threshold variant per window — lower thresholds are dominated.
    public static readonly IReadOnlyList<ILabelStrategy> AllStrategies =
    [
        // ── Group 1: Market-relative outperformers (beats SPY) ────────────────
        // Three threshold variants — compare AUC to find the sweet spot.
        new MarketRelativeReturnStrategy(threshold: 0.06, minPrice: 10m),  // market_relative_28d_06pct
        new MarketRelativeReturnStrategy(threshold: 0.08, minPrice: 10m),  // market_relative_28d_08pct
        new MarketRelativeReturnStrategy(threshold: 0.10, minPrice: 10m),  // market_relative_28d_10pct
        new MarketRelativeReturnStrategy(threshold: 0.12, minPrice: 10m),  // market_relative_28d_12pct
        new MarketRelativeReturnStrategy(threshold: 0.14, minPrice: 10m),  // market_relative_28d_14pct
        new MarketRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),  // market_relative_28d_16pct

        // ── Group 2: Sector-relative outperformers (beats own sector ETF) ─────
        new SectorRelativeReturnStrategy(threshold: 0.06, minPrice: 10m),  // sector_relative_28d_06pct
        new SectorRelativeReturnStrategy(threshold: 0.08, minPrice: 10m),  // sector_relative_28d_08pct
        new SectorRelativeReturnStrategy(threshold: 0.10, minPrice: 10m),  // sector_relative_28d_10pct
        new SectorRelativeReturnStrategy(threshold: 0.12, minPrice: 10m),  // sector_relative_28d_12pct
        new SectorRelativeReturnStrategy(threshold: 0.14, minPrice: 10m),  // sector_relative_28d_14pct
        new SectorRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),  // sector_relative_28d_16pct

        // ── Group 3: Surge detector — momentum/delta features only ────────────
        new SignalMomentumStrategy(days: 14, threshold: 0.06, minPrice: 5m), // signal_momentum_14d_06pct
        new SignalMomentumStrategy(days: 14, threshold: 0.08, minPrice: 5m), // signal_momentum_14d_08pct
        new SignalMomentumStrategy(days: 14, threshold: 0.10, minPrice: 5m), // signal_momentum_14d_10pct
        new SignalMomentumStrategy(days: 14, threshold: 0.12, minPrice: 5m), // signal_momentum_14d_12pct
        new SignalMomentumStrategy(days: 28, threshold: 0.06, minPrice: 5m), // signal_momentum_28d_06pct
        new SignalMomentumStrategy(days: 28, threshold: 0.08, minPrice: 5m), // signal_momentum_28d_08pct
        new SignalMomentumStrategy(days: 28, threshold: 0.10, minPrice: 5m), // signal_momentum_28d_10pct
        new SignalMomentumStrategy(days: 28, threshold: 0.12, minPrice: 5m), // signal_momentum_28d_12pct

        // ── Group 4: Specialist event models ──────────────────────────────────
        new DrugPipelineStrategy(),                                                    // drug_pipeline
        new EarningsCatalystStrategy(threshold: 0.06, maxDaysUntilEarnings: 21),      // earnings_catalyst_06pct
        new EarningsCatalystStrategy(threshold: 0.08, maxDaysUntilEarnings: 21),      // earnings_catalyst_08pct
        new EarningsCatalystStrategy(threshold: 0.10, maxDaysUntilEarnings: 21),      // earnings_catalyst_10pct
        new EarningsCatalystStrategy(threshold: 0.12, maxDaysUntilEarnings: 21),      // earnings_catalyst_12pct
        new SqueezeStrategy(threshold: 0.12, minDaysToCover: 3m),                    // squeeze_14d_12pct
        new SqueezeStrategy(threshold: 0.14, minDaysToCover: 3m),                    // squeeze_14d_14pct
        new SqueezeStrategy(threshold: 0.16, minDaysToCover: 3m),                    // squeeze_14d_16pct
        new SqueezeStrategy(threshold: 0.18, minDaysToCover: 3m),                    // squeeze_14d_18pct

        // ── Group 5: Absolute outperformers (kept — validated AUC ≥ 0.76) ────
        // One variant per window — keeping only the highest-threshold (best AUC) model.
        // Lower thresholds (_08pct, _12pct, _20pct) are strictly dominated and removed.
        new AbsoluteReturnStrategy(days:  7, threshold: 0.10, minPrice: 10m),  // outperformer_7d_10pct
        new AbsoluteReturnStrategy(days:  7, threshold: 0.12, minPrice: 10m),  // outperformer_7d_12pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.14, minPrice:  8m),  // outperformer_14d_14pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.16, minPrice:  8m),  // outperformer_14d_16pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.18, minPrice:  8m),  // outperformer_14d_18pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.24, minPrice:  5m),  // outperformer_28d_24pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.26, minPrice:  5m),  // outperformer_28d_26pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.28, minPrice:  5m),  // outperformer_28d_28pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.30, minPrice:  5m),  // outperformer_28d_30pct

        // ── Group 6: Penny cohorts (specialist — dashboard flag only) ─────────
        // Only highest-threshold variant per tier (lower are dominated or near-random).
        new PennyCohortStrategy(minPrice: 0m, maxPrice:  1m, threshold: 5.00), // penny_lt1_500pct
        new PennyCohortStrategy(minPrice: 0m, maxPrice:  10m, threshold: 2.00), // penny_0to10_200pct
        new PennyCohortStrategy(minPrice: 1m, maxPrice:  10m, threshold: 2.00), // penny_1to10_200pct
        new PennyCohortStrategy(minPrice: 1m, maxPrice:  5m, threshold: 1.50), // penny_1to5_150pct
        new PennyCohortStrategy(minPrice: 5m, maxPrice: 10m, threshold: 0.50), // penny_5to10_50pct
    ];

    private static readonly JsonSerializerOptions _jsonOpts =
        new() { PropertyNameCaseInsensitive = true };

    /// <summary>Returns a descriptor (path + loaded metrics) for every registered model.</summary>
    public IReadOnlyList<MlModelDescriptor> GetAll()
        => AllStrategies.Select(s => Describe(s.ModelName)).ToList();

    /// <summary>Returns the descriptor for a single model by name, or null if unknown.</summary>
    public MlModelDescriptor? Get(string modelName)
    {
        var exists = AllStrategies.Any(s => s.ModelName == modelName);
        return exists ? Describe(modelName) : null;
    }

    /// <summary>Returns the label strategy for the given model name, or null.</summary>
    public ILabelStrategy? GetStrategy(string modelName)
        => AllStrategies.FirstOrDefault(s => s.ModelName == modelName);

    /// <summary>Resolves the absolute .zip path for a model.</summary>
    public string ModelPath(string modelName)
    {
        var baseDir = Path.GetDirectoryName(Path.GetFullPath(Options.Value.ModelPath))
                      ?? "models";
        return Path.Combine(baseDir, modelName, "model.zip");
    }

    /// <summary>Resolves the sidecar .json path for a model.</summary>
    public string SidecarPath(string modelName)
        => Path.ChangeExtension(ModelPath(modelName), ".json");

    private MlModelDescriptor Describe(string modelName)
    {
        var strategy = AllStrategies.First(s => s.ModelName == modelName);
        var modelPath = ModelPath(modelName);
        var sidecarPath = SidecarPath(modelName);

        MlModelMetrics? metrics = null;
        if (File.Exists(sidecarPath))
        {
            try
            {
                var json = File.ReadAllText(sidecarPath);
                metrics = JsonSerializer.Deserialize<MlModelMetrics>(json, _jsonOpts);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Failed to read sidecar for model {Name}", modelName);
            }
        }

        return new MlModelDescriptor(
            Name: modelName,
            Description: strategy.Description,
            ModelPath: modelPath,
            SidecarPath: sidecarPath,
            ModelExists: File.Exists(modelPath),
            Metrics: metrics);
    }
}
