using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SignalForge.Infrastructure.Finra;

internal sealed record FinraDownloadedFile(Uri Origin, string Content, byte[] ContentHash, long ContentLength);

internal sealed class FinraDailyFileClient(IHttpClientFactory HttpClientFactory)
{
    internal const string HttpClientName = "finra";

    internal static Uri BuildUri(DateOnly tradeDate) =>
        new($"https://cdn.finra.org/equity/regsho/daily/CNMSshvol{tradeDate:yyyyMMdd}.txt");

    /// <summary>Returns null when FINRA has no file for the date. FINRA's CDN answers 403 or 404 for unpublished files.</summary>
    internal async Task<FinraDownloadedFile?> DownloadAsync(DateOnly tradeDate, CancellationToken cancellationToken)
    {
        var uri = BuildUri(tradeDate);
        using var client = HttpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return new FinraDownloadedFile(uri, Encoding.UTF8.GetString(bytes), SHA256.HashData(bytes), bytes.LongLength);
    }
}
