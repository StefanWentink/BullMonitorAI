using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Read-only queries specific to the FINRA short-interest table.
/// </summary>
public interface IFinraShortInterestQueryService : IRatingQueryService<FinraShortInterest>
{
    /// <summary>Returns the most recent settlement date stored, or <see langword="null"/> if the table is empty.</summary>
    Task<DateOnly?> GetLatestSettlementDate(CancellationToken cancellationToken);

    /// <summary>Returns <see langword="true"/> when a row already exists for the given stock / settlement date pair.</summary>
    Task<bool> HasSettlementDate(int stockId, DateOnly settlementDate, CancellationToken cancellationToken);
}
