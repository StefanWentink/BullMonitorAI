namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Quarterly financial ratios from TipRanks stock-financials tab.
/// Source: <c>models.stocks_financials[n].quarter[].ratios</c>.
/// Stores the ~30 most scoring-relevant ratios.
/// </summary>
public sealed class QuarterlyRatioData
{
    public int FiscalYear { get; init; }
    public int FiscalPeriod { get; init; }
    public DateOnly Date { get; init; }

    // Profitability
    public double? GrossProfitMargin { get; init; }
    public double? OperatingProfitMargin { get; init; }
    public double? NetProfitMargin { get; init; }
    public double? EbitdaMargin { get; init; }
    public double? EbitMargin { get; init; }

    // Returns
    public double? ReturnOnEquity { get; init; }
    public double? ReturnOnAssets { get; init; }
    public double? ReturnOnInvestedCapital { get; init; }
    public double? ReturnOnCapitalEmployed { get; init; }
    public double? ReturnOnTangibleAssets { get; init; }

    // Cash Flow
    public double? FreeCashFlowPerShare { get; init; }
    public double? OperatingCashFlowPerShare { get; init; }
    public double? FreeCashFlowYield { get; init; }
    public double? IncomeQuality { get; init; }
    public double? FreeCashFlowOperatingCashFlowRatio { get; init; }

    // Leverage / Solvency
    public double? DebtToEquityRatio { get; init; }
    public double? DebtToAssetsRatio { get; init; }
    public double? CurrentRatio { get; init; }
    public double? QuickRatio { get; init; }
    public double? InterestCoverageRatio { get; init; }
    public double? NetDebtToEbitda { get; init; }

    // Efficiency
    public double? AssetTurnover { get; init; }
    public double? ReceivablesTurnover { get; init; }
    public double? InventoryTurnover { get; init; }
    public double? CashConversionCycle { get; init; }

    // Valuation
    public double? PriceToEarningsRatio { get; init; }
    public double? PriceToSalesRatio { get; init; }
    public double? PriceToBookRatio { get; init; }
    public double? PriceToFreeCashFlowRatio { get; init; }
    public double? EvToEbitda { get; init; }
    public double? EvToSales { get; init; }
    public double? EarningsYield { get; init; }

    // Per-Share
    public double? RevenuePerShare { get; init; }
    public double? NetIncomePerShare { get; init; }
    public double? ShareholdersEquityPerShare { get; init; }
    public double? TangibleBookValuePerShare { get; init; }

    // R&D / SBC
    public double? ResearchAndDevelopmentToRevenue { get; init; }
    public double? StockBasedCompensationToRevenue { get; init; }
}
