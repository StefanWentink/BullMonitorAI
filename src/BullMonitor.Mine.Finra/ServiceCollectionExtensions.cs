using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Finra.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace BullMonitor.Mine.Finra;

/// <summary>
/// Extension methods for registering FINRA data providers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the FINRA bulk short-interest provider, reading credentials from the <c>"Finra"</c> configuration section.
    /// </summary>
    public static IServiceCollection AddFinraProviders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<FinraOptions>(configuration.GetSection("Finra"));
        services.AddFinraHttpClients();
        services.AddSingleton<IExternalDataProvider<ProviderResult<FinraData>>, FinraShortProvider>();
        services.AddSingleton<IFinraShortInterestBulkProvider>(sp => (IFinraShortInterestBulkProvider)sp.GetRequiredService<IExternalDataProvider<ProviderResult<FinraData>>>());
        services.AddSingleton<IFinraThresholdListProvider, FinraThresholdListProvider>();
        return services;
    }

    private static void AddFinraHttpClients(this IServiceCollection services)
    {
        // API client — for data queries
        services
            .AddHttpClient(FinraProviderBase.ApiClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<FinraOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout     = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            .AddPolicyHandler((sp, _) => BuildRetryPolicy(sp));

        // Token client — for OAuth2 token exchange (short timeout, no retry loop)
        services
            .AddHttpClient(FinraProviderBase.TokenClientName, (sp, client) =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
            });
    }

    private static IAsyncPolicy<HttpResponseMessage> BuildRetryPolicy(IServiceProvider sp)
    {
        var options = sp.GetRequiredService<IOptions<FinraOptions>>().Value;
        if (!options.EnableRetry)
            return Policy.NoOpAsync<HttpResponseMessage>();

        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .WaitAndRetryAsync(
                options.MaxRetryAttempts,
                retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
    }
}
