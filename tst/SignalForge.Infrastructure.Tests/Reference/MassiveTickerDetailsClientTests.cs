using System.Net;
using FluentAssertions;
using SignalForge.Infrastructure.Reference;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Reference;

public sealed class MassiveTickerDetailsClientTests
{
    [Fact]
    public async Task GetAsync_ValidResponse_UsesAuthorizationHeaderWithoutKeyInUrl()
    {
        using var handler = new StubHandler(HttpStatusCode.OK, """{"status":"OK","results":{"ticker":"EX.A","name":"Example","primary_exchange":"XNAS","type":"CS","active":true}}""");
        using var http = new HttpClient(handler, disposeHandler: false);
        var client = new MassiveTickerDetailsClient(http, "test-key");

        var result = await client.GetAsync("EX.A", CancellationToken.None);

        result.Ticker.Should().Be("EX.A");
        handler.RequestUri.Should().Be("https://api.polygon.io/v3/reference/tickers/EX.A");
        handler.Scheme.Should().Be("Bearer");
        handler.Parameter.Should().Be("test-key");
    }

    [Fact]
    public async Task GetAsync_Forbidden_ReportsStatusWithoutCredentialOrTreatingItAsMissing()
    {
        using var handler = new StubHandler(HttpStatusCode.Forbidden, "denied");
        using var http = new HttpClient(handler, disposeHandler: false);
        var client = new MassiveTickerDetailsClient(http, "test-key");

        var action = () => client.GetAsync("EX.A", CancellationToken.None);

        var exception = await action.Should().ThrowAsync<HttpRequestException>();
        exception.Which.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        exception.Which.Message.Should().NotContain("test-key");
    }

    [Fact]
    public async Task GetAsync_MissingKey_DoesNotIssueRequest()
    {
        using var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var http = new HttpClient(handler, disposeHandler: false);
        var client = new MassiveTickerDetailsClient(http, "");

        var action = () => client.GetAsync("EX.A", CancellationToken.None);

        await action.Should().ThrowAsync<InvalidOperationException>();
        handler.RequestUri.Should().BeNull();
    }

    private sealed class StubHandler(HttpStatusCode Status, string Content) : HttpMessageHandler
    {
        public string? RequestUri { get; private set; }
        public string? Scheme { get; private set; }
        public string? Parameter { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestUri = request.RequestUri?.AbsoluteUri;
            Scheme = request.Headers.Authorization?.Scheme;
            Parameter = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Content) });
        }
    }
}
