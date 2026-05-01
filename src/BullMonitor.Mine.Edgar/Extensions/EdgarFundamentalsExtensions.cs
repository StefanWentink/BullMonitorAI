using System.Text.Json.Nodes;
using BullMonitor.Mine.Abstractions.Edgar;
using BullMonitor.Mine.Edgar.Dtos;

namespace BullMonitor.Mine.Edgar.Extensions;

/// <summary>
/// Maps the raw <see cref="EdgarCompanyFactsDto"/> into <see cref="EdgarFundamentalsData"/>.
/// The EDGAR companyfacts payload contains all XBRL concepts ever filed. This extension
/// extracts the ~25 most analytically valuable concepts into strongly-typed series.
/// All parsing is null-safe; a missing or malformed concept returns null for that series.
/// </summary>
internal static class EdgarFundamentalsExtensions
{
    // ── Concept maps — primary name, then fallbacks (ordered by preference) ──

    private static readonly string[] RevenueConceptMap =
    [
        "Revenues",
        "RevenueFromContractWithCustomerExcludingAssessedTax",
        "SalesRevenueNet",
        "RevenueFromContractWithCustomerIncludingAssessedTax"
    ];

    private static readonly string[] CapExConceptMap =
    [
        "PaymentsToAcquirePropertyPlantAndEquipment",
        "CapitalExpenditureDiscontinuedOperations"
    ];

    private static readonly string[] SharesDilutedConceptMap =
    [
        "WeightedAverageNumberOfDilutedSharesOutstanding",
        "WeightedAverageNumberOfSharesOutstandingDiluted"
    ];

    // ── Main mapping ──────────────────────────────────────────────────────────

    public static EdgarFundamentalsData ToFundamentalsData(
        this EdgarCompanyFactsDto dto,
        string symbol)
    {
        var usGaap = dto.Facts?["us-gaap"];
        var dei    = dto.Facts?["dei"];

        return new EdgarFundamentalsData
        {
            Symbol      = symbol,
            Cik         = dto.Cik.ToString("D10"),
            EntityName  = dto.EntityName ?? symbol,

            // Income statement
            Revenue                     = ExtractFirst(usGaap, RevenueConceptMap, "USD"),
            GrossProfit                 = Extract(usGaap, "GrossProfit", "USD"),
            CostOfRevenue               = Extract(usGaap, "CostOfRevenue", "USD"),
            OperatingIncome             = Extract(usGaap, "OperatingIncomeLoss", "USD"),
            NetIncome                   = Extract(usGaap, "NetIncomeLoss", "USD"),
            ResearchAndDevelopment      = Extract(usGaap, "ResearchAndDevelopmentExpense", "USD"),
            SellingGeneralAdministrative= Extract(usGaap, "SellingGeneralAndAdministrativeExpense", "USD"),
            IncomeTax                   = Extract(usGaap, "IncomeTaxExpenseBenefit", "USD"),
            InterestIncome              = Extract(usGaap, "InvestmentIncomeInterest", "USD"),

            // EPS
            EpsBasic   = Extract(usGaap, "EarningsPerShareBasic", "USD/shares"),
            EpsDiluted = Extract(usGaap, "EarningsPerShareDiluted", "USD/shares"),

            // Cash flows
            OperatingCashFlow  = Extract(usGaap, "NetCashProvidedByUsedInOperatingActivities", "USD"),
            InvestingCashFlow  = Extract(usGaap, "NetCashProvidedByUsedInInvestingActivities", "USD"),
            FinancingCashFlow  = Extract(usGaap, "NetCashProvidedByUsedInFinancingActivities", "USD"),
            CapitalExpenditures= ExtractFirst(usGaap, CapExConceptMap, "USD"),

            // Balance sheet
            Cash               = Extract(usGaap, "CashAndCashEquivalentsAtCarryingValue", "USD"),
            TotalAssets        = Extract(usGaap, "Assets", "USD"),
            TotalLiabilities   = Extract(usGaap, "Liabilities", "USD"),
            StockholdersEquity = Extract(usGaap, "StockholdersEquity", "USD"),
            LongTermDebt       = Extract(usGaap, "LongTermDebt", "USD"),
            RetainedEarnings   = Extract(usGaap, "RetainedEarningsAccumulatedDeficit", "USD"),

            // Shares
            SharesOutstandingDiluted = ExtractFirst(usGaap, SharesDilutedConceptMap, "shares"),
            SharesOutstandingInstant = Extract(dei, "EntityCommonStockSharesOutstanding", "shares"),

            // Shareholder returns
            DividendsPaid        = Extract(usGaap, "DividendsCommonStockCash", "USD"),
            StockBasedCompensation = Extract(usGaap, "ShareBasedCompensation", "USD"),
        };
    }

