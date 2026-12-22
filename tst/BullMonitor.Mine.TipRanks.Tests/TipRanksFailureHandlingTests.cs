using System.Net;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BullMonitor.Mine.TipRanks.Tests;

public sealed class TipRanksFailureHandlingTests
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task RatingSnapshot_HttpFailure_DoesNotMarkSymbolUnavailable(HttpStatusCode status)
    {
        using var services = CreateServices(status);
        var provider = services.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksData>>>();

        var result = await provider.GetSnapshot("MSFT", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeFalse();
        result.IsNotFound.Should().BeFalse();
        result.ErrorMessage.Should().Contain($"HTTP {(int)status}");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task PriceSnapshot_HttpFailure_DoesNotMarkSymbolUnavailable(HttpStatusCode status)
    {
        using var services = CreateServices(status);
        var provider = services.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksPriceData>>>();

        var result = await provider.GetSnapshot("MSFT", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeFalse();
        result.IsNotFound.Should().BeFalse();
        result.ErrorMessage.Should().Contain($"HTTP {(int)status}");
    }

    [Fact]
    public async Task RatingSnapshot_MissingStockInPayload_DoesNotMarkSymbolUnavailable()
    {
        using var services = CreateServices(HttpStatusCode.OK, "{\"models\":{}}");
        var provider = services.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksData>>>();

        var result = await provider.GetSnapshot("MSFT", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeFalse();
        result.IsNotFound.Should().BeFalse();
        result.ErrorMessage.Should().Contain("No stock entry");
    }

    [Fact]
    public async Task PriceSnapshot_MissingStockInPayload_DoesNotMarkSymbolUnavailable()
    {
        using var services = CreateServices(HttpStatusCode.OK, "{\"models\":{}}");
        var provider = services.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksPriceData>>>();

        var result = await provider.GetSnapshot("MSFT", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeFalse();
        result.IsNotFound.Should().BeFalse();
        result.ErrorMessage.Should().Contain("No stock entry");
    }

    [Fact]
    public async Task PriceSnapshot_ValidPayload_ReturnsSuccess()
    {
        const string body = """{"models":{"stocks":[{"_id":"MSFT"}],"stocks_extra":[{"_id":"MSFT"}]}}""";
        using var services = CreateServices(HttpStatusCode.OK, body);
        var provider = services.GetRequiredService<IExternalDataProvider<ProviderResult<TipRanksPriceData>>>();

        var result = await provider.GetSnapshot("MSFT", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeTrue();
        result.IsNotFound.Should().BeFalse();
        result.Result.Should().NotBeNull();
    }

    private static ServiceProvider CreateServices(HttpStatusCode status, string body = "")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTipRanksProviders(options =>
        {
            options.MaxRequestsPerMinute = 1000;
            options.EnableRetry = false;
        });
        services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(status, body));
        return services.BuildServiceProvider();
    }

    private sealed class FakeClientFactory(HttpStatusCode status, string body) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FakeHandler(status, body))
        {
            BaseAddress = new Uri("https://example.test/")
        };
    }

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
