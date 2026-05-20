using BullMonitor.Common.Extensions;
using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Utilities;

namespace BullMonitor.Common.Services;

/// <summary>
/// Production implementation of <see cref="IDateTimeProvider"/> that delegates to the system clock.
/// <see cref="Today"/> and <see cref="MostRecentTradingDay"/> are cached for
/// <see cref="CacheDuration"/> so that repeated calls within the same hour are free.
/// <see cref="UtcNow"/> is never cached — it always reflects the live clock.
/// </summary>
public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    // Expiry stored as Ticks (long) so the fast-path read is atomic on all platforms.
    private long _cacheExpiryTicks;
    private DateOnly _cachedToday;
    private DateOnly _cachedMostRecentWorkingDay;
    private DateOnly _cachedMostRecentWorkingDayAfterTwo;
    private readonly Lock _lock = new();

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public DateTimeOffset DutchNow => DateTimeOffset.UtcNow.ToTimeZoneFromUtc(TimeZoneInfoUtilities.DutchTimeZoneInfo);

    public DateOnly Today
    {
        get { EnsureCacheFresh(); return _cachedToday; }
    }

    public DateOnly MostRecentTradingDay
    {
        get { EnsureCacheFresh(); return _cachedMostRecentWorkingDay; }
    }

    public DateOnly MostRecentTradingDayAfterTwo
    {
        get { EnsureCacheFresh(); return _cachedMostRecentWorkingDayAfterTwo; }
    }

    private void EnsureCacheFresh()
    {
        // Fast path: ticks are a long (atomic read on 64-bit), avoids lock entirely.
        if (DateTimeOffset.UtcNow.Ticks < Volatile.Read(ref _cacheExpiryTicks)) return;

        lock (_lock)
        {
            var now = DateTimeOffset.UtcNow;
            if (now.Ticks < _cacheExpiryTicks) return; // another thread beat us

            _cachedToday = DateOnly.FromDateTime(now.UtcDateTime);
            _cachedMostRecentWorkingDay = ComputeMostRecentWorkingDay(now, 24);
            _cachedMostRecentWorkingDayAfterTwo = ComputeMostRecentWorkingDay(now, 14);
            Volatile.Write(ref _cacheExpiryTicks, now.Add(CacheDuration).Ticks);
        }
    }

    private static DateOnly ComputeMostRecentWorkingDay(DateTimeOffset utcNow, int hourOfDay)
    {
        // After US market close (~22:00 Dutch / 16:00 ET) today's data is available,
        // so today counts as the most recent trading day.
        // Before that cutoff, the most recent complete trading day is yesterday.
        // Using 22:00 Dutch time aligns with US-market providers (TipRanks, Zacks, Finviz).
        var dutchHour = utcNow.ToTimeZoneFromUtc(TimeZoneInfoUtilities.DutchTimeZoneInfo).Hour;

        var minusDays = hourOfDay / 24;
        hourOfDay %= 24;

        var todayCounts = dutchHour >= hourOfDay;

        var candidate = DateOnly.FromDateTime(utcNow.UtcDateTime).AddDays(todayCounts ? -minusDays : -minusDays - 1);
        while (candidate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            candidate = candidate.AddDays(-1);
        return candidate;
    }
}
