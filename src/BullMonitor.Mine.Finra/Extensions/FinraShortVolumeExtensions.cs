using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Finra.Dtos;

namespace BullMonitor.Mine.Finra.Extensions;

internal static class FinraShortVolumeExtensions
{
    /// <summary>
    /// Maps a single FINRA <c>regShoDaily</c> DTO row to a per-venue domain model.
    /// Multiple venue rows for the same date are aggregated in the provider via
    /// <c>GroupBy(TradeDate)</c> after all rows have been mapped.
    /// Returns <see langword="null"/> when the trade date is missing or unparseable.
    /// </summary>
    internal static FinraShortVolumeDailyData? ToDomainModel(this FinraShortVolumeDailyRecordDto dto)
    {
        if (dto.TradeReportDate is null) return null;
        if (!DateOnly.TryParseExact(dto.TradeReportDate, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var date)) return null;

        var shortQty = dto.ShortParQuantity ?? 0m;
        var totalQty = dto.TotalParQuantity ?? 0m;

        return new FinraShortVolumeDailyData
        {
            TradeDate = date,
            ShortParQuantity = shortQty,
            TotalParQuantity = totalQty,
            ShortVolumeRatio = totalQty > 0
            ? Math.Round(shortQty / totalQty, 6)
            : 0m,
        };
    }
}
