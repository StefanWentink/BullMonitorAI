using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Fred.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Fred;

/// <summary>
/// Extension methods for registering the FRED macro data provider.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the FRED provider, reading options from the "Fred" configuration section.
    /// </summary>
    public static IServiceCollection AddFredProvider(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<FredOptions>(configuration.GetSection(FredOptions.SectionName));
        services.AddFredHttpClient();
        services.AddSingleton<IMacroDataProvider, FredProvider>();
        return services;
    }

    private static void AddFredHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(FredProvider.ClientName, (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<FredOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });
    }
}
