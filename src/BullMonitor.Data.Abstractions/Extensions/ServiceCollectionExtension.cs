using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Data.Abstractions.Extensions;

public static class ServiceCollectionExtension
{
    public static IServiceCollection AddDataContext(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IStockService, StockService>();
        services.AddSingleton<IStockPriceService, StockPriceService>();
        services.AddSingleton<IRatingQueryService<TipRanksRating>, TipRanksRatingService>();
        services.AddSingleton<IRatingQueryService<ZacksRating>, ZacksRatingService>();
        services.AddSingleton<IFinraShortInterestQueryService, FinraShortInterestService>();
        services.AddSingleton<IFinraThresholdListQueryService, FinraThresholdListService>();
        services.AddSingleton<IFinraShortVolumeDailyQueryService, FinraShortVolumeDailyService>();
        services.AddSingleton<IFinraShortQuery, FinraShortQueryService>();
        services.AddSingleton<IEdgarFundamentalQueryService, EdgarFundamentalService>();
        services.AddSingleton<IRatingQueryService<FinvizSnapshot>, FinvizSnapshotService>();
        services.AddSingleton<IStockScoreHistoryQueryService, StockScoreHistoryQueryService>();
        services.AddSingleton<IMacroRegimeQueryService, MacroRegimeQueryService>();
        services.AddSingleton<IExchangeRateQueryService, ExchangeRateQueryService>();
        services.AddSingleton<IRatingCompactionService<TipRanksRating>, RatingCompactionService<TipRanksRating>>();
        services.AddSingleton<IRatingCompactionService<ZacksRating>, RatingCompactionService<ZacksRating>>();
        services.AddSingleton<IRatingCompactionService<FinvizSnapshot>, RatingCompactionService<FinvizSnapshot>>();
        services.AddSingleton<IRatingCompactionService<TipRanksConsensusSnapshot>, ConsensusSnapshotCompactionService>();

        return services;
    }
}

