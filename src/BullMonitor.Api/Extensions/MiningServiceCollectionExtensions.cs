using BullMonitor.Mine.Edgar;
using BullMonitor.Mine.FinancialModelingPrep;
using BullMonitor.Mine.Finra;
using BullMonitor.Mine.Finviz;
using BullMonitor.Mine.Fred;
using BullMonitor.Mine.Polygon;
using BullMonitor.Mine.TipRanks;
using BullMonitor.Mine.YahooFinance;
using BullMonitor.Mine.Zacks;

namespace BullMonitor.Api.Extensions;

internal static class MiningServiceCollectionExtensions
{
    internal static IServiceCollection AddMiningProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddYahooFinanceProviders(configuration);
        services.AddFinancialModelingPrepProviders(configuration);
        services.AddZacksProviders(configuration);
        services.AddTipRanksProviders(configuration);
        services.AddFredProvider(configuration);
        services.AddFinraProviders(configuration);
        services.AddEdgarProviders(configuration);
        services.AddFinvizProviders(configuration);
        services.AddPolygon(configuration);

        return services;
    }
}
