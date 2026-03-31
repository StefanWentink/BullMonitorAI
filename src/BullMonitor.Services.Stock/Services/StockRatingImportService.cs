using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class StockRatingImportService(
    IEnumerable<IRatingProvider> ratingProviders,
    IStockQuery stockQuery,
    IRatingSourceQuery ratingSourceQuery,
    IEntityRepositoryService<RatingSource> ratingSourceRepository,
    IStockRatingQuery stockRatingQuery,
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
                    var availability = await availabilityService.GetAvailability(stock.Id, provider.GetProvider(), cancellationToken);
                    if (!availability.IsKnown)
                    {
                        logger.LogDebug(
                            "Skipping {Provider} for {Symbol} — marked as unavailable",
                            provider.GetProvider(), symbol);
                        totalSkipped++;
                        continue;
                    }

                    var lastTradingDay = dateTimeProvider.MostRecentWorkingDay;
                    var latestRating = await stockRatingQuery.GetLatestForStockAndSource(
                        stock.Id, provider.GetProviderName(), cancellationToken);

                    if (latestRating is not null
                        && latestRating.RatingDate.Date >= lastTradingDay.ToDateTime(TimeOnly.MinValue))
                    {
                        logger.LogDebug(
                            "Ratings from {Provider} for {Symbol} are already up to date (latest: {Date:yyyy-MM-dd})",
                            provider.GetProviderName(), symbol, latestRating.RatingDate);
                        totalSkipped++;
                        continue;
                    }

                    logger.LogDebug("Fetching ratings from {Provider} for {Symbol}", provider.GetProviderName(), symbol);

                    var result = await provider.GetRatingHistory(symbol, startDate, cancellationToken);

                    if (result.IsNotFound)
                    {
                        logger.LogWarning("Symbol {Symbol} not found at {Provider}", symbol, provider.GetProvider());
                        await availabilityService.SetAvailability(availability, false, cancellationToken);
                        continue;
                    }

                    if (!result.IsSuccess)
                    {
                        logger.LogWarning("Failed to fetch ratings from {Provider}: {Error}",
                            provider.GetProviderName(), result.ErrorMessage);
                        continue;
                    }

                    await availabilityService.SetAvailability(availability, true, cancellationToken);

                    var providerName = provider.GetProviderName();
                    var source = await ratingSourceQuery.GetByCode(providerName, cancellationToken);

                    if (source is null)
                    {
                        source = new RatingSource
                        {
                            Code = providerName,
                            Name = providerName,
                            IsActive = true
                        };
                        await ratingSourceRepository.Insert(source, cancellationToken);
                    }

                    var eventDates = result.Events.Select(e => e.Date.Date).ToList();
                    var existingDates = await stockRatingQuery.GetExistingDatesForStockAndSource(
                        stock.Id, source.Id, eventDates, cancellationToken);

                    var newRatings = result.Events
                        .Where(e => !existingDates.Contains(e.Date.Date))
                        .DistinctBy(e => e.Date.Date)
                        .Select(e => e.ToEntity(stock.Id, source.Id))
                        .ToList();

                    await stockRatingRepository.Insert(newRatings, cancellationToken);

                    totalImported += newRatings.Count;
                    totalSkipped  += result.Events.Count - newRatings.Count;

                    logger.LogDebug("Imported {Count} ratings from {Provider} for {Symbol}",
                        result.Events.Count, providerName, symbol);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error importing ratings from {Provider} for {Symbol}",
                        provider.GetProviderName(), symbol);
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
