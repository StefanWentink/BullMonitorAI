using BullMonitor.Common.Utilities;

namespace BullMonitor.Common.Extensions;

public static class DateTimeExtensions
{
    /// <summary>
    /// Interprets and converts a <see cref="DateTime"/> as <see cref="TimeZoneInfo.Local"/>.
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    public static DateTimeOffset ToDateTimeOffsetDutch(this DateTime value) =>
        value.ToDateTimeOffset(TimeZoneInfoUtilities.DutchTimeZoneInfo);

    /// <summary>
    /// Converts a <see cref="DateTime"/> to an <see cref="DateTimeOffset"/> with a specific <see cref="TimeSpan"/> offset.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="timeSpan"></param>
    /// <returns></returns>
    public static DateTimeOffset ToDateTimeOffset(this DateTime value, TimeSpan timeSpan) =>
        new(
            value.Year,
            value.Month,
            value.Day,
            value.Hour,
            value.Minute,
            value.Second,
            value.Millisecond,
            timeSpan);

    /// <summary>
    /// Interprets and converts a <see cref="DateTime"/> as <see cref="timeZoneInfo"/>.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="timeZoneInfo"></param>
    /// <returns></returns>
    public static DateTimeOffset ToDateTimeOffset(
        this DateTime value,
        TimeZoneInfo timeZoneInfo)
    {
        ArgumentNullException.ThrowIfNull(timeZoneInfo);
        return value.ToDateTimeOffset(timeZoneInfo.GetUtcOffset(value));
    }


    /// <summary>
    /// Transfers a <see cref="DateTime"/> from <see cref="sourceTimeZone"/> to <see cref="destinationTimeZone"/>.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="sourceTimeZone"></param>
    /// <param name="destinationTimeZone"></param>
    /// <returns></returns>
    public static DateTimeOffset ToDateTimeOffset(
        this DateTime value,
        TimeZoneInfo sourceTimeZone,
        TimeZoneInfo destinationTimeZone)
    {
        var dateTimeOffset = value.ToDateTimeOffset(sourceTimeZone);
        return TimeZoneInfo.ConvertTime(dateTimeOffset, destinationTimeZone);
    }

}
