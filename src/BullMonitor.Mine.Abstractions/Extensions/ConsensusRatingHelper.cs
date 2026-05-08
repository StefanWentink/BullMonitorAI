namespace BullMonitor.Mine.Abstractions.Extensions;

/// <summary>
/// Shared consensus rating and rating-action helpers used by multiple providers.
/// </summary>
public static class ConsensusRatingHelper
{
    /// <summary>
    /// Calculates a consensus rating label from analyst counts.
    /// Uses three-dimension thresholds (buy%, hold%, sell%) for nuanced classification.
    /// </summary>
    public static string? CalculateConsensusRating(
        int buyCount,
        int holdCount,
        int sellCount,
        int totalAnalysts)
    {
        if (totalAnalysts == 0)
            return null;

        var buyPercentage = (double)buyCount / totalAnalysts;
        var sellPercentage = (double)sellCount / totalAnalysts;
        var holdPercentage = (double)holdCount / totalAnalysts;

        return (buyPercentage, holdPercentage, sellPercentage) switch
        {
            ( >= 0.7, _, < 0.15) => "Strong Buy",
            ( >= 0.5, _, < 0.25) => "Buy",
            ( >= 0.4, <= 0.4, < 0.3) => "Moderate Buy",
            ( < 0.15, _, >= 0.7) => "Strong Sell",
            ( < 0.25, _, >= 0.5) => "Sell",
            ( < 0.3, <= 0.4, >= 0.4) => "Moderate Sell",
            _ => "Hold"
        };
    }

    /// <summary>
    /// Maps a raw action keyword (e.g. "up", "upgrade", "downgraded") to a <see cref="RatingAction"/>.
    /// </summary>
    public static RatingAction DetermineRatingAction(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
            return RatingAction.Maintained;

        return action.ToLowerInvariant() switch
        {
            "up" or "upgrade" or "upgraded" => RatingAction.Upgrade,
            "down" or "downgrade" or "downgraded" => RatingAction.Downgrade,
            "init" or "initiated" or "initiates" => RatingAction.Initiated,
            "main" or "maintained" or "maintains" => RatingAction.Maintained,
            "reit" or "reiterated" or "reiterates" => RatingAction.Reiterated,
            _ => RatingAction.Maintained
        };
    }
}
