using System.Runtime.InteropServices;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.EF;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// Loads all daily prices once, builds the weekly observation matrix and caches it as a binary file.
/// The cache is invalidated when the latest price date in the database changes. Delete the file to force a rebuild.
/// </summary>
internal sealed class EarlyTrendDataLoader(IFactory<BullMonitorDbContext> DbContextFactory)
{
    private const int CacheVersion = 3;
    private const int MinimumSeriesLength = 300;
    private static readonly DateOnly HistoryStart = new(2020, 1, 1);

    internal static string CachePath { get; } = Path.Combine(Path.GetTempPath(), "BullMonitor.Backtest", "earlytrend_v3.bin");

    internal async Task<ObservationSet> LoadAsync(CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var latest = await db.StockPrices.MaxAsync(p => p.Date, cancellationToken);

        var cached = TryReadCache(latest);
        if (cached is not null)
        {
            return cached;
        }

        var query = db.StockPrices
            .Where(p => p.Date >= HistoryStart && p.AdjustedClose > 0 && p.Close > 0 && p.High > 0 && p.Low > 0)
            .OrderBy(p => p.StockId)
            .ThenBy(p => p.Date)
            .Select(p => new { p.StockId, p.Date, p.AdjustedClose, p.Close, p.High, p.Low, p.Volume });

        var collector = new ObservationCollector();
        var buffer = new SeriesBuffer();
        var currentStock = -1;

        await foreach (var row in query.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            if (row.StockId != currentStock)
            {
                Flush(collector, currentStock, buffer);
                currentStock = row.StockId;
            }

            buffer.Add(row.Date.DayNumber, (double)row.AdjustedClose, (double)row.Close, (double)row.High, (double)row.Low, row.Volume);
        }

        Flush(collector, currentStock, buffer);

        var set = collector.ToSet();
        WriteCache(set, latest);
        return set;
    }

    private static void Flush(ObservationCollector collector, int stockId, SeriesBuffer buffer)
    {
        if (stockId >= 0 && buffer.Count >= MinimumSeriesLength)
        {
            collector.AddStock(stockId, buffer.ToSeries());
        }

        buffer.Clear();
    }

    private static ObservationSet? TryReadCache(DateOnly latest)
    {
        if (!File.Exists(CachePath))
        {
            return null;
        }

        try
        {
            var bytes = File.ReadAllBytes(CachePath);
            var header = MemoryMarshal.Cast<byte, int>(bytes.AsSpan(0, 16));
            if (header[0] != CacheVersion || header[1] != latest.DayNumber)
            {
                return null;
            }

            var count = header[2];
            var offset = 16;

            var stockIds = ReadArray<int>(bytes, ref offset, count);
            var days = ReadArray<int>(bytes, ref offset, count);
            var features = ReadArray<float>(bytes, ref offset, count * EarlyTrendFeatures.Count);
            var outcomes = ReadArray<float>(bytes, ref offset, count * EarlyTrendOutcomes.Count);

            return new ObservationSet(stockIds, days, features, outcomes);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidDataException)
        {
            return null;
        }
    }

    private static void WriteCache(ObservationSet set, DateOnly latest)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);

        using var stream = new FileStream(CachePath, FileMode.Create, FileAccess.Write);
        Span<int> header = [CacheVersion, latest.DayNumber, set.Count, 0];
        stream.Write(MemoryMarshal.AsBytes(header));
        stream.Write(MemoryMarshal.AsBytes(set.StockIds.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(set.DayNumbers.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(set.Features.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(set.Outcomes.AsSpan()));
    }

    private static T[] ReadArray<T>(byte[] bytes, ref int offset, int count)
        where T : struct
    {
        var result = new T[count];
        var length = count * System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
        bytes.AsSpan(offset, length).CopyTo(MemoryMarshal.AsBytes(result.AsSpan()));
        offset += length;
        return result;
    }

    private sealed class SeriesBuffer
    {
        private readonly List<int> _days = [];
        private readonly List<double> _adjusted = [];
        private readonly List<double> _close = [];
        private readonly List<double> _high = [];
        private readonly List<double> _low = [];
        private readonly List<double> _volume = [];

        internal int Count => _days.Count;

        internal void Add(int day, double adjusted, double close, double high, double low, long volume)
        {
            if (_days.Count > 0 && day <= _days[^1])
            {
                return;
            }

            var factor = adjusted / close;
            var scaledHigh = Math.Max(high, low) * factor;
            var scaledLow = Math.Min(high, low) * factor;

            _days.Add(day);
            _adjusted.Add(adjusted);
            _close.Add(close);
            _high.Add(Math.Max(scaledHigh, adjusted));
            _low.Add(Math.Min(scaledLow, adjusted));
            _volume.Add(volume);
        }

        internal PriceSeries ToSeries()
            => new([.. _days], [.. _adjusted], [.. _high], [.. _low], [.. _close], [.. _volume]);

        internal void Clear()
        {
            _days.Clear();
            _adjusted.Clear();
            _close.Clear();
            _high.Clear();
            _low.Clear();
            _volume.Clear();
        }
    }
}
