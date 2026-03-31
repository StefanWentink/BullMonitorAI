namespace BullMonitor.Services.Stock.Models;

/// <summary>
/// Result of a stock import operation
/// </summary>
public class StockImportResult
{
    public bool IsSuccess { get; init; }
    public string? ErrorMessage { get; init; }
    public int ItemsImported { get; init; }
    public int ItemsSkipped { get; init; }
    public int ItemsUpdated { get; init; }
    public TimeSpan Duration { get; init; }
    public Dictionary<string, object> Metadata { get; init; } = [];

    public static StockImportResult Success(int imported, int skipped = 0, int updated = 0, TimeSpan? duration = null)
    {
        return new StockImportResult
        {
            IsSuccess = true,
            ItemsImported = imported,
            ItemsSkipped = skipped,
            ItemsUpdated = updated,
            Duration = duration ?? TimeSpan.Zero
        };
    }

    public static StockImportResult Failure(string errorMessage)
    {
        return new StockImportResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
