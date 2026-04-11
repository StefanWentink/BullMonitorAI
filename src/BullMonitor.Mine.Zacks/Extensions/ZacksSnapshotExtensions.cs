using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Zacks;
using BullMonitor.Mine.Zacks.Dtos;

namespace BullMonitor.Mine.Zacks.Extensions;

internal static class ZacksSnapshotExtensions
{
    internal static ZacksSnapshotData ToSnapshotData(this ZacksQuoteEntryDto dto, string symbol)
    {
        var rank = int.TryParse(dto.ZacksRank, out var r) && r is >= 1 and <= 5
            ? (byte?)r
            : null;

        return new ZacksSnapshotData
        {
            Symbol                  = symbol,
            ZacksRank               = rank,
            ZacksRankText           = dto.ZacksRankText,
            Last                    = ZacksParsingHelper.ParseDecimal(dto.Last),
            PreviousClose           = ZacksParsingHelper.ParseDecimal(dto.PreviousClose),
            Change                  = ZacksParsingHelper.ParseDecimal(dto.NetChange),
            ChangePercent           = ZacksParsingHelper.ParseDecimal(dto.PercentNetChange),
            Volume                  = ZacksParsingHelper.ParseLong(dto.Volume),
            ForwardPeRatio          = ZacksParsingHelper.ParseDecimal(dto.ForwardPeRatio),
            TrailingEps             = ZacksParsingHelper.ParseDecimal(dto.TrailingEps),
            DividendYield           = ZacksParsingHelper.ParseDecimal(dto.DividendYield) is decimal dy ? dy / 100m : null,
            MarketCap               = ParseMarketCap(dto),
            FiftyTwoWeekHigh        = ZacksParsingHelper.ParseDecimal(dto.Source?.Sungard?.YearHigh),
            FiftyTwoWeekLow         = ZacksParsingHelper.ParseDecimal(dto.Source?.Sungard?.YearLow),
            Volatility              = ZacksParsingHelper.ParseDecimal(dto.Source?.Sungard?.Volatility),
            NextEarningsDate        = ZacksParsingHelper.ParseDate(dto.ConfirmedReportingDate),
            AfterHoursPrice         = ZacksParsingHelper.ParseDecimal(dto.Source?.Bats?.AfterHoursPrice),
            AfterHoursChangePercent = ZacksParsingHelper.ParseDecimal(dto.AfterHoursPercentNetChange),
        };
    }

    private static decimal? ParseMarketCap(ZacksQuoteEntryDto dto)
    {
        var cap = dto.MarketCap;
        if (cap.ValueKind == JsonValueKind.Number && cap.TryGetDecimal(out var num)) return num;
        if (cap.ValueKind == JsonValueKind.String) return ZacksParsingHelper.ParseDecimal(cap.GetString());
        return ZacksParsingHelper.ParseDecimal(dto.Source?.Sungard?.MarketCap);
    }
}
