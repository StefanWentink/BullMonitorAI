using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SignalForge.Infrastructure.Finra;

internal sealed record FinraDownloadedFile(Uri Origin, string Content, byte[] ContentHash, long ContentLength);

internal interface IFinraDailyFileClient
{
    Task<FinraDownloadedFile> DownloadAsync(DateOnly tradeDate, CancellationToken cancellationToken);
}

internal sealed class FinraDailyFileClient(IHttpClientFactory HttpClientFactory) : IFinraDailyFileClient
{
    internal const string HttpClientName = "finra";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static Uri BuildUri(DateOnly tradeDate) =>
        new($"https://cdn.finra.org/equity/regsho/daily/CNMSshvol{tradeDate:yyyyMMdd}.txt");

    public async Task<FinraDownloadedFile> DownloadAsync(DateOnly tradeDate, CancellationToken cancellationToken)
    {
        var uri = BuildUri(tradeDate);
        using var client = HttpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            throw new HttpRequestException(
                $"FINRA returned HTTP {(int)response.StatusCode} for {tradeDate:yyyy-MM-dd}. The file may be unavailable, unpublished, or access may be denied; the date cannot be classified as a holiday.",
                null,
                response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        string content;
        try
        {
            content = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new FormatException($"The FINRA file for {tradeDate:yyyy-MM-dd} is not valid UTF-8.", exception);
        }

        return new FinraDownloadedFile(uri, content, SHA256.HashData(bytes), bytes.LongLength);
    }
}
