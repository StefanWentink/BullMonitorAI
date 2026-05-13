using BullMonitor.Services.Stock.Models;

namespace BullMonitor.SyncWorker.Extensions;

internal static class StockImportResultExtensions
{
    internal static IResult ToApiResult(this StockImportResult result) =>
        result.IsSuccess
            ? Results.Ok(new
            {
                result.ItemsImported,
                result.ItemsSkipped,
                result.ItemsUpdated,
                DurationSeconds = result.Duration.TotalSeconds,
            })
            : Results.Problem(result.ErrorMessage);
}
