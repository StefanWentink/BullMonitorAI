namespace BullMonitor.Api.Contracts;

/// <param name="Quantity">Shares traded. Positive = buy, negative = sell.</param>
/// <param name="PricePerShare">Price per share in the stock's native currency (typically USD).</param>
/// <param name="TransactionDate">UTC date/time of the transaction. Defaults to now when omitted.</param>
/// <param name="UsdEurRate">USD-to-EUR rate at time of transaction (e.g. 0.93 means $1 = €0.93). Optional.</param>
/// <param name="Note">Optional broker reference or personal note.</param>
internal record RegisterTransactionRequest(
    decimal Quantity,
    decimal PricePerShare,
    DateTime? TransactionDate,
    decimal? UsdEurRate,
    string? Note);
