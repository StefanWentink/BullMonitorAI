using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.FinancialModelingPrep.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Retry;

namespace BullMonitor.Mine.FinancialModelingPrep;

/// <summary>
/// Extension methods for registering Financial Modeling Prep services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Financial Modeling Prep providers to the service collection
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configuration">Configuration section for FMP options</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddFinancialModelingPrepProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var financialConfiguration = configuration.GetSection("FinancialModelingPrep");
        services.Configure<FinancialModelingPrepOptions>(financialConfiguration);

        services.AddFmpHttpClient();
        services.AddFmpProviders();

        return services;
    }

    /// <summary>
    /// Adds Financial Modeling Prep providers with custom options
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configureOptions">Action to configure options</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddFinancialModelingPrepProviders(
        this IServiceCollection services,
        Action<FinancialModelingPrepOptions> configureOptions)
    {
        services.Configure(configureOptions);

        services.AddFmpHttpClient();
        services.AddFmpProviders();

        return services;
    }

    private static void AddFmpHttpClient(this IServiceCollection services)
    {
        services
            .AddHttpClient(FmpProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<FinancialModelingPrepOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
            })
            .AddPolicyHandler((sp, _) =>
            {
                var options = sp.GetRequiredService<IOptions<FinancialModelingPrepOptions>>().Value;
                return options.EnableRetry
                    ? GetRetryPolicy(options.MaxRetryAttempts)
                    : Policy.NoOpAsync<HttpResponseMessage>();
            });
    }

    internal static void AddFmpProviders(this IServiceCollection services)
    {
        services.AddSingleton<IExternalDataProvider<ProviderResult<FmpData>>, FmpProvider>();
        services.AddSingleton<IStockListProvider, FmpStockListProvider>();
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy(int maxRetryAttempts)
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                maxRetryAttempts,
                retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    Console.WriteLine($"FMP request failed. Retry {retryCount} after {timespan.TotalSeconds}s");
                });
    }
}
