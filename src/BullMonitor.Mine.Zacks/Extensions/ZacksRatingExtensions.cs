using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Zacks.Dtos;

namespace BullMonitor.Mine.Zacks.Extensions;

internal static class ZacksRatingExtensions
{
    private const string ZacksAnalystFirm = "Zacks Investment Research";

    /// <summary>
    /// Maps a Zacks quote entry to a <see cref="RatingConsensus"/> using the proprietary Zacks Rank.
    /// Rank 1–2 = Buy, Rank 3 = Hold, Rank 4–5 = Sell (TotalAnalysts is always 1).
    /// </summary>
    internal static RatingConsensus? ToRatingConsensus(this ZacksQuoteEntryDto dto, string symbol)
    {
        if (!int.TryParse(dto.ZacksRank, out var rank)) return null;

        var (buy, hold, sell, label) = MapRank(rank);

        return new RatingConsensus
        {
            Symbol = symbol,
            AsOfDate = DateOnly.FromDateTime(DateTime.Today),
            BuyCount = buy,
            HoldCount = hold,
            SellCount = sell,
            ConsensusRating = label,
        };
    }

    /// <summary>
    /// Creates a single <see cref="RatingEvent"/> representing the current Zacks Rank state.
    /// Historical rank changes are not available from this endpoint.
    /// </summary>
    internal static RatingEvent ToRatingEvent(this ZacksQuoteEntryDto dto, string symbol)
        => new()
        {
            Symbol = symbol,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            AnalystFirm = ZacksAnalystFirm,
            NewRating = dto.ZacksRankText ?? MapRankText(dto.ZacksRank),
            Action = RatingAction.Reiterated,
        };

    // ── Zacks Rank → consensus label mapping ─────────────────────────────────

    private static (int buy, int hold, int sell, string label) MapRank(int rank) => rank switch
    {
        1 => (1, 0, 0, "strongBuy"),
        2 => (1, 0, 0, "moderateBuy"),
        3 => (0, 1, 0, "hold"),
        4 => (0, 0, 1, "moderateSell"),
        5 => (0, 0, 1, "strongSell"),
        _ => (0, 1, 0, "hold")
    };

    private static string MapRankText(string? rank) => rank switch
    {
        "1" => "Strong Buy",
        "2" => "Buy",
        "3" => "Hold",
        "4" => "Sell",
        "5" => "Strong Sell",
        _ => "Hold"
    };
}
