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
    // ── All 21 registered strategies ─────────────────────────────────────────
    // Organised into 4 groups. Add new models here — the registry handles
    // path resolution, sidecar loading and admin-page discovery automatically.
    public static readonly IReadOnlyList<ILabelStrategy> AllStrategies =
    [
        // ── Group 1: Cross-sectional relative rise (stocks ≥ $10) ────────────
        new CrossSectionalRiseStrategy(days: 14, minPrice: 10m),   // rise_14d
        new CrossSectionalRiseStrategy(days: 28, minPrice: 10m),   // rise_28d

        // ── Group 2: Specialist ───────────────────────────────────────────────
        new DrugPipelineStrategy(),                                 // drug_pipeline  (5Y)

        // ── Group 3: Absolute outperformers (stocks ≥ price floor) ───────────
        // 7-day window — min $10
        new AbsoluteReturnStrategy(days:  7, threshold: 0.08, minPrice: 10m),  // outperformer_7d_8pct
        new AbsoluteReturnStrategy(days:  7, threshold: 0.10, minPrice: 10m),  // outperformer_7d_10pct
        new AbsoluteReturnStrategy(days:  7, threshold: 0.12, minPrice: 10m),  // outperformer_7d_12pct
        // 14-day window — min $8
        new AbsoluteReturnStrategy(days: 14, threshold: 0.12, minPrice:  8m),  // outperformer_14d_12pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.15, minPrice:  8m),  // outperformer_14d_15pct
        new AbsoluteReturnStrategy(days: 14, threshold: 0.18, minPrice:  8m),  // outperformer_14d_18pct
        // 28-day window — min $5
        new AbsoluteReturnStrategy(days: 28, threshold: 0.20, minPrice:  5m),  // outperformer_28d_20pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.25, minPrice:  5m),  // outperformer_28d_25pct
        new AbsoluteReturnStrategy(days: 28, threshold: 0.30, minPrice:  5m),  // outperformer_28d_30pct

        // ── Group 4: Penny cohorts (strict price tiers, 5-year window) ────────
        // < $1 tier
        new PennyCohortStrategy(minPrice: 0m,  maxPrice:  1m, threshold: 1.00),  // penny_lt1_100pct
        new PennyCohortStrategy(minPrice: 0m,  maxPrice:  1m, threshold: 2.00),  // penny_lt1_200pct
        new PennyCohortStrategy(minPrice: 0m,  maxPrice:  1m, threshold: 5.00),  // penny_lt1_500pct
        // $1–$5 tier
        new PennyCohortStrategy(minPrice: 1m,  maxPrice:  5m, threshold: 0.50),  // penny_1to5_50pct
        new PennyCohortStrategy(minPrice: 1m,  maxPrice:  5m, threshold: 1.00),  // penny_1to5_100pct
        new PennyCohortStrategy(minPrice: 1m,  maxPrice:  5m, threshold: 1.50),  // penny_1to5_150pct
        // $5–$10 tier
        new PennyCohortStrategy(minPrice: 5m,  maxPrice: 10m, threshold: 0.30),  // penny_5to10_30pct
        new PennyCohortStrategy(minPrice: 5m,  maxPrice: 10m, threshold: 0.50),  // penny_5to10_50pct
        new PennyCohortStrategy(minPrice: 5m,  maxPrice: 10m, threshold: 0.70),  // penny_5to10_70pct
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
        var strategy   = AllStrategies.First(s => s.ModelName == modelName);
        var modelPath  = ModelPath(modelName);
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
            Name:        modelName,
            Description: strategy.Description,
            ModelPath:   modelPath,
            SidecarPath: sidecarPath,
            ModelExists: File.Exists(modelPath),
            Metrics:     metrics);
    }
}
