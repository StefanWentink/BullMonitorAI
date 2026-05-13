using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Quarterly financial ratios from TipRanks <c>models.stocks_financials[symbol].quarter[]</c>.
/// Natural key: StockId + FiscalYear + FiscalPeriod.
/// 39 quarters (9.5 years) of pre-computed standardized ratios.
/// Stores the ~30 most scoring-relevant ratios as typed columns.
/// </summary>
public class TipRanksQuarterlyRatio : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public int FiscalYear { get; set; }
    public int FiscalPeriod { get; set; }
    public DateOnly Date { get; set; }

    // ── Profitability ────────────────────────────────────────────────────────
    public double? GrossProfitMargin { get; set; }
    public double? OperatingProfitMargin { get; set; }
    public double? NetProfitMargin { get; set; }
    public double? EbitdaMargin { get; set; }
    public double? EbitMargin { get; set; }

    // ── Returns ──────────────────────────────────────────────────────────────
    public double? ReturnOnEquity { get; set; }
    public double? ReturnOnAssets { get; set; }
    public double? ReturnOnInvestedCapital { get; set; }
    public double? ReturnOnCapitalEmployed { get; set; }
    public double? ReturnOnTangibleAssets { get; set; }

    // ── Cash Flow ────────────────────────────────────────────────────────────
    public double? FreeCashFlowPerShare { get; set; }
    public double? OperatingCashFlowPerShare { get; set; }
    public double? FreeCashFlowYield { get; set; }
    public double? IncomeQuality { get; set; }
    public double? FreeCashFlowOperatingCashFlowRatio { get; set; }

    // ── Leverage / Solvency ──────────────────────────────────────────────────
    public double? DebtToEquityRatio { get; set; }
    public double? DebtToAssetsRatio { get; set; }
    public double? CurrentRatio { get; set; }
    public double? QuickRatio { get; set; }
    public double? InterestCoverageRatio { get; set; }
    public double? NetDebtToEbitda { get; set; }

    // ── Efficiency ───────────────────────────────────────────────────────────
    public double? AssetTurnover { get; set; }
    public double? ReceivablesTurnover { get; set; }
    public double? InventoryTurnover { get; set; }
    public double? CashConversionCycle { get; set; }

    // ── Valuation ────────────────────────────────────────────────────────────
    public double? PriceToEarningsRatio { get; set; }
    public double? PriceToSalesRatio { get; set; }
    public double? PriceToBookRatio { get; set; }
    public double? PriceToFreeCashFlowRatio { get; set; }
    public double? EvToEbitda { get; set; }
    public double? EvToSales { get; set; }
    public double? EarningsYield { get; set; }

    // ── Per-Share ────────────────────────────────────────────────────────────
    public double? RevenuePerShare { get; set; }
    public double? NetIncomePerShare { get; set; }
    public double? ShareholdersEquityPerShare { get; set; }
    public double? TangibleBookValuePerShare { get; set; }

    // ── R&D / SBC ────────────────────────────────────────────────────────────
    public double? ResearchAndDevelopmentToRevenue { get; set; }
    public double? StockBasedCompensationToRevenue { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
