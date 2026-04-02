using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class StockRatingImportService(
    IEnumerable<IRatingProvider> ratingProviders,
    IStockService stockQuery,
    IStockRatingService stockRatingQuery,
    IEntityRepositoryService<StockRating> stockRatingRepository,
    IProviderAvailabilityService availabilityService,
    IDateTimeProvider dateTimeProvider,
    ILogger<StockRatingImportService> logger) : IRatingImportService
{
    public async Task<StockImportResult> ImportRatings(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            logger.LogInformation("Starting rating import for {Symbol}", symbol);

            var stock = await stockQuery.GetBySymbol(symbol, cancellationToken);

            if (stock is null)
            {
                logger.LogWarning("Stock {Symbol} not found in database", symbol);
                return StockImportResult.Failure($"Stock {symbol} not found");
            }

            int totalImported = 0, totalSkipped = 0, totalUpdated = 0;

            foreach (var provider in ratingProviders)
            {
                try
                {
                    var availability = await availabilityService.GetAvailability(stock.Id, provider.ProviderName, cancellationToken);
                    if (!availability.IsKnown)
                    {
                        logger.LogDebug(
                            "Skipping {Provider} for {Symbol} — marked as unavailable",
                            provider.ProviderName, symbol);
                        totalSkipped++;
                        continue;
                    }

                    var lastTradingDay = dateTimeProvider.MostRecentWorkingDay;
                    var latestRating = await stockRatingQuery.GetLatestForStockAndProvider(
                        stock.Id, provider.ProviderName, cancellationToken);

                    if (latestRating is not null
                        && latestRating.RatingDate.Date >= lastTradingDay.ToDateTime(TimeOnly.MinValue))
                    {
                        logger.LogDebug(
                            "Ratings from {Provider} for {Symbol} are already up to date (latest: {Date:yyyy-MM-dd})",
                            provider.ProviderName, symbol, latestRating.RatingDate);
                        totalSkipped++;
                        continue;
                    }

                    logger.LogDebug("Fetching ratings from {Provider} for {Symbol}", provider.ProviderName, symbol);

                    var result = await provider.GetRatingHistory(symbol, startDate, cancellationToken);

                    if (result.IsNotFound)
                    {
                        logger.LogWarning("Symbol {Symbol} not found at {Provider}", symbol, provider.ProviderName);
                        await availabilityService.SetAvailability(availability, false, cancellationToken);
                        continue;
                    }

                    if (!result.IsSuccess)
                    {
                        logger.LogWarning("Failed to fetch ratings from {Provider}: {Error}",
                            provider.ProviderName, result.ErrorMessage);
                        continue;
                    }

                    await availabilityService.SetAvailability(availability, true, cancellationToken);

                    var eventDates = result.Events.Select(e => e.Date.Date).ToList();
                    var existingDates = await stockRatingQuery.GetExistingDatesForStockAndProvider(
                        stock.Id, provider.ProviderName, eventDates, cancellationToken);

                    var newRatings = result.Events
                        .Where(e => !existingDates.Contains(e.Date.Date))
                        .DistinctBy(e => e.Date.Date)
                        .Select(e => e.ToEntity(stock.Id, provider.ProviderName))
                        .ToList();

                    await stockRatingRepository.Insert(newRatings, cancellationToken);

                    totalImported += newRatings.Count;
                    totalSkipped += result.Events.Count - newRatings.Count;

                    logger.LogDebug("Imported {Count} ratings from {Provider} for {Symbol}",
                        result.Events.Count, provider.ProviderName, symbol);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error importing ratings from {Provider} for {Symbol}",
                        provider.ProviderName, symbol);
                }
            }

            logger.LogInformation("Rating import complete for {Symbol}: {Imported} imported, {Skipped} skipped",
                symbol, totalImported, totalSkipped);

            return StockImportResult.Success(totalImported, totalSkipped, totalUpdated, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error importing ratings for {Symbol}", symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

}
