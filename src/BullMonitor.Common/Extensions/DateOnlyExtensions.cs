namespace BullMonitor.Common.Extensions
{
    public static class DateOnlyExtensions
    {
        public static DateOnly ToDayOfWeek(
            this DateOnly value,
            DayOfWeek dayOfWeek,
            bool future = true)
        {
            var result = value;

            while (result.DayOfWeek != dayOfWeek)
            {
                result = result.AddDays(future ? 1 : -1);
            }
            return result;
        }
    }
}
