namespace SignalForge.Application.Sync;

public sealed record SyncSourceDescriptor(string Key, string DisplayName, string Description);

public static class SyncSources
{
    public const string FinraDailyShortSaleVolume = "finra-daily-short-sale-volume";
    public static readonly DateOnly FinraDailyShortSaleVolumeEarliestDate = new(2018, 8, 1);

    public static IReadOnlyList<SyncSourceDescriptor> All { get; } =
    [
        new(
            FinraDailyShortSaleVolume,
            "FINRA daily short sale volume",
            "Consolidated NMS short-sale volume per symbol and trading day, available from 2018-08-01. This is short-sale volume, not short interest.")
    ];

    public static bool IsKnown(string? key) => All.Any(source => string.Equals(source.Key, key, StringComparison.Ordinal));
}
