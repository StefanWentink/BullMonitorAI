using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Fred;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Syncs FRED macro series (T10Y2Y, FEDFUNDS, VIXCLS) to the MacroIndicators table
/// and computes the current market-regime label from the stored data.
/// </summary>
internal sealed class MacroImportService(
    IMacroDataProvider fredProvider,
    IEntityQuery<MacroIndicator> indicatorQuery,
    IEntityRepositoryService<MacroIndicator> indicatorRepository,
    ILogger<MacroImportService> logger) : IMacroImportService
{
    private static readonly string[] SeriesIds = ["T10Y2Y", "FEDFUNDS", "VIXCLS"];

    public async Task SyncAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Syncing FRED macro indicators");

        var latest = await fredProvider.GetLatestAsync(cancellationToken);

        if (latest is null)
        {
            logger.LogWarning("FRED provider returned no data — skipping macro sync");
            return;
        }

        var toInsert = new List<MacroIndicator>();

        await EnqueueIfNew("T10Y2Y",   latest.YieldCurveDate, latest.YieldCurveSpread, toInsert, cancellationToken);
        await EnqueueIfNew("FEDFUNDS", latest.FedFundsDate,   latest.FedFundsRate,     toInsert, cancellationToken);
        await EnqueueIfNew("VIXCLS",   latest.VixDate,        latest.VixClose,         toInsert, cancellationToken);

        if (toInsert.Count > 0)
        {
            await indicatorRepository.Insert(toInsert, cancellationToken);
            logger.LogInformation("Inserted {Count} new macro indicator observation(s)", toInsert.Count);
        }
        else
        {
            logger.LogDebug("Macro indicators already up to date");
        }
    }

    public async Task<MacroRegimeResult?> GetRegimeAsync(CancellationToken cancellationToken)
    {
        var trendCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90));
        var map    = new Dictionary<string, MacroIndicator?>(SeriesIds.Length);
        var trends = new Dictionary<string, List<MacroObservationPoint>>(SeriesIds.Length);

        foreach (var seriesId in SeriesIds)
        {
            var firstCommand = new QueryCommand<MacroIndicator>();
            firstCommand.AddCondition(m => m.SeriesId == seriesId);
            firstCommand.AddOrder(true, m => m.Date);
            map[seriesId] = await indicatorQuery.First(firstCommand, cancellationToken);

            var getCommand = new QueryCommand<MacroIndicator>();
            getCommand.AddCondition(m => m.SeriesId == seriesId && m.Date >= trendCutoff);
            var raw = await indicatorQuery.Get(getCommand, cancellationToken);

            trends[seriesId] = raw
                .Where(m => m.Value.HasValue)
                .OrderBy(m => m.Date)
                .Select(m => new MacroObservationPoint(m.Date, m.Value!.Value))
                .ToList();
        }

        if (map.Values.All(v => v is null))
            return null;

        return BuildRegime(map, trends);
    }

    public async Task SyncHistoryAsync(int years, CancellationToken cancellationToken)
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-years));
        logger.LogInformation("Back-filling FRED macro history from {StartDate} ({Years}y)", startDate, years);

        var toInsert = new List<MacroIndicator>();

        foreach (var seriesId in SeriesIds)
        {
            var existingDatesCommand = new QueryCommand<MacroIndicator, DateOnly>
            {
                Projection = m => m.Date
            };
            existingDatesCommand.AddCondition(m => m.SeriesId == seriesId && m.Date >= startDate);
            var existing = (await indicatorQuery.Get(existingDatesCommand, cancellationToken)).ToHashSet();

            var fetched = await fredProvider.FetchSeriesAsync(seriesId, startDate, cancellationToken);

            foreach (var obs in fetched)
            {
                if (!existing.Contains(obs.Date) && obs.Value is { } v && IsInExpectedRange(seriesId, v))
                    toInsert.Add(new MacroIndicator
                    {
                        SeriesId = obs.SeriesId,
                        Date = obs.Date,
                        Value = obs.Value,
                        CreatedAt = DateTime.UtcNow,
                    });
            }

            logger.LogDebug("Series {SeriesId}: {Fetched} fetched, {New} new",
                seriesId, fetched.Count, toInsert.Count(x => x.SeriesId == seriesId));
        }

        if (toInsert.Count > 0)
        {
            await indicatorRepository.Insert(toInsert, cancellationToken);
            logger.LogInformation("Inserted {Count} historical macro indicator observation(s)", toInsert.Count);
        }
        else
        {
            logger.LogDebug("Historical macro indicators already up to date");
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task EnqueueIfNew(
        string seriesId,
        DateOnly? date,
        double? value,
        List<MacroIndicator> toInsert,
        CancellationToken cancellationToken)
    {
        if (date is null || value is null)
            return;

        if (!IsInExpectedRange(seriesId, value.Value))
        {
            logger.LogWarning(
                "FRED {SeriesId} on {Date}: value {Value} is outside the expected range and will not be stored. "
                + "This usually indicates a locale/culture parsing issue — verify CultureInfo.InvariantCulture is used in FredProvider.",
                seriesId, date.Value, value.Value);
            return;
        }

        var existsCommand = new QueryCommand<MacroIndicator>();
        existsCommand.AddCondition(m => m.SeriesId == seriesId && m.Date == date.Value);
        var exists = await indicatorQuery.Single(existsCommand, cancellationToken);

        if (exists is null)
            toInsert.Add(new MacroIndicator
            {
                SeriesId = seriesId,
                Date = date.Value,
                Value = value,
                CreatedAt = DateTime.UtcNow
            });
    }

    /// <summary>
    /// Sanity-check: rejects values outside a wide but plausible historical range.
    /// Catches the ×100 culture-parsing bug (e.g. "0.51" → 51 on a European locale)
    /// before a bad value reaches the database.
    ///
    ///   T10Y2Y   – percent spread    guard: –10 to +15
    ///   FEDFUNDS – percent rate      guard:   0 to +25
    ///   VIXCLS   – index value       guard:   5 to +300
    /// </summary>
    private static bool IsInExpectedRange(string seriesId, double value) =>
        seriesId switch
        {
            "T10Y2Y"   => value is > -10 and < 15,
            "FEDFUNDS" => value is >= 0  and < 25,
            "VIXCLS"   => value is > 5   and < 300,
            _          => true,
        };

    private static MacroRegimeResult BuildRegime(
        Dictionary<string, MacroIndicator?> map,
        Dictionary<string, List<MacroObservationPoint>> trends)
    {
        var yc  = map.GetValueOrDefault("T10Y2Y");
        var ff  = map.GetValueOrDefault("FEDFUNDS");
        var vix = map.GetValueOrDefault("VIXCLS");

        int bearish = 0;
        if (yc?.Value  <  0)   bearish++;
        if (ff?.Value  > 5.0)  bearish++;
        if (vix?.Value > 30.0) bearish++;

        var ycTrend  = trends.GetValueOrDefault("T10Y2Y")  ?? [];
        var ffTrend  = trends.GetValueOrDefault("FEDFUNDS") ?? [];
        var vixTrend = trends.GetValueOrDefault("VIXCLS")  ?? [];

        var ycDelta  = MacroRegimeResult.TrendDelta(ycTrend);
        var ffDelta  = MacroRegimeResult.TrendDelta(ffTrend);
        var vixDelta = MacroRegimeResult.TrendDelta(vixTrend);

        return new MacroRegimeResult
        {
            RegimeLabel        = bearish >= 2 ? "Red" : bearish == 1 ? "Amber" : "Green",
            BearishSignalCount = bearish,
            YieldCurveSpread   = yc?.Value,
            YieldCurveDate     = yc?.Date,
            YieldCurveTrend    = ycTrend,
            YieldCurveDelta    = ycDelta,
            YieldCurveSignal   = MacroRegimeResult.DeltaSignal(ycDelta, goodIfUp: true),
            FedFundsRate       = ff?.Value,
            FedFundsDate       = ff?.Date,
            FedFundsTrend      = ffTrend,
            FedFundsDelta      = ffDelta,
            FedFundsSignal     = MacroRegimeResult.DeltaSignal(ffDelta, goodIfUp: false),
            VixClose           = vix?.Value,
            VixDate            = vix?.Date,
            VixTrend           = vixTrend,
            VixDelta           = vixDelta,
            VixSignal          = MacroRegimeResult.DeltaSignal(vixDelta, goodIfUp: false),
        };
    }
}
