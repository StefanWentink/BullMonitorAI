using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Finra.Dtos;

namespace BullMonitor.Mine.Finra.Extensions;

internal static class FinraThresholdListExtensions
{
    internal static FinraThresholdListData? ToDomainModel(this FinraThresholdListRecordDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.IssueSymbolIdentifier))
            return null;

        if (!DateOnly.TryParseExact(dto.TradeDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var tradeDate))
            return null;

        return new FinraThresholdListData
        {
            Symbol              = dto.IssueSymbolIdentifier,
            TradeDate           = tradeDate,
            RegShoThresholdFlag = dto.RegShoThresholdFlag,
            Rule4320Flag        = dto.Rule4320Flag,
            ThresholdListFlag   = dto.ThresholdListFlag,
            MarketClassCode     = dto.MarketClassCode,
        };
    }
}
