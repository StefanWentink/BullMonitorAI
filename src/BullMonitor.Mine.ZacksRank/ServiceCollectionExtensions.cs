using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.ZacksRank.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Retry;

namespace BullMonitor.Mine.ZacksRank;

/// <summary>
/// Extension methods for registering Zacks data providers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Zacks providers, reading options from the "ZacksRank" configuration section.
    /// </summary>
    public static IServiceCollection AddZacksRankProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<ZacksRankOptions>(configuration.GetSection("ZacksRank"));
        services.AddZacksRankHttpClients();
        services.RegisterZacksRankProviders();
        return services;
    }

    /// <summary>
    /// Adds Zacks providers with custom options.
    /// </summary>
    public static IServiceCollection AddZacksRankProviders(
        this IServiceCollection services,
        Action<ZacksRankOptions> configureOptions)
    {
        services.Configure(configureOptions);
        services.AddZacksRankHttpClients();
        services.RegisterZacksRankProviders();
        return services;
    }

    private static void AddZacksRankHttpClients(this IServiceCollection services)
    {
        services
            .AddHttpClient(ZacksProviderBase.QuoteFeedClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<ZacksRankOptions>>().Value;
                client.BaseAddress = new Uri(options.QuoteFeedBaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/javascript, */*; q=0.01");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Referer", "https://www.zacks.com/");
                client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
            })
            .AddPolicyHandler((sp, _) => BuildRetryPolicy(sp));

        services
            .AddHttpClient(ZacksProviderBase.ChartDataClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<ZacksRankOptions>>().Value;
                client.BaseAddress = new Uri(options.ChartDataBaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/javascript, */*; q=0.01");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Referer", "https://www.zacks.com/");
                client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
            })
            .AddPolicyHandler((sp, _) => BuildRetryPolicy(sp));
    }

    internal static void RegisterZacksRankProviders(this IServiceCollection services)
    {
        services.AddSingleton<ZacksRankProvider>();
        services.AddSingleton<IRatingProvider>(sp => sp.GetRequiredService<ZacksRankProvider>());
        services.AddSingleton<IStockPriceProvider>(sp => sp.GetRequiredService<ZacksRankProvider>());
        services.AddSingleton<IEarningsEstimateProvider>(sp => sp.GetRequiredService<ZacksRankProvider>());
        services.AddSingleton<IExternalDataProvider<ZacksSnapshotData>>(sp => sp.GetRequiredService<ZacksRankProvider>());
    }

    private static IAsyncPolicy<HttpResponseMessage> BuildRetryPolicy(IServiceProvider sp)
    {
        var options = sp.GetRequiredService<IOptions<ZacksRankOptions>>().Value;
        return options.EnableRetry
            ? GetRetryPolicy(options.MaxRetryAttempts)
            : Policy.NoOpAsync<HttpResponseMessage>();
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy(int maxRetryAttempts)
        => HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                maxRetryAttempts,
                retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryCount, _) =>
                    Console.WriteLine(
                        $"Zacks request failed. Retry {retryCount} after {timespan.TotalSeconds}s. " +
                        $"Reason: {outcome.Exception?.Message ?? outcome.Result?.StatusCode.ToString()}"));
}
