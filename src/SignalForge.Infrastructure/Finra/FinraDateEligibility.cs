namespace SignalForge.Infrastructure.Finra;

internal enum FinraDateAction
{
    AlreadyImported,
    Wait,
    Fetch
}

internal readonly record struct FinraDateDecision(FinraDateAction Action, DateTimeOffset? EarliestAttempt);

internal static class FinraDateEligibility
{
    internal static FinraDateDecision Decide(DateOnly date, bool alreadyImported, DateTimeOffset now)
    {
        if (alreadyImported)
        {
            return new(FinraDateAction.AlreadyImported, null);
        }

        var earliestAttempt = FinraPublicationSchedule.GetEarliestAttempt(date);
        return now < earliestAttempt
            ? new(FinraDateAction.Wait, earliestAttempt)
            : new(FinraDateAction.Fetch, null);
    }
}
