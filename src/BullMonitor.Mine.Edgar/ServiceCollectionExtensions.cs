using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Edgar;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Edgar.Providers;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace BullMonitor.Mine.Edgar;

/// <summary>
/// Extension methods for registering EDGAR data providers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the EDGAR fundamentals provider, reading options from the <c>"Edgar"</c>
    /// configuration section.
    /// </summary>
    public static IServiceCollection AddEdgarProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<EdgarOptions>(configuration.GetSection("Edgar"));
        services.AddEdgarHttpClient();
        services.AddSingleton<EdgarFundamentalsProvider>();
        services.AddSingleton<IExternalDataProvider<ProviderResult<EdgarFundamentalsData>>>(
            sp => sp.GetRequiredService<EdgarFundamentalsProvider>());
        return services;
    }

    private static void AddEdgarHttpClient(this IServiceCollection services)
    {
        services
            .AddHttpClient(EdgarProviderBase.ClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<EdgarOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout     = TimeSpan.FromSeconds(options.TimeoutSeconds);
                // EDGAR mandates a User-Agent that includes contact info.
                // TryAddWithoutValidation is required because the '@' in the email
                // is rejected by the strict HttpClient header parser.
                client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", options.UserAgent);
                client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                // EDGAR responses may be gzip-compressed.
                AutomaticDecompression =
                    System.Net.DecompressionMethods.GZip |
                    System.Net.DecompressionMethods.Deflate
            })
            .AddPolicyHandler((sp, _) =>
            {
                var options = sp.GetRequiredService<IOptions<EdgarOptions>>().Value;
                if (!options.EnableRetry) return Policy.NoOpAsync<HttpResponseMessage>();

                var logger = sp.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(nameof(EdgarFundamentalsProvider));
                return BuildRetryPolicy(options.MaxRetryAttempts, logger);
            });
    }

    private static IAsyncPolicy<HttpResponseMessage> BuildRetryPolicy(
        int maxAttempts,
        ILogger logger)
        => HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                maxAttempts,
                attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                (outcome, delay, attempt, _) =>
                    logger.LogWarning(
                        "EDGAR retry {Attempt}/{Max} after {Delay:F1}s — {Reason}",
                        attempt, maxAttempts, delay.TotalSeconds,
                        outcome.Exception?.Message ?? outcome.Result?.StatusCode.ToString()));
}
