using BullMonitor.Mine.Polygon.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BullMonitor.Mine.Polygon;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPolygon(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<PolygonOptions>(configuration.GetSection(PolygonOptions.SectionName));

        services.AddHttpClient("Polygon", client =>
        {
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        services.AddSingleton<IPolygonGroupedDailyProvider, PolygonGroupedDailyProvider>();

        return services;
    }
}
