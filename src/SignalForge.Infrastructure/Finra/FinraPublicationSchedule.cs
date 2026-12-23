namespace SignalForge.Infrastructure.Finra;

internal static class FinraPublicationSchedule
{
    private static readonly TimeZoneInfo EasternTime = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeOnly PublicationTime = new(18, 0);

    internal static DateTimeOffset GetEarliestAttempt(DateOnly tradeDate)
    {
        var localTime = tradeDate.ToDateTime(PublicationTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localTime, EasternTime));
    }
}
