namespace BullMonitor.Data.Analysis.Services;

using System.Reflection;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Interfaces;
using Microsoft.Extensions.Logging;

/// <summary>
/// Provides score contributor diagnostic metadata for transparency.
/// Since ML contributors are currently disabled (F1 ≈ 0), this service
/// collects model-readiness status (loaded, applicable, AUC thresholds, proxy status)
/// without claiming active score contributions.
/// 
/// Once contributors are re-enabled via BACKLOG.md E-07, this can be extended
/// to capture actual per-contributor ComputeAsync results.
/// </summary>
public sealed class ScoreContributorDiagnosticService(
    IEnumerable<IScoreContributor> contributors,
    ILogger<ScoreContributorDiagnosticService> logger)
{
    /// <summary>
    /// Builds a score contribution breakdown showing model readiness, diagnostics,
    /// and (when re-enabled) actual per-contributor score participation.
    /// 
    /// Currently returns model-readiness metadata only since contributors are disabled.
    /// </summary>
    public async Task<ScoreContributionBreakdown> BuildContributionBreakdownAsync(
        StockAnalysisData data,
        CancellationToken cancellationToken = default)
    {
        var contributorList = contributors.ToList();
        if (contributorList.Count == 0)
        {
            return new ScoreContributionBreakdown
            {
                IdeasNote = "No contributors registered."
            };
        }

        var details = new List<ContributorDetail>();
        var proxyItems = new List<string>();

        foreach (var contributor in contributorList)
        {
            // Try to get IsLoaded status via reflection (exists on ML contributors)
            var isLoadedProp = contributor.GetType().GetProperty("IsLoaded", BindingFlags.Public | BindingFlags.IgnoreCase);
            var isLoaded = isLoadedProp?.GetValue(contributor) as bool? ?? true;

            var detail = new ContributorDetail
            {
                Name = contributor.Name,
                Weight = contributor.Weight,
                IsLoaded = isLoaded,
                IsApplicable = true, // Determined by caller if needed
                Reason = null, // Would be populated when contributors fire
                SubModels = [],
                Category = GetCategoryForContributor(contributor.Name),
                IconEmoji = GetIconForContributor(contributor.Name),
                IsProxyImplementation = IsProxyImplementation(contributor.Name),
                FaithfulImplementationBacklogItem = GetFaithfulImplementationItem(contributor.Name)
            };

            // TODO: Once ML contributors are re-enabled (E-07), capture actual ComputeAsync result:
            // var result = await contributor.ComputeAsync(data, cancellationToken);
            // if (result != null)
            // {
            //     detail.ContributedScore = result.Score;
            //     detail.Reason = BuildReasonFromContributor(contributor, result);
            //     detail.SubModels = ExtractSubModels(result.SubScores);
            // }

            details.Add(detail);

            if (detail.IsProxyImplementation)
            {
                proxyItems.Add($"{contributor.Name} (proxy)");
            }
        }

        var ideasNote = buildIdeasNote(proxyItems);

        return new ScoreContributionBreakdown
        {
            Contributors = details,
            IdeasNote = ideasNote
        };
    }

    private static string? GetCategoryForContributor(string name) =>
        name switch
        {
            "DefensiveOverlay" => "Defensive Gate",
            "ConsensusMomentum" => "Analyst Consensus",
            "OutperformerMl" => "Relative Strength",
            _ => null
        };

    private static string? GetIconForContributor(string name) =>
        name switch
        {
            "DefensiveOverlay" => "🛡️",
            "ConsensusMomentum" => "💡",
            "OutperformerMl" => "🚀",
            _ => null
        };

    private static bool IsProxyImplementation(string name) =>
        name is "DefensiveOverlay" or "ConsensusMomentum";

    private static string? GetFaithfulImplementationItem(string name) =>
        name switch
        {
            "DefensiveOverlay" => "E-3X-Idea5-Implementation",
            "ConsensusMomentum" => "E-3X-Idea3-FaithfulRetest",
            _ => null
        };

    private static string buildIdeasNote(List<string> proxyItems)
    {
        if (proxyItems.Count == 0)
            return "All implementations are production-ready.";

        var proxyList = string.Join(", ", proxyItems);
        return $"{proxyList} active as proxies pending faithful versions. " +
               "See BACKLOG.md for roadmap.";
    }
}
