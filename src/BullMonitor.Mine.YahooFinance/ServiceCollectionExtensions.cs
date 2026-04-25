using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.YahooFinance.Providers;
using BullMonitor.Mine.YahooFinance.Services;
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
        // IYahooCrumbService is a singleton that owns the CookieContainer.
        // One instance shared across all providers — prevents duplicate crumb fetches.
        services.AddSingleton<IYahooCrumbService>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<YahooFinanceOptions>>().Value;
            var logger = sp.GetRequiredService<ILogger<YahooCrumbService>>();
            return new YahooCrumbService(logger, options.UserAgent);
        });

        services
            .AddHttpClient(YahooFinanceProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<YahooFinanceOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent", options.UserAgent);
                client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                client.DefaultRequestHeaders.Add("Referer", "https://finance.yahoo.com/");
            })
            // Share the CookieContainer from YahooCrumbService so the session cookie
            // obtained during crumb fetch is present on all subsequent API calls.
            // When the factory rotates the handler (default: every 2 min), the new
            // handler receives the same singleton container and the cookies are preserved.
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                var crumbService = sp.GetRequiredService<IYahooCrumbService>();
                return new System.Net.Http.HttpClientHandler
                {
                    CookieContainer = crumbService.CookieContainer,
                    UseCookies = true,
                    AllowAutoRedirect = true,
                };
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
        services.AddSingleton<IExternalDataProvider<ProviderResult<YahooFinanceData>>>(sp =>
            new YahooFinanceProvider(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<ILogger<YahooFinanceProvider>>(),
                sp.GetRequiredService<IOptions<YahooFinanceOptions>>(),
                sp.GetRequiredService<Common.Interfaces.IDateTimeProvider>(),
                sp.GetRequiredService<IYahooCrumbService>()));

        services.AddSingleton<IExternalDataProvider<ProviderResult<YahooFinanceBenchmarkData>>>(sp =>
            new YahooFinanceBenchmarkProvider(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<ILogger<YahooFinanceBenchmarkProvider>>(),
                sp.GetRequiredService<IOptions<YahooFinanceOptions>>(),
                sp.GetRequiredService<Common.Interfaces.IDateTimeProvider>(),
                sp.GetRequiredService<IYahooCrumbService>()));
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
