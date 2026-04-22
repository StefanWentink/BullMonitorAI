using BullMonitor.Common.Utilities;

namespace BullMonitor.Common.Extensions;

public static class DateTimeOffsetExtensions
{
    /// <summary>
    /// Transfers a <see cref="DateTimeOffset"/> from <see cref="sourceTimeZone"/> to <see cref="destinationTimeZone"/>
    /// disregarding its own offset
    /// </summary>
    /// <param name="value"></param>
    /// <param name="sourceTimeZone"></param>
    /// <param name="destinationTimeZone"></param>
    /// <returns></returns>
    public static DateTimeOffset ToTimeZone(
        this DateTimeOffset value,
        TimeZoneInfo sourceTimeZone,
        TimeZoneInfo destinationTimeZone) =>
        value.DateTime.ToDateTimeOffset(sourceTimeZone, destinationTimeZone);

    /// <summary>
    /// Transfers a <see cref="DateTimeOffset"/> from it's current timezone to <see cref="timeZoneInfo"/>.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="timeZoneInfo"></param>
    /// <returns></returns>
    public static DateTimeOffset ToTimeZone(
        this DateTimeOffset value,
        TimeZoneInfo? timeZoneInfo)
    {
        var relevantTimeZoneInfo = timeZoneInfo ?? TimeZoneInfoUtilities.DutchTimeZoneInfo;

        return value
            .ToUtcTimeZone()
            .ToTimeZoneFromUtc(relevantTimeZoneInfo);
    }

    /// <summary>
    /// Transfers a <see cref="DateTimeOffset"/> from it's current timezone to <see cref="TimeZoneInfo.Utc"/>.
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    public static DateTimeOffset ToUtcTimeZone(
        this DateTimeOffset value) =>
        value.UtcDateTime.ToDateTimeOffset(TimeZoneInfo.Utc);

    /// <summary>
    /// Transfers a <see cref="DateTimeOffset"/> from <see cref="TimeZoneInfo.Utc"/> to <see cref="timeZoneInfo"/>
    /// disregarding its own offset.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="timeZoneInfo"></param>
    /// <returns></returns>
    public static DateTimeOffset ToTimeZoneFromUtc(
        this DateTimeOffset value,
        TimeZoneInfo timeZoneInfo) =>
        value.ToTimeZone(TimeZoneInfo.Utc, timeZoneInfo);
}
