using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Finra.Dtos;

namespace BullMonitor.Mine.Finra.Extensions;

internal static class FinraShortInterestExtensions
{
    internal static FinraShortInterestData? ToDomainModel(this FinraShortInterestRecordDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SymbolCode))
            return null;

        if (!DateOnly.TryParseExact(dto.SettlementDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var settlementDate))
            return null;

        return new FinraShortInterestData
        {
            Symbol                       = dto.SymbolCode,
            SettlementDate               = settlementDate,
            CurrentShortPositionQuantity  = dto.CurrentShortPositionQuantity,
            PreviousShortPositionQuantity = dto.PreviousShortPositionQuantity,
            AverageDailyVolumeQuantity    = dto.AverageDailyVolumeQuantity,
            DaysToCoverQuantity           = dto.DaysToCoverQuantity,
            ChangePercent                 = dto.ChangePercent,
            MarketClassCode               = dto.MarketClassCode,
        };
    }
}
