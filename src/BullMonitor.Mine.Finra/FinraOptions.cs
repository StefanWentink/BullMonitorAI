using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Finra;

/// <summary>
/// Configuration for the FINRA Query API provider.
/// Bind from the <c>"Finra"</c> configuration section.
/// </summary>
public sealed class FinraOptions : IExternalDataProviderOptions
{
    /// <summary>Base URL for the FINRA Query API.</summary>
    public string BaseUrl { get; set; } = "https://api.finra.org";

    /// <summary>OAuth2 client_credentials token endpoint.</summary>
    public string TokenUrl { get; set; } =
        "https://ews.fip.finra.org/fip/rest/ews/oauth2/access_token?grant_type=client_credentials";

    /// <summary>FINRA Developer Portal client ID. Required for authenticated queries.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>FINRA Developer Portal client secret. Required for authenticated queries.</summary>
    public string ClientSecret { get; set; } = "";

    /// <summary>
    /// YYYYMMDD lower bound for the initial <c>consolidatedShortInterest</c> sync
    /// (accountingYearMonthNumber &gt; this value).
    /// Overridden after the first sync by the latest date already stored in the DB.
    /// </summary>
    public string SyncSinceAccountingDate { get; set; } = "20250101";

    /// <summary>
    /// YYYYMMDD lower bound for the initial <c>thresholdList</c> sync
    /// (tradeDate &gt; this value).
    /// Overridden after the first sync by the latest date already stored in the DB.
    /// </summary>
    public string SyncSinceTradeDate { get; set; } = "20250101";

    /// <inheritdoc/>
    public int MaxRequestsPerMinute { get; set; } = 1_200;

    /// <inheritdoc/>
    public int TimeoutSeconds { get; set; } = 60;

    /// <inheritdoc/>
    public bool EnableRetry { get; set; } = true;

    /// <inheritdoc/>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <inheritdoc/>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ClientId))
            throw new InvalidOperationException("Finra:ClientId is required.");
        if (string.IsNullOrWhiteSpace(ClientSecret))
            throw new InvalidOperationException("Finra:ClientSecret is required.");
    }
}
