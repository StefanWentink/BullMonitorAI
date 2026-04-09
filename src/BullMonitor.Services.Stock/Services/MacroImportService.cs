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
public sealed class MacroImportService(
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
        var map = new Dictionary<string, MacroIndicator?>(SeriesIds.Length);

        foreach (var seriesId in SeriesIds)
        {
            map[seriesId] = await indicatorQuery.First(
                m => m.SeriesId == seriesId,
                m => m.Date,
                descending: true,
                cancellationToken);
        }

        if (map.Values.All(v => v is null))
            return null;

        return BuildRegime(map);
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

        var exists = await indicatorQuery.Single(
            m => m.SeriesId == seriesId && m.Date == date.Value,
            cancellationToken);

        if (exists is null)
            toInsert.Add(new MacroIndicator
            {
                SeriesId = seriesId,
                Date = date.Value,
                Value = value,
                CreatedAt = DateTime.UtcNow
            });
    }

    private static MacroRegimeResult BuildRegime(Dictionary<string, MacroIndicator?> map)
    {
        var yc  = map.GetValueOrDefault("T10Y2Y");
        var ff  = map.GetValueOrDefault("FEDFUNDS");
        var vix = map.GetValueOrDefault("VIXCLS");

        int bearish = 0;
        if (yc?.Value  <  0)   bearish++;
        if (ff?.Value  > 5.0)  bearish++;
        if (vix?.Value > 30.0) bearish++;

        return new MacroRegimeResult
        {
            RegimeLabel        = bearish >= 2 ? "Red" : bearish == 1 ? "Amber" : "Green",
            BearishSignalCount = bearish,
            YieldCurveSpread   = yc?.Value,
            YieldCurveDate     = yc?.Date,
            FedFundsRate       = ff?.Value,
            FedFundsDate       = ff?.Date,
            VixClose           = vix?.Value,
            VixDate            = vix?.Date,
        };
    }
}
