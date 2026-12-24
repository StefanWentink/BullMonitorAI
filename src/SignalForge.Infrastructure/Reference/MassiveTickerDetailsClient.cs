using System.Net.Http.Headers;

namespace SignalForge.Infrastructure.Reference;

internal interface IMassiveTickerDetailsClient
{
    Task<MassiveTickerDetails> GetAsync(string ticker, CancellationToken cancellationToken);
}

internal sealed class MassiveTickerDetailsClient(HttpClient Client, string ApiKey) : IMassiveTickerDetailsClient
{
    public async Task<MassiveTickerDetails> GetAsync(string ticker, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ticker);
        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            throw new InvalidOperationException("The Massive reference API key is not configured.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://api.polygon.io/v3/reference/tickers/{Uri.EscapeDataString(ticker)}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Massive reference request failed with HTTP {(int)response.StatusCode}.", null, response.StatusCode);
        }
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return MassiveTickerDetailsParser.Parse(json, ticker);
    }
}
