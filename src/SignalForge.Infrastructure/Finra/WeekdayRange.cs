namespace SignalForge.Infrastructure.Finra;

internal static class WeekdayRange
{
    /// <summary>Weekdays only: FINRA publishes no files for weekends. Holidays are discovered by a missing file.</summary>
    internal static IReadOnlyList<DateOnly> Enumerate(DateOnly fromDate, DateOnly toDate)
    {
        var days = new List<DateOnly>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                days.Add(day);
            }
        }

        return days;
    }
}
