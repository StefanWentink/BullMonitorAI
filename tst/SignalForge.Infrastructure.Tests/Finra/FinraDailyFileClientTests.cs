using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SignalForge.Infrastructure.Finra;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Finra;

public sealed class FinraDailyFileClientTests
{
    private static readonly DateOnly Day = new(2026, 12, 18);

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task DownloadAsync_AmbiguousResponse_ReportsDateAndStatus(HttpStatusCode statusCode)
    {
        var client = CreateFileClient(_ => new HttpResponseMessage(statusCode));

        var act = () => client.DownloadAsync(Day, CancellationToken.None);

        var error = await act.Should().ThrowAsync<HttpRequestException>();
        error.Which.StatusCode.Should().Be(statusCode);
        error.Which.Message.Should().Contain("2026-12-18").And.Contain($"HTTP {(int)statusCode}")
            .And.Contain("cannot be classified as a holiday");
    }

    [Fact]
    public async Task DownloadAsync_ServerError_Throws()
    {
        var client = CreateFileClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var act = () => client.DownloadAsync(Day, CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task DownloadAsync_Success_ReturnsContentHashAndOrigin()
    {
        const string content = "Date|Symbol|ShortVolume|ShortExemptVolume|TotalVolume|Market\n0\n";
        Uri? requested = null;
        var client = CreateFileClient(request =>
        {
            requested = request.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) };
        });

        var file = await client.DownloadAsync(Day, CancellationToken.None);

        file.Should().NotBeNull();
        file.Content.Should().Be(content);
        file.ContentLength.Should().Be(Encoding.UTF8.GetByteCount(content));
        file.ContentHash.Should().Equal(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        requested!.ToString().Should().Be("https://cdn.finra.org/equity/regsho/daily/CNMSshvol20261218.txt");
        file.Origin.Should().Be(requested);
    }

    [Fact]
    public void WeekdayRange_SkipsWeekends()
    {
        var days = WeekdayRange.Enumerate(new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 22));

        days.Should().Equal(new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22));
    }

    private static FinraDailyFileClient CreateFileClient(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHttpClientFactory(respond));

    private sealed class StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> Respond) : IHttpClientFactory
    {
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The returned HttpClient owns and disposes the handler.")]
        public HttpClient CreateClient(string name) => new(new StubHandler(Respond));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> Respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Respond(request));
    }
}
