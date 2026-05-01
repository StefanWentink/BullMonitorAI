using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One XBRL financial fact from SEC EDGAR for a single stock.
/// Each row represents one reported value for one GAAP concept in one filing period.
/// The combination (StockId, Concept, PeriodEnd, Form) is unique.
/// Historical rows are never deleted; new filings are inserted incrementally.
/// </summary>
public class EdgarFundamental : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>
    /// Zero-padded 10-digit CIK for this stock in the EDGAR system.
    /// Stored for diagnostics / cross-referencing without a second lookup.
    /// </summary>
    public string Cik { get; set; } = string.Empty;

    /// <summary>US-GAAP concept name, e.g. "Revenues", "NetIncomeLoss", "EarningsPerShareDiluted".</summary>
    public string Concept { get; set; } = string.Empty;

    /// <summary>Fiscal period end date (the "end" field in EDGAR). Primary time axis.</summary>
    public DateOnly PeriodEnd { get; set; }

    /// <summary>Fiscal period start date (null for point-in-time balance sheet values).</summary>
    public DateOnly? PeriodStart { get; set; }

    /// <summary>Reported value in the native unit (USD, shares, USD/shares).</summary>
    public decimal Value { get; set; }

    /// <summary>Fiscal year as reported (e.g. 2025). May be null for very old filings.</summary>
    public int? FiscalYear { get; set; }

    /// <summary>Fiscal period label: "FY", "Q1", "Q2", "Q3", "Q4".</summary>
    public string? FiscalPeriod { get; set; }

    /// <summary>SEC form type that produced this fact: "10-K", "10-Q", "20-F", etc.</summary>
    public string Form { get; set; } = string.Empty;

    /// <summary>
    /// Date on which this row was first inserted.
    /// Used for freshness checks — if any row for this stock has SyncDate &gt;= (today − 7 days),
    /// the stock is considered up-to-date and is skipped on the next sync run.
    /// </summary>
    public DateOnly Date { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
