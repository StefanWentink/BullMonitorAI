using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Finviz;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Finviz.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace BullMonitor.Mine.Finviz;

/// <summary>
/// Extension methods for registering Finviz data providers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Finviz snapshot provider, reading options from the <c>"Finviz"</c>
    /// configuration section.
    /// </summary>
    public static IServiceCollection AddFinvizProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<FinvizOptions>(configuration.GetSection("Finviz"));
        services.AddFinvizHttpClient();
        services.AddSingleton<FinvizSnapshotProvider>();
        services.AddSingleton<IExternalDataProvider<ProviderResult<FinvizSnapshotData>>>(
            sp => sp.GetRequiredService<FinvizSnapshotProvider>());
        return services;
    }

    private static void AddFinvizHttpClient(this IServiceCollection services)
    {
        services
            .AddHttpClient(FinvizProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<FinvizOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout     = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("User-Agent",       options.UserAgent);
                client.DefaultRequestHeaders.Add("Referer",          "https://finviz.com/");
                client.DefaultRequestHeaders.Add("Accept",           "text/html,application/xhtml+xml,*/*");
                client.DefaultRequestHeaders.Add("Accept-Language",  "en-US,en;q=0.9");
            })
            .AddPolicyHandler((sp, _) =>
            {
                var options = sp.GetRequiredService<IOptions<FinvizOptions>>().Value;
                if (!options.EnableRetry) return Policy.NoOpAsync<HttpResponseMessage>();

                var logger = sp.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(nameof(FinvizSnapshotProvider));
                return BuildRetryPolicy(options.MaxRetryAttempts, logger);
            });
    }

    private static IAsyncPolicy<HttpResponseMessage> BuildRetryPolicy(
        int maxAttempts,
        ILogger logger)
        => HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                        || r.StatusCode == System.Net.HttpStatusCode.Forbidden)
            .WaitAndRetryAsync(
                maxAttempts,
                attempt => TimeSpan.FromSeconds(attempt * 3),   // 3s, 6s — linear for scraping
                (outcome, delay, attempt, _) =>
                    logger.LogWarning(
                        "Finviz retry {Attempt}/{Max} after {Delay:F1}s — {Reason}",
                        attempt, maxAttempts, delay.TotalSeconds,
                        outcome.Exception?.Message ?? outcome.Result?.StatusCode.ToString()));
}
