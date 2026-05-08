---
name: testing
description: >-
  Unit/integration split, scoring test patterns, coverage requirements
---

# Testing — BullMonitor Reference

## Test project structure

```
tst/
  BullMonitor.Data.Analysis.Tests/       Unit tests — scoring engine dimensions
  BullMonitor.Application.Tests/         Unit tests — MediatR handlers (to create)
  BullMonitor.Mine.*.Tests/              Integration tests — live provider calls
  BullMonitor.Services.Stock.Tests/      Smoke tests — import services
```

---

## Test categories

| Category | Requires live credentials | Can run in CI | Naming |
|---|---|---|---|
| **Unit** | ❌ | ✅ | `XxxTests.cs` |
| **Integration** | ✅ | ❌ (skipped when no config) | `XxxIntegrationTests.cs` |
| **Smoke** | ✅ | ❌ | `XxxSmokeTests.cs` |

---

## Scoring engine unit tests — pattern

Each dimension computer gets its own test class. Use the golden-record pattern: fixed input → fixed expected output.

```csharp
public sealed class MomentumScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    // Helper: build StockAnalysisData with only the fields relevant to momentum
    private static double? ScoreFor(
        double? rsRating,
        int? technicalScore,
        double? sma21, double? sma50, double? sma200,
        decimal? currentPrice,
        StockAnalysisOptions? options = null)
    {
        var data = new StockAnalysisData
        {
            Stock = new Stock { Symbol = "TEST" },
            LatestTipRanks = new TipRanksRating
            {
                TechnicalScore = technicalScore,
                TechnicalSma21 = sma21,
                TechnicalSma50 = sma50,
                TechnicalSma200 = sma200,
            },
            LatestPrice = currentPrice is decimal p ? new StockPrice { Close = p } : null,
            RsRating = rsRating,
        };
        return StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Momentum")?.Score;
    }

    [Fact]
    public void NullData_ReturnsNullDimension()
        => ScoreFor(null, null, null, null, null, null).Should().BeNull();

    [Fact]
    public void PerfectAlignment_ScoresHigh()
    {
        // RS=95, tech=85, price above all SMAs, golden cross stacked
        var score = ScoreFor(95, 85, sma21: 150, sma50: 140, sma200: 120, currentPrice: 160);
        score.Should().BeGreaterThan(80);
    }

    [Fact]
    public void BearishAlignment_ScoresLow()
    {
        // RS=15, price below all SMAs, inverted
        var score = ScoreFor(15, 20, sma21: 200, sma50: 190, sma200: 180, currentPrice: 150);
        score.Should().BeLessThan(30);
    }

    [Fact]
    public void MissingRS_AppliesCoveragePenalty()
    {
        var withRs    = ScoreFor(80, 75, 150, 140, 120, 160);
        var withoutRs = ScoreFor(null, 75, 150, 140, 120, 160);
        withRs.Should().BeGreaterThan(withoutRs!.Value);
    }
}
```

---

## Coverage requirements for scoring engine

Each of these must have at least one test class before changes are accepted:

- [ ] `AnalystConvictionScoreTests` ✅ (exists)
- [ ] `MomentumScoreTests`
- [ ] `FundamentalScoreTests`
- [ ] `GrowthScoreTests`
- [ ] `SentimentScoreTests`
- [ ] `AiInsightScoreTests`
- [ ] `InsiderActivityScoreTests`
- [ ] `ShortInterestModifierTests`
- [ ] `EarningsPenaltyTests`
- [ ] `WeightedDimensionScoreTests` (coverage penalty math)
- [ ] `FullStackGoldenRecordTests` (fixed snapshot → fixed scores, regression guard)

---

## MediatR handler unit tests

Mock the dependencies, test the handler in isolation.

```csharp
public sealed class GetRankedStocksHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsPagedResult()
    {
        // Arrange
        var mockAnalysis = Substitute.For<IStockAnalysisService>();
        mockAnalysis.GetRankedStocks(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<StockSummaryResponse>(Items: [], Total: 0));

        var handler = new GetRankedStocksHandler(mockAnalysis);

        // Act
        var result = await handler.Handle(new GetRankedStocksQuery(1, 25), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.Items.Should().BeEmpty();
        await mockAnalysis.Received(1).GetRankedStocks(1, 25, Arg.Any<CancellationToken>());
    }
}
```

---

## Recommended test packages

```xml
<PackageReference Include="xunit" Version="2.*" />
<PackageReference Include="xunit.runner.visualstudio" Version="2.*" />
<PackageReference Include="FluentAssertions" Version="7.*" />
<PackageReference Include="NSubstitute" Version="5.*" />
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.*" />
```

