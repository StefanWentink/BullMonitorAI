using System.Net;
using BullMonitor.Mine.Polygon;
using BullMonitor.Mine.Polygon.Providers;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BullMonitor.Services.Stock.Tests;

public sealed class PolygonProviderProbeTests
{
    [Theory]
    [InlineData("{\"status\":\"OK\",\"queryCount\":0,\"resultsCount\":0}", true, 0)]
    [InlineData("{\"status\":\"OK\",\"queryCount\":1,\"resultsCount\":1,\"results\":[{\"T\":\"MSFT\",\"c\":100}]}", true, 1)]
    [InlineData("{}", false, 0)]
    [InlineData("{\"status\":\"ERROR\",\"queryCount\":0,\"resultsCount\":0}", false, 0)]
    [InlineData("{\"status\":\"OK\",\"resultsCount\":1,\"results\":[{\"T\":\"MSFT\",\"c\":0}]}", false, 0)]
    [InlineData("{\"status\":\"OK\",\"resultsCount\":2,\"results\":[{\"T\":\"MSFT\",\"c\":100}]}", false, 0)]
    public async Task GetGroupedDaily_ValidatesResponse(string body, bool expectSuccess, int expectedBars)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Polygon:ApiKey"] = "test",
            ["Polygon:MaxRequestsPerMinute"] = "1000"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPolygon(configuration);
        services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(body));
        using var serviceProvider = services.BuildServiceProvider();

        var result = await serviceProvider.GetRequiredService<IPolygonGroupedDailyProvider>()
            .GetGroupedDaily(new DateOnly(2026, 12, 16), CancellationToken.None);

        if (expectSuccess)
        {
            result.Should().NotBeNull();
            result!.Bars.Should().HaveCount(expectedBars);
            result.IsForbidden.Should().BeFalse();
        }
        else result.Should().BeNull();
    }

    private sealed class FakeClientFactory(string body) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FakeHandler(body));
    }

    private sealed class FakeHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
}