    // ── Extraction helpers ────────────────────────────────────────────────────

    /// <summary>
    /// Extracts a concept series from <paramref name="taxonomy"/>, trying each name in
    /// <paramref name="conceptNames"/> until one is found that has data for <paramref name="unit"/>.
    /// </summary>
    private static EdgarConceptSeries? ExtractFirst(
        JsonNode? taxonomy, string[] conceptNames, string unit)
    {
        foreach (var name in conceptNames)
        {
            var series = Extract(taxonomy, name, unit);
            if (series is not null) return series;
        }
        return null;
    }

    /// <summary>
    /// Extracts and parses a single concept time series.
    /// Returns null when the concept or the specified unit is absent.
    /// Data points are sorted ascending by period-end date and deduplicated
    /// (keeping the most-recently-filed value for each unique end date + form type).
    /// </summary>
    private static EdgarConceptSeries? Extract(
        JsonNode? taxonomy, string concept, string unit)
    {
        if (taxonomy is null) return null;

        var conceptNode = taxonomy[concept];
        if (conceptNode is null) return null;

        var label       = conceptNode["label"]?.GetValue<string>() ?? concept;
        var unitsNode   = conceptNode["units"];
        var unitArray   = unitsNode?[unit]?.AsArray();
        if (unitArray is null || unitArray.Count == 0) return null;

        var points = unitArray
            .OfType<JsonNode>()
            .Select(ParseDataPoint)
            .Where(p => p.HasValue)
            .Select(p => p!.Value)
            // Deduplicate: for the same (end, form) keep the latest filing.
            .GroupBy(p => (p.End, p.Form))
            .Select(g => g.OrderByDescending(p => p.End).First())
            .OrderBy(p => p.End)
            .ToList();

        if (points.Count == 0) return null;

        return new EdgarConceptSeries
        {
            Concept    = concept,
            Label      = label,
            Unit       = unit,
            DataPoints = points,
        };
    }

    private static EdgarDataPoint? ParseDataPoint(JsonNode node)
    {
        try
        {
            var endStr = node["end"]?.GetValue<string>();
            if (!DateOnly.TryParse(endStr, out var end)) return null;

            var valNode = node["val"];
            if (valNode is null) return null;
            var val = valNode.GetValueKind() == System.Text.Json.JsonValueKind.Number
                ? (decimal)valNode.GetValue<double>()
                : decimal.TryParse(valNode.GetValue<string>(), out var parsed) ? parsed : (decimal?)null;
            if (val is null) return null;

            DateOnly? start = null;
            var startStr = node["start"]?.GetValue<string>();
            if (DateOnly.TryParse(startStr, out var s)) start = s;

            var fy   = node["fy"]?.GetValue<int?>();
            var fp   = node["fp"]?.GetValue<string>();
            var form = node["form"]?.GetValue<string>() ?? string.Empty;

            return new EdgarDataPoint(end, start, val.Value, fy, fp, form);
        }
        catch
        {
            return null;
        }
    }
}
