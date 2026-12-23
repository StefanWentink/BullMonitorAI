using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Finra;

internal static class FinraSyncPreview
{
    internal static SyncPreview Build(DateOnly fromDate, DateOnly toDate, IEnumerable<DateOnly> importedDates, DateTimeOffset now)
    {
        var imported = importedDates.ToHashSet();
        var alreadyImported = new List<DateOnly>();
        var datesToAttempt = new List<DateOnly>();
        var deferredDates = new List<DeferredSyncDate>();

        foreach (var date in WeekdayRange.Enumerate(fromDate, toDate))
        {
            if (imported.Contains(date))
            {
                alreadyImported.Add(date);
                continue;
            }

            var earliestAttempt = FinraPublicationSchedule.GetEarliestAttempt(date);
            if (now < earliestAttempt)
            {
                deferredDates.Add(new DeferredSyncDate(date, earliestAttempt));
            }
            else
            {
                datesToAttempt.Add(date);
            }
        }

        return new SyncPreview(alreadyImported, datesToAttempt, deferredDates);
    }
}
