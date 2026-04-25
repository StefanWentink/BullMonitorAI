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
    // Fail fast at startup if any two strategies share a ModelName.
    // Duplicates cause silent model overwrites and wrong strategy lookups.
    static MlModelRegistry()
    {
        var duplicates = AllStrategies
            .GroupBy(s => s.ModelName)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
            throw new InvalidOperationException(
                $"Duplicate ModelName(s) in MlModelRegistry.AllStrategies: {string.Join(", ", duplicates)}. " +
                "Each strategy must have a unique ModelName.");
    }
    // ── All registered strategies ─────────────────────────────────────────────
    // THIS LIST is the single registration point for every model.
    // A strategy class that is not listed here is invisible to:
    //   • the training pipeline (TrainEndpoints)
    //   • the inference pipeline (MlRisePredictionContributor)
    //   • the Angular admin page
    // When you add or rename a strategy class, add/update the entry here.
    // Duplicate ModelName values are caught at startup — see the constructor validation.
    public static readonly IReadOnlyList<ILabelStrategy> AllStrategies =
    [
        // ── Group 0: General predictors (cross-sectional) ─────────────────────
        new CrossSectionalTopQuintileStrategy(),          // rise_prediction
        new ExplosiveGainStrategy(),                      // explosive_gains

        // ── Group 1: Market-relative outperformers (beats SPY) ────────────────
        // Requires SPY prices in StockPrice. Skipped gracefully when absent.
        new MarketRelativeReturnStrategy(threshold: 0.06, minPrice: 10m),  // market_relative_28d_06pct
        new MarketRelativeReturnStrategy(threshold: 0.08, minPrice: 10m),  // market_relative_28d_08pct
        new MarketRelativeReturnStrategy(threshold: 0.10, minPrice: 10m),  // market_relative_28d_10pct
        new MarketRelativeReturnStrategy(threshold: 0.12, minPrice: 10m),  // market_relative_28d_12pct
        new MarketRelativeReturnStrategy(threshold: 0.14, minPrice: 10m),  // market_relative_28d_14pct
        new MarketRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),  // market_relative_28d_16pct

        // ── Group 2: Sector-relative outperformers (beats own sector ETF) ─────
        // Requires SPDR ETF prices in StockPrice. Skipped gracefully when absent.
        new SectorRelativeReturnStrategy(threshold: 0.06, minPrice: 10m),  // sector_relative_28d_06pct
        new SectorRelativeReturnStrategy(threshold: 0.08, minPrice: 10m),  // sector_relative_28d_08pct
        new SectorRelativeReturnStrategy(threshold: 0.10, minPrice: 10m),  // sector_relative_28d_10pct
        new SectorRelativeReturnStrategy(threshold: 0.12, minPrice: 10m),  // sector_relative_28d_12pct
        new SectorRelativeReturnStrategy(threshold: 0.14, minPrice: 10m),  // sector_relative_28d_14pct
        new SectorRelativeReturnStrategy(threshold: 0.16, minPrice: 10m),  // sector_relative_28d_16pct

        // ── Group 3: Surge detector — momentum/delta features only ────────────
        // Requires SPY prices for relative labels.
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

        // ── Group 5: Absolute outperformers (validated AUC ≥ 0.76) ───────────
        new AbsoluteReturnStrategy(days:  7, threshold: 0.10, minPrice: 10m),  // outperformer_7d_10pct
        new AbsoluteReturnStrategy(days:  7, threshold: 0.12, minPrice: 10m),  // outperformer_7d_12pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.14, minPrice:  8m),  // outperformer_14d_14pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.16, minPrice:  8m),  // outperformer_14d_16pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.18, minPrice:  8m),  // outperformer_14d_18pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.24, minPrice:  5m),  // outperformer_28d_24pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.26, minPrice:  5m),  // outperformer_28d_26pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.28, minPrice:  5m),  // outperformer_28d_28pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.30, minPrice:  5m),  // outperformer_28d_30pct

        // ── Group 6: Penny cohorts (dashboard flag only) ──────────────────────
        new PennyCohortStrategy(minPrice: 0m, maxPrice:  1m, threshold: 5.00), // penny_lt1_500pct
        new PennyCohortStrategy(minPrice: 0m, maxPrice: 10m, threshold: 2.00), // penny_0to10_200pct
        new PennyCohortStrategy(minPrice: 1m, maxPrice: 10m, threshold: 2.00), // penny_1to10_200pct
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
