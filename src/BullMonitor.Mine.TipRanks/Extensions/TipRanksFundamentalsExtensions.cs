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

    /// <summary>
    /// Merges two <see cref="FundamentalsData"/> instances, preferring non-null values from
    /// <paramref name="primary"/> and filling gaps from <paramref name="secondary"/>.
    /// Used to combine stock-aianalyst (primary) with stock-statistics (secondary) so that
    /// fields absent from one tab are filled from the other.
    /// </summary>
    internal static FundamentalsData? Merge(this FundamentalsData? primary, FundamentalsData? secondary)
    {
        if (primary is null) return secondary;
        if (secondary is null) return primary;

        return new FundamentalsData
        {
            Symbol                 = primary.Symbol,
            AsOfDate               = primary.AsOfDate,
            Pe                     = primary.Pe                     ?? secondary.Pe,
            PegRatio               = primary.PegRatio               ?? secondary.PegRatio,
            PriceToBook            = primary.PriceToBook            ?? secondary.PriceToBook,
            PriceToSales           = primary.PriceToSales           ?? secondary.PriceToSales,
            PriceFreeCashFlowRatio = primary.PriceFreeCashFlowRatio ?? secondary.PriceFreeCashFlowRatio,
            Beta                   = primary.Beta                   ?? secondary.Beta,
            Alpha                  = primary.Alpha                  ?? secondary.Alpha,
            ReturnOnEquity         = primary.ReturnOnEquity         ?? secondary.ReturnOnEquity,
            RevenueGrowth          = primary.RevenueGrowth          ?? secondary.RevenueGrowth,
            EpsGrowth              = primary.EpsGrowth              ?? secondary.EpsGrowth,
            EpsTtm                 = primary.EpsTtm                 ?? secondary.EpsTtm,
            Yield                  = primary.Yield                  ?? secondary.Yield,
            YieldForward           = primary.YieldForward           ?? secondary.YieldForward,
            PayoutRatio            = primary.PayoutRatio            ?? secondary.PayoutRatio,
            MarketCap              = primary.MarketCap              ?? secondary.MarketCap,
            EnterpriseValue        = primary.EnterpriseValue        ?? secondary.EnterpriseValue,
            Score                  = primary.Score                  ?? secondary.Score,
        };
    }
}
