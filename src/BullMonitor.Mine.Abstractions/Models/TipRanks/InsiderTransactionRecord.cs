namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// An individual insider buy or sell transaction as reported to the SEC via TipRanks.
/// Stored per-transaction so historical patterns and cluster signals can be recomputed
/// without re-fetching the provider.
/// </summary>
public sealed class InsiderTransactionRecord
{
    public required string Symbol { get; init; }
    public string? ExternalId { get; init; }
    public DateOnly TransactionDate { get; init; }

    /// <summary>"Buy" | "Sell".</summary>
    public required string TransactionType { get; init; }

    /// <summary>"informativeBuy" | "uninformativeBuy" | "informativeSell" | "uninformativeSell" | null when unavailable.</summary>
    public string? ActionType { get; init; }

    public long? SharesAmount { get; init; }
    public string? InsiderName { get; init; }

    /// <summary>e.g. "Director", "Officer", "10% Owner".</summary>
    public string? InsiderRole { get; init; }
}
