using System.Text.Json;
using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Zacks;
using BullMonitor.Mine.Zacks.Dtos;

namespace BullMonitor.Mine.Zacks.Extensions;

internal static class ZacksEarningsExtensions
{
    /// <summary>
    /// Builds an <see cref="EarningsEstimateResult"/> from the Zacks quote feed and chart data.
    /// </summary>
    internal static EarningsEstimateResult ToEarningsEstimateResult(
        this ZacksQuoteEntryDto? quote,
        ZacksChartDataDto? chart,
        string symbol,
        ProviderName providerName)
    {
        var forwardEstimates = chart?
            .GetEpsConsensusSeries()
            .Select(ToEarningsConsensusYear)
            .OrderBy(y => y.Year)
            .ToList() ?? [];

        var surpriseHistory = chart?.EpsSurprise
            .ToSurpriseHistory() ?? [];

        return new EarningsEstimateResult
        {
            Symbol = symbol,
            ProviderName = providerName,
            ForwardEstimates = forwardEstimates,
            SurpriseHistory = surpriseHistory,
            ForwardPeRatio = ZacksParsingHelper.ParseDecimal(quote?.ForwardPeRatio),
            TrailingEps = ZacksParsingHelper.ParseDecimal(quote?.TrailingEps),
            DividendYield = ZacksParsingHelper.ParseDecimal(quote?.DividendYield) is decimal dy ? dy / 100m : null,
            FiftyTwoWeekHigh = ZacksParsingHelper.ParseDecimal(quote?.Source?.Sungard?.YearHigh),
            FiftyTwoWeekLow = ZacksParsingHelper.ParseDecimal(quote?.Source?.Sungard?.YearLow),
            Volatility = ZacksParsingHelper.ParseDecimal(quote?.Source?.Sungard?.Volatility),
            MarketCap = ParseMarketCap(quote),
            NextEarningsDate = ZacksParsingHelper.ParseDate(quote?.ConfirmedReportingDate),
            AfterHoursPrice = ZacksParsingHelper.ParseDecimal(quote?.Source?.Bats?.AfterHoursPrice),
            IsSuccess = true
        };
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static EarningsConsensusYear ToEarningsConsensusYear(
        (int Year, Dictionary<string, string> Series) tuple)
    {
        var (year, series) = tuple;

        var history = series
            .Select(kv => (Date: ZacksParsingHelper.ParseDate(kv.Key), Estimate: ZacksParsingHelper.ParseDecimal(kv.Value)))
            .Where(x => x.Date is not null && x.Estimate is not null)
            .Select(x => new EarningsEstimatePoint { Date = x.Date!.Value, Estimate = x.Estimate })
            .OrderByDescending(p => p.Date)
            .ToList();

        return new EarningsConsensusYear
        {
            Year = year,
            LatestEstimate = history.Count > 0 ? history[0].Estimate : null,
            History = history
        };
    }

    private static List<EarningsSurprisePoint> ToSurpriseHistory(
        this Dictionary<string, string>? epsSurprise)
    {
        if (epsSurprise is null) return [];

        return epsSurprise
            .Select(kv => (Date: ZacksParsingHelper.ParseDate(kv.Key), Value: ZacksParsingHelper.ParseDecimal(kv.Value)))
            .Where(x => x.Date is not null && x.Value is not null)
            .Select(x => new EarningsSurprisePoint { Date = x.Date!.Value, SurpriseValue = x.Value })
            .OrderByDescending(p => p.Date)
            .ToList();
    }

    private static long? ParseMarketCap(ZacksQuoteEntryDto? quote)
    {
        if (quote is null) return null;

        var mc = quote.MarketCap;
        if (mc.ValueKind == JsonValueKind.Number && mc.TryGetInt64(out var n)) return n;
        if (mc.ValueKind == JsonValueKind.String)
            return ZacksParsingHelper.ParseLong(mc.GetString());

        return null;
    }
}
