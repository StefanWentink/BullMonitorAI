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

            // Prefer "date" (primary field); fall back to "reported" (alias)
            var dateStr = e.Date;
            var reportedDateStr = e.ReportedDate;

            DateOnly? reportedDate = null;

            if (reportedDateStr is not null
                && DateOnly.TryParse(reportedDateStr.Split("T")[0], out var _reportedDate))
                reportedDate = _reportedDate;

            if (reportedDate is null
                && dateStr is not null
                && DateOnly.TryParse(dateStr.Split("T")[0], out var _date))
                reportedDate = _date;

            results.Add(new EarningsRecordData
            {
                Symbol = symbol,
                FiscalYear = e.FiscalYear,
                FiscalQuarter = e.FiscalPeriod,
                ReportedDate = reportedDate,
                EpsEstimate = e.EpsEstimate,
                EpsActual = e.ReportedEps,
                RevenueEstimate = e.RevenueEstimate,
                RevenueActual = e.Revenue?.TotalRevenue,
            });
        }

        return results;
    }
}
