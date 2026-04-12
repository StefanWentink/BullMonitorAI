using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksEarningsCalendarExtensions
{
    internal static List<EarningsRecordData> ToEarningsCalendar(
        this List<TipRanksEarningsCalendarEntryDto>? entries, string symbol)
    {
        if (entries is null || entries.Count == 0) return [];

        var results = new List<EarningsRecordData>(entries.Count);

        foreach (var e in entries)
        {
            if (e.FiscalYear is null || e.FiscalPeriod is null) continue;

            DateOnly? reportedDate = null;
            if (e.ReportedDate is not null && DateOnly.TryParse(e.ReportedDate, out var d))
                reportedDate = d;

            results.Add(new EarningsRecordData
            {
                Symbol          = symbol,
                FiscalYear      = e.FiscalYear,
                FiscalQuarter   = e.FiscalPeriod,
                ReportedDate    = reportedDate,
                EpsEstimate     = e.EpsEstimate,
                EpsActual       = e.ReportedEps,
                RevenueEstimate = e.RevenueEstimate,
                RevenueActual   = e.RevenueActual,
            });
        }

        return results;
    }
}
