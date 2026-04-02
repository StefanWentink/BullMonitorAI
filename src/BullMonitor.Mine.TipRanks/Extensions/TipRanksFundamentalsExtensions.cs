using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksFundamentalsExtensions
{
    internal static FundamentalsData? ToFundamentalsData(
        this TipRanksFundamentalsDto? dto,
        string symbol)
    {
        if (dto is null) return null;

        return new FundamentalsData
        {
            Symbol = symbol,
            AsOfDate = DateTime.UtcNow,
            Pe = dto.Pe,
            PegRatio = dto.PegRatio,
            PriceToBook = dto.PriceToBook,
            PriceToSales = dto.PriceToSales,
            PriceFreeCashFlowRatio = dto.PriceFreeCashFlowRatio,
            Beta = dto.Beta,
            Alpha = dto.Alpha,
            ReturnOnEquity = dto.ReturnOnEquity,
            RevenueGrowth = dto.RevenueGrowth,
            EpsGrowth = dto.EpsGrowth,
            EpsTtm = dto.EpsTtm,
            Yield = dto.Yield,
            YieldForward = dto.YieldForward,
            PayoutRatio = dto.PayoutRatio,
            Score = (int?)dto.Score,
            MarketCap = (long?)dto.MarketCap,
            EnterpriseValue = (long?)dto.EnterpriseValue,
        };
    }
}
