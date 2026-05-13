using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using System.Globalization;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksFinancialsExtensions
{
    internal static List<QuarterlyRatioData> ToQuarterlyRatios(
        this TipRanksStocksFinancialsDto? financials)
    {
        if (financials?.Quarter is null || financials.Quarter.Count == 0) return [];

        var results = new List<QuarterlyRatioData>(financials.Quarter.Count);

        foreach (var q in financials.Quarter)
        {
            if (q.FiscalYear is null || q.FiscalPeriod is null || q.Ratios is null) continue;
            if (!DateTime.TryParse(q.FiscalPeriodEndDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) continue;

            var r = q.Ratios;

            results.Add(new QuarterlyRatioData
            {
                FiscalYear = q.FiscalYear.Value,
                FiscalPeriod = q.FiscalPeriod.Value,
                Date = DateOnly.FromDateTime(parsed),
                GrossProfitMargin = r.GrossProfitMargin,
                OperatingProfitMargin = r.OperatingProfitMargin,
                NetProfitMargin = r.NetProfitMargin,
                EbitdaMargin = r.EbitdaMargin,
                EbitMargin = r.EbitMargin,
                ReturnOnEquity = r.ReturnOnEquity,
                ReturnOnAssets = r.ReturnOnAssets,
                ReturnOnInvestedCapital = r.ReturnOnInvestedCapital,
                ReturnOnCapitalEmployed = r.ReturnOnCapitalEmployed,
                ReturnOnTangibleAssets = r.ReturnOnTangibleAssets,
                FreeCashFlowPerShare = r.FreeCashFlowPerShare,
                OperatingCashFlowPerShare = r.OperatingCashFlowPerShare,
                FreeCashFlowYield = r.FreeCashFlowYield,
                IncomeQuality = r.IncomeQuality,
                FreeCashFlowOperatingCashFlowRatio = r.FreeCashFlowOperatingCashFlowRatio,
                DebtToEquityRatio = r.DebtToEquityRatio,
                DebtToAssetsRatio = r.DebtToAssetsRatio,
                CurrentRatio = r.CurrentRatio,
                QuickRatio = r.QuickRatio,
                InterestCoverageRatio = r.InterestCoverageRatio,
                NetDebtToEbitda = r.NetDebtToEbitda,
                AssetTurnover = r.AssetTurnover,
                ReceivablesTurnover = r.ReceivablesTurnover,
                InventoryTurnover = r.InventoryTurnover,
                CashConversionCycle = r.CashConversionCycle,
                PriceToEarningsRatio = r.PriceToEarningsRatio,
                PriceToSalesRatio = r.PriceToSalesRatio,
                PriceToBookRatio = r.PriceToBookRatio,
                PriceToFreeCashFlowRatio = r.PriceToFreeCashFlowRatio,
                EvToEbitda = r.EvToEbitda,
                EvToSales = r.EvToSales,
                EarningsYield = r.EarningsYield,
                RevenuePerShare = r.RevenuePerShare,
                NetIncomePerShare = r.NetIncomePerShare,
                ShareholdersEquityPerShare = r.ShareholdersEquityPerShare,
                TangibleBookValuePerShare = r.TangibleBookValuePerShare,
                ResearchAndDevelopmentToRevenue = r.ResearchAndDevelopmentToRevenue,
                StockBasedCompensationToRevenue = r.StockBasedCompensationToRevenue,
            });
        }

        return [.. results.OrderByDescending(r => r.Date)];
    }
}
