using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.YahooFinance.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Retry;

namespace BullMonitor.Mine.YahooFinance;

/// <summary>
/// Extension methods for registering Yahoo Finance services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Yahoo Finance providers to the service collection
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configuration">Configuration section for Yahoo Finance options</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddYahooFinanceProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<YahooFinanceOptions>(configuration.GetSection("YahooFinance"));

        services.AddYahooFinanceHttpClient();
        services.AddYahooFinanceProviders();

        return services;
    }

    /// <summary>
    /// Adds Yahoo Finance providers with custom options
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configureOptions">Action to configure options</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddYahooFinanceProviders(
        this IServiceCollection services,
        Action<YahooFinanceOptions> configureOptions)
    {
        services.Configure(configureOptions);

        services.AddYahooFinanceHttpClient();
        services.AddYahooFinanceProviders();

        return services;
    }

    private static void AddYahooFinanceHttpClient(this IServiceCollection services)
    {
        services
            .AddHttpClient(YahooFinanceProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<YahooFinanceOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
            })
            .AddPolicyHandler((sp, _) =>
            {
                var options = sp.GetRequiredService<IOptions<YahooFinanceOptions>>().Value;
                return options.EnableRetry
                    ? GetRetryPolicy(options.MaxRetryAttempts)
                    : Policy.NoOpAsync<HttpResponseMessage>();
            });
    }

    internal static void AddYahooFinanceProviders(this IServiceCollection services)
    {
        services.AddSingleton<IStockPriceProvider>(sp =>
            new YahooFinanceStockPriceProvider(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<ILogger<YahooFinanceStockPriceProvider>>(),
                sp.GetRequiredService<IOptions<YahooFinanceOptions>>(),
                sp.GetRequiredService<BullMonitor.Common.Interfaces.IDateTimeProvider>()));

        services.AddSingleton<IRatingProvider>(sp =>
            new YahooFinanceRatingProvider(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<ILogger<YahooFinanceRatingProvider>>(),
                sp.GetRequiredService<IOptions<YahooFinanceOptions>>(),
                sp.GetRequiredService<BullMonitor.Common.Interfaces.IDateTimeProvider>()));
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy(int maxRetryAttempts)
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                maxRetryAttempts,
                (retryAttempt, response, _) =>
                {
                    var retryAfter = response?.Result?.Headers.RetryAfter?.Delta;
                    return retryAfter ?? TimeSpan.FromSeconds(Math.Pow(2, retryAttempt));
                },
                onRetryAsync: (outcome, timespan, retryCount, _) =>
                {
                    Console.WriteLine($"Yahoo Finance request failed. Retry {retryCount} after {timespan.TotalSeconds}s");
                    return Task.CompletedTask;
                });
    }
}
