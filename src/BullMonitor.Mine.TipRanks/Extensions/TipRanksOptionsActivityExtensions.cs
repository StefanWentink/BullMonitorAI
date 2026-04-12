using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksOptionsActivityExtensions
{
    // Data is a list of individual option contracts from
    // models.stocks_extra[n].options.activities.data[].
    // Aggregate call/put volumes and compute ratio.

    internal static OptionsActivityData? ToOptionsActivityData(
        this List<TipRanksOptionContractDto>? contracts, string symbol)
    {
        if (contracts is null || contracts.Count == 0) return null;

        var callVolume = contracts
            .Where(c => string.Equals(c.Type, "call", StringComparison.OrdinalIgnoreCase))
            .Sum(c => c.Volume ?? 0L);

        var putVolume = contracts
            .Where(c => string.Equals(c.Type, "put", StringComparison.OrdinalIgnoreCase))
            .Sum(c => c.Volume ?? 0L);

        // Use the most recent lastTrade date as the snapshot date.
        // The API returns ISO-8601 datetime strings so fall back to DateTime.TryParse.
        var latestTrade = contracts
            .Where(c => c.LastTrade is not null)
            .Select(c => TryParseDate(c.LastTrade!, out var d) ? d : (DateOnly?)null)
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .DefaultIfEmpty(DateOnly.FromDateTime(DateTime.UtcNow))
            .Max();

        return new OptionsActivityData
        {
            Symbol       = symbol,
            Date         = latestTrade,
            CallVolume   = callVolume > 0 ? callVolume : null,
            PutVolume    = putVolume  > 0 ? putVolume  : null,
            PutCallRatio = callVolume > 0 ? (double)putVolume / callVolume : null,
        };
    }

    private static bool TryParseDate(string s, out DateOnly result)
    {
        if (DateOnly.TryParse(s, out result)) return true;
        if (DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
        {
            result = DateOnly.FromDateTime(dt);
            return true;
        }
        result = default;
        return false;
    }
}
