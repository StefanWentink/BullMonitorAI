using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Services.Stock.Extensions;

internal static class StockPriceDataExtensions
{
    internal static StockPrice ToEntity(this StockPriceData data, int stockId) =>
        new()
        {
            StockId       = stockId,
            Date          = data.Date.Date,
            Open          = data.Open,
            High          = data.High,
            Low           = data.Low,
            Close         = data.Close,
            AdjustedClose = data.AdjustedClose,
            Volume        = data.Volume
        };
}
