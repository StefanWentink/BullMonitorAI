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
            var decision = FinraDateEligibility.Decide(date, imported.Contains(date), now);
            switch (decision.Action)
            {
                case FinraDateAction.AlreadyImported:
                    alreadyImported.Add(date);
                    break;
                case FinraDateAction.Wait:
                    deferredDates.Add(new DeferredSyncDate(date, decision.EarliestAttempt!.Value));
                    break;
                case FinraDateAction.Fetch:
                    datesToAttempt.Add(date);
                    break;
                default:
                    throw new InvalidOperationException("Unknown FINRA date eligibility decision.");
            }
        }

        return new SyncPreview(alreadyImported, datesToAttempt, deferredDates);
    }
}
