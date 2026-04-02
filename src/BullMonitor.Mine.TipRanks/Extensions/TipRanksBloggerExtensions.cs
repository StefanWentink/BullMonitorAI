using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksBloggerExtensions
{
    internal static BloggerSentimentData? ToBloggerSentimentData(this TipRanksBloggerOpinionsDto? dto, string symbol)
    {
        if (dto?.Consensus is null) return null;

        var c = dto.Consensus;
        return new BloggerSentimentData
        {
            Symbol        = symbol,
            AsOfDate      = DateTime.UtcNow,
            Signal        = c.Signal,
            PositiveCount = c.Positive,
            NeutralCount  = c.Neutral,
            NegativeCount = c.Negative,
            TotalCount    = c.Total,
            RatioPositive = c.RatioPositive,
        };
    }
}
