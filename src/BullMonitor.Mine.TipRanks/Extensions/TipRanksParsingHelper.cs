using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

/// <summary>
/// Shared parsing helpers for TipRanks date values.
/// </summary>
internal static class TipRanksParsingHelper
{
    internal static bool TryParseDate(string s, out DateOnly result)
    {
        if (DateOnly.TryParse(s, out result)) return true;
        if (DateTime.TryParse(s, null, DateTimeStyles.RoundtripKind, out var dt))
        {
            result = DateOnly.FromDateTime(dt);
            return true;
        }
        result = default;
        return false;
    }

    internal static string? NormalizeConsensusLabel(string? id)
        => id switch
        {
            "strongBuy" => "Strong Buy",
            "moderateBuy" => "Moderate Buy",
            "hold" => "Hold",
            "moderateSell" => "Moderate Sell",
            "strongSell" => "Strong Sell",
            null => null,
            _ => id
        };
}
