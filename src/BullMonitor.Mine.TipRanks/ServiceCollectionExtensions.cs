using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.TipRanks.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Retry;

namespace BullMonitor.Mine.TipRanks;

/// <summary>
/// Extension methods for registering TipRanks services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds TipRanks providers, reading options from the "TipRanks" configuration section.
    /// </summary>
    public static IServiceCollection AddTipRanksProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<TipRanksOptions>(configuration.GetSection("TipRanks"));

        services.AddTipRanksHttpClient();
        services.AddTipRanksProviders();

        return services;
    }

    /// <summary>
    /// Adds TipRanks providers with custom options.
    /// </summary>
    public static IServiceCollection AddTipRanksProviders(
        this IServiceCollection services,
        Action<TipRanksOptions> configureOptions)
    {
        services.Configure(configureOptions);

        services.AddTipRanksHttpClient();
        services.AddTipRanksProviders();

        return services;
    }

    private static void AddTipRanksHttpClient(this IServiceCollection services)
    {
        services
            .AddHttpClient(TipRanksProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<TipRanksOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
                client.DefaultRequestHeaders.Add("Referer", "https://www.tipranks.com/");
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Origin", "https://www.tipranks.com");
            })
            .AddPolicyHandler((sp, _) =>
            {
                var options = sp.GetRequiredService<IOptions<TipRanksOptions>>().Value;
                return options.EnableRetry
                    ? GetRetryPolicy(options.MaxRetryAttempts)
                    : Policy.NoOpAsync<HttpResponseMessage>();
            });
    }

    internal static void AddTipRanksProviders(this IServiceCollection services)
    {
        services.AddSingleton<TipRanksRatingProvider>();
        services.AddSingleton<IRatingProvider>(sp => sp.GetRequiredService<TipRanksRatingProvider>());
        services.AddSingleton<IPriceTargetProvider>(sp => sp.GetRequiredService<TipRanksRatingProvider>());
        services.AddSingleton<ISentimentProvider>(sp => sp.GetRequiredService<TipRanksRatingProvider>());
        services.AddSingleton<IStockPriceProvider>(sp => sp.GetRequiredService<TipRanksRatingProvider>());
        services.AddSingleton<IExternalDataProvider<TipRanksSnapshotData>>(sp => sp.GetRequiredService<TipRanksRatingProvider>());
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
                    Console.WriteLine($"TipRanks request failed. Retry {retryCount} after {timespan.TotalSeconds}s");
                });
    }
}
