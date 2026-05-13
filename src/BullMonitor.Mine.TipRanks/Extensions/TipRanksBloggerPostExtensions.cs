using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksBloggerPostExtensions
{
    internal static List<BloggerPostRecord> ToBloggerPostRecords(
        this List<TipRanksRatingDto>? ratings,
        string symbol,
        Dictionary<string, TipRanksExpertDto> experts)
    {
        if (ratings is null || ratings.Count == 0) return [];

        var results = new List<BloggerPostRecord>(ratings.Count);

        foreach (var r in ratings)
        {
            if (r.Position is null) continue;
            if (!DateTime.TryParse(r.Date, out var parsed)) continue;

            var expert = r.Expert?.Uid is { } uid && experts.TryGetValue(uid, out var e) ? e : null;

            results.Add(new BloggerPostRecord
            {
                Symbol = symbol,
                ExternalId = r.Id,
                Date = DateOnly.FromDateTime(parsed),
                Position = r.Position,
                Action = r.Action,
                BloggerName = expert?.Name,
                BloggerFirm = expert?.Firm,
                BloggerRank = expert?.Rank?.Value,
                BloggerSuccessRate = expert?.Distribution?.RatioGood,
                BloggerAvgReturn = expert?.AvgReturn,
                ArticleUrl = r.Article?.Link,
                ArticleSite = r.Article?.SiteName,
            });
        }

        return results;
    }
}
