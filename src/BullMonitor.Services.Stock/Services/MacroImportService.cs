using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.EntityFrameworkCore;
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
            await InsertIgnoreDuplicatesAsync(toInsert, cancellationToken);
            logger.LogInformation("Inserted {Count} new macro indicator observation(s)", toInsert.Count);
        }
        else
        {
            logger.LogDebug("Macro indicators already up to date");
        }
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
            await InsertIgnoreDuplicatesAsync(toInsert, cancellationToken);
            logger.LogInformation("Inserted {Count} historical macro indicator observation(s)", toInsert.Count);
        }
        else
        {
            logger.LogDebug("Historical macro indicators already up to date");
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Inserts a batch of <see cref="MacroIndicator"/> rows, falling back to one-by-one
    /// inserts when the batch violates <c>IX_MacroIndicator_SeriesId_Date</c>.
    /// This handles the TOCTOU race that occurs when <see cref="SyncAsync"/> and
    /// <see cref="SyncHistoryAsync"/> run concurrently, or when a sync is retried after a
    /// partial failure — both paths check existence before inserting, but a concurrent
    /// insert can slip in between the check and the write.
    /// </summary>
    private async Task InsertIgnoreDuplicatesAsync(
        List<MacroIndicator> rows,
        CancellationToken cancellationToken)
    {
        try
        {
            await indicatorRepository.Insert(rows, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKeyException(ex))
        {
            logger.LogWarning(
                "Batch macro insert hit a duplicate key — falling back to row-by-row insert. "
                + "This usually means SyncAsync and SyncHistoryAsync ran concurrently. ({Count} rows)",
                rows.Count);

            var inserted = 0;
            var skipped  = 0;
            foreach (var row in rows)
            {
                try
                {
                    await indicatorRepository.Insert(row, cancellationToken);
                    inserted++;
                }
                catch (DbUpdateException rowEx) when (IsDuplicateKeyException(rowEx))
                {
                    skipped++;
                    logger.LogDebug(
                        "Skipped duplicate macro indicator {SeriesId} {Date}",
                        row.SeriesId, row.Date);
                }
            }

            logger.LogInformation(
                "Row-by-row fallback complete: {Inserted} inserted, {Skipped} skipped",
                inserted, skipped);
        }
    }

    private static bool IsDuplicateKeyException(DbUpdateException ex) =>
        ex.InnerException?.Message.Contains("IX_MacroIndicator_SeriesId_Date",
            StringComparison.OrdinalIgnoreCase) == true
        || ex.InnerException?.Message.Contains("duplicate key",
            StringComparison.OrdinalIgnoreCase) == true
        || ex.InnerException?.Message.Contains("Cannot insert duplicate key",
            StringComparison.OrdinalIgnoreCase) == true;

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
}