FluentAssertions over direct `Assert` calls — more readable failure messages.
NSubstitute over Moq — less ceremony, C# 14 compatible.

---

## Integration test pattern (skip when no credentials)

```csharp
public sealed class TipRanksRatingProviderIntegrationTests(TipRanksIntegrationFixture fixture)
    : IClassFixture<TipRanksIntegrationFixture>
{
    [SkippableFact]  // Xunit.SkippableFact NuGet package
    public async Task GetSnapshot_ReturnsValidData()
    {
        Skip.If(fixture.Provider is null, "TipRanks credentials not configured.");

        var result = await fixture.Provider!.GetSnapshot("AAPL", CancellationToken.None);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeTrue();
    }
}
```

---

## Test data builders

For complex entities, use a builder pattern to reduce test noise:

```csharp
public sealed class StockAnalysisDataBuilder
{
    private TipRanksRating? _tipRanks;
    private ZacksRating?    _zacks;
    private double?          _rsRating;

    public StockAnalysisDataBuilder WithTipRanks(Action<TipRanksRating> configure)
    {
        _tipRanks = new TipRanksRating();
        configure(_tipRanks);
        return this;
    }

    public StockAnalysisDataBuilder WithRsRating(double rs) { _rsRating = rs; return this; }

    public StockAnalysisData Build() => new()
    {
        Stock = new Stock { Symbol = "TEST", Name = "Test" },
        LatestTipRanks = _tipRanks,
        LatestZacks = _zacks,
        RsRating = _rsRating,
    };
}
```

---

## What NOT to test

- EF migrations (covered by `dotnet ef` tooling)
- Angular component rendering (separate Jasmine/Jest tests)
- Provider HTTP mapping (covered by existing `XxxMappingTests`)
- `EntityQueryCacheService` locking logic (thread-safety tests are flaky and slow)

---

## CI pipeline notes

- Unit tests run always: `dotnet test --filter "Category!=Integration"`
- Integration tests run manually or on a dedicated agent with secrets configured.
- `[Trait("Category", "Integration")]` attribute on integration test classes.

---

## DI Integration Fixture Pattern (Generic)

All provider integration test projects use an identical generic fixture pattern. When regenerating tests, follow this template:

```csharp
internal sealed class ProviderIntegrationFixture<T> : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    internal ProviderIntegrationFixture()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var services = new ServiceCollection();

        services.AddLogging(b => b
            .SetMinimumLevel(LogLevel.Debug)
            .AddConsole());

        services.Add{Provider}Providers(configuration);  // Provider-specific registration

        _serviceProvider = services.BuildServiceProvider();
    }

    internal T Create() => _serviceProvider.GetRequiredService<T>();

    public void Dispose() => _serviceProvider.Dispose();
}
```

**Provider registration methods** (each project has one):
- `AddTipRanksProviders(IConfiguration)` — BullMonitor.Mine.TipRanks
- `AddZacksProviders(IConfiguration)` — BullMonitor.Mine.Zacks
- `AddFinancialModelingPrepProviders(IConfiguration)` — BullMonitor.Mine.FinancialModelingPrep
- `AddYahooFinanceProviders(IConfiguration)` — BullMonitor.Mine.YahooFinance (also needs `AddBullMonitorCommon()`)

---

## Moq-based Service Test Pattern

Services with many repository dependencies use field-level mocks:

```csharp
public sealed class SomeServiceTests
{
    private readonly Mock<IEntityQuery<SomeEntity>> _query = new();
    private readonly Mock<IEntityRepositoryService<SomeEntity>> _repo = new();
    private readonly Mock<ILogger<SomeService>> _logger = new();

    private SomeService CreateSut() => new(
        _query.Object,
        _repo.Object,
        _logger.Object
    );
}
```

---

## Raw API Probe Test Pattern

Tests that call external APIs directly for exploration/documentation:

```csharp
public sealed class EdgarRawApiTests
{
    private readonly ITestOutputHelper _output;
    private readonly HttpClient _http = new();

    public EdgarRawApiTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public async Task SomeEndpoint_ReturnsExpectedShape()
    {
        var response = await _http.GetAsync("https://...");
        response.EnsureSuccessStatusCode();
        _output.WriteLine(await response.Content.ReadAsStringAsync());
    }
}
```

---

## DTO Serialization Test Pattern

```csharp
public sealed class SomeDtoSerializationTests
{
    private const string Json = """[{"field": "value", ...}]""";

    [Fact]
    public void Deserializes_LiveResponseShape()
    {
        var records = JsonSerializer.Deserialize<List<SomeDto>>(Json);
        records.Should().NotBeNullOrEmpty();
    }
}
```


