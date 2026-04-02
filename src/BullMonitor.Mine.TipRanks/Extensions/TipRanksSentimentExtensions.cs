using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksSentimentExtensions
{
    /// <summary>
    /// Maps <c>models.stocks[symbol].newsSentiment</c> (from the stock-news payload) to
    /// a <see cref="SentimentData"/> instance with buzz, positive/negative ratios and the
    /// TipRanks sentiment label.
    /// </summary>
    public static SentimentData ToSentimentData(
        this TipRanksNewsSentimentDto dto,
        string symbol)
    {
        return new SentimentData
        {
            Symbol = symbol,
            AsOfDate = DateTime.UtcNow,
            Score = dto.Score,
            SectorAverageScore = null,
            ArticlesMentionStock = dto.Buzz?.LastWeek,
            SentimentOverTime = [],
            PositiveRatio = dto.Positive,
            NegativeRatio = dto.Negative,
            SentimentLabel = dto.Sentiment,
            Buzz = dto.Buzz is null ? null : new SentimentBuzz
            {
                ArticlesInLastWeek = dto.Buzz.LastWeek,
                WeeklyAverage = dto.Buzz.WeeklyAvg,
                Score = dto.Buzz.Value,
                BuzzRatio = dto.Buzz.Value,
                PositiveArticlesLastWeek = dto.Buzz.Positive?.ArticlesInLastWeek
            }
        };
    }
}
