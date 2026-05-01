using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions.Edgar;

namespace BullMonitor.Services.Stock.Extensions;

internal static class EdgarDataExtensions
{
    /// <summary>
    /// Flattens all concept series in <paramref name="data"/> into a list of
    /// <see cref="EdgarFundamental"/> rows ready for database insertion.
    /// Only rows whose (Concept, PeriodEnd, Form) key is NOT in
    /// <paramref name="existingKeys"/> are included, so re-syncing is purely additive.
    /// </summary>
    internal static List<EdgarFundamental> ToNewEntities(
        this EdgarFundamentalsData data,
        int stockId,
        DateOnly syncDate,
        HashSet<(string Concept, DateOnly PeriodEnd, string Form)> existingKeys)
    {
        var rows = new List<EdgarFundamental>();

        foreach (var series in AllSeries(data))
        {
            if (series is null) continue;
            foreach (var point in series.DataPoints)
            {
                if (existingKeys.Contains((series.Concept, point.End, point.Form)))
                    continue;

                rows.Add(new EdgarFundamental
                {
                    StockId      = stockId,
                    Cik          = data.Cik,
                    Concept      = series.Concept,
                    PeriodEnd    = point.End,
                    PeriodStart  = point.Start,
                    Value        = point.Value,
                    FiscalYear   = point.FiscalYear,
                    FiscalPeriod = point.FiscalPeriod,
                    Form         = point.Form,
                    Date         = syncDate,
                });
            }
        }

        return rows;
    }

    private static IEnumerable<EdgarConceptSeries?> AllSeries(EdgarFundamentalsData d)
    {
        yield return d.Revenue;
        yield return d.GrossProfit;
        yield return d.CostOfRevenue;
        yield return d.OperatingIncome;
        yield return d.NetIncome;
        yield return d.ResearchAndDevelopment;
        yield return d.SellingGeneralAdministrative;
        yield return d.IncomeTax;
        yield return d.InterestIncome;
        yield return d.EpsBasic;
        yield return d.EpsDiluted;
        yield return d.OperatingCashFlow;
        yield return d.InvestingCashFlow;
        yield return d.FinancingCashFlow;
        yield return d.CapitalExpenditures;
        yield return d.Cash;
        yield return d.TotalAssets;
        yield return d.TotalLiabilities;
        yield return d.StockholdersEquity;
        yield return d.LongTermDebt;
        yield return d.RetainedEarnings;
        yield return d.SharesOutstandingDiluted;
        yield return d.SharesOutstandingInstant;
        yield return d.DividendsPaid;
        yield return d.StockBasedCompensation;
    }
}
