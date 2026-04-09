namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Records a single buy or sell transaction in the user's personal portfolio.
/// Positive <see cref="Quantity"/> = buy; negative = sell.
/// </summary>
public class StockTransaction : AuditableEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>
    /// Number of shares transacted. Positive = buy, negative = sell.
    /// Fractional shares are supported (6 decimal places).
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>Price paid/received per share in the stock's native currency (typically USD).</summary>
    public decimal PricePerShare { get; set; }

    /// <summary>UTC date and time of the transaction.</summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>
    /// USD-to-EUR exchange rate at the time of the transaction
    /// (e.g. 0.93 means $1.00 = €0.93).  Null when not recorded.
    /// </summary>
    public decimal? UsdEurRate { get; set; }

    /// <summary>Optional note — broker reference, strategy label, etc.</summary>
    public string? Note { get; set; }

    public Stock Stock { get; set; } = null!;
}
