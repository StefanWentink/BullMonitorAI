namespace BullMonitor.Backtest.Infrastructure;

/// <summary>
/// Data sources and their earliest availability dates.
/// Each backtest scenario declares which sources its leaves depend on,
/// and the backtest window starts from the latest (most recent) source's availability date.
/// As historical data accumulates over time, each scenario's window automatically grows.
/// </summary>
[Flags]
internal enum DataDependency
{
    None = 0,

    /// <summary>Prices, earnings, analyst ratings, insider transactions, EDGAR, hedge fund 13F — available since at least Jan 2025.</summary>
    CoreData = 1 << 0,

    /// <summary>TipRanks snapshots (SmartScore, consensus, investor flow) — first snapshot ~Apr 1 2026.</summary>
    TipRanks = 1 << 1,

    /// <summary>TipRanks delta leaves (SmartScore trajectory, consensus drift) — need 2+ snapshots, so ~Apr 8 2026.</summary>
    TipRanksDeltas = 1 << 2,

    /// <summary>Zacks snapshots (rank, estimates) — first snapshot ~Apr 1 2026.</summary>
    Zacks = 1 << 3,

    /// <summary>Finviz snapshots (RSI, SMA, volume, performance) — first sync ~May 1 2026.</summary>
    Finviz = 1 << 4,
}

/// <summary>
/// Maps data dependencies to their earliest usable date.
/// Update these dates as historical data accumulates — they represent the
/// first date where each data source has reliable snapshots in the database.
/// </summary>
internal static class DataAvailability
{
    /// <summary>Returns the earliest valid StartDate for a given set of dependencies.</summary>
    internal static DateOnly EarliestStartDate(DataDependency dependencies)
    {
        var earliest = new DateOnly(2025, 1, 1); // CoreData baseline

        if (dependencies.HasFlag(DataDependency.TipRanks))
            earliest = Max(earliest, new DateOnly(2026, 3, 29));
        if (dependencies.HasFlag(DataDependency.TipRanksDeltas))
            earliest = Max(earliest, new DateOnly(2026, 4, 6));
        if (dependencies.HasFlag(DataDependency.Zacks))
            earliest = Max(earliest, new DateOnly(2026, 3, 29));
        if (dependencies.HasFlag(DataDependency.Finviz))
            // Temporary override
            //earliest = Max(earliest, new DateOnly(2026, 5, 1));
            earliest = Max(earliest, new DateOnly(2026, 4, 1));

        return earliest;
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
