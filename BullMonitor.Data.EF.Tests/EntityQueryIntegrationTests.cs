using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.EF.Tests.Infrastructure;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.EF.Tests;

/// <summary>
/// Integration tests that prove <see cref="Queries.EntityQuery{T}"/> translates
/// <see cref="IQueryCommand{T,TProjection}"/> to valid SQL against a real database.
/// Requires a populated BullMonitor database (connection string in appsettings).
/// </summary>
[Trait("Category", "Integration")]
public class EntityQueryIntegrationTests(IntegrationDbFixture fixture)
    : IClassFixture<IntegrationDbFixture>
{
    // ── Get ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_WithCondition_ReturnsFilteredResults()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock>();
        command.AddCondition(s => s.IsActive);

        var result = await query.Get(command, CancellationToken.None);

        result.Should().NotBeEmpty("there should be active stocks in the database");
        result.Should().OnlyContain(s => s.IsActive);
    }

    [Fact]
    public async Task Get_WithProjection_ReturnsProjectedResults()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock, string>
        {
            Projection = s => s.Symbol,
            Take = 5
        };

        var result = await query.Get(command, CancellationToken.None);

        result.Should().HaveCountLessOrEqualTo(5);
        result.Should().OnlyContain(s => !string.IsNullOrWhiteSpace(s));
    }

    [Fact]
    public async Task Get_WithOrderAndTake_ReturnsOrderedPage()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock> { Take = 10 };
        command.AddOrder(false, s => s.Symbol);

        var result = await query.Get(command, CancellationToken.None);

        result.Should().HaveCountLessOrEqualTo(10);
        result.Select(s => s.Symbol).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_WithSkipAndTake_PagesCorrectly()
    {
        var query = fixture.CreateQuery<Stock>();

        var page1Command = new QueryCommand<Stock> { Take = 5 };
        page1Command.AddOrder(false, s => s.Id);
        var page1 = await query.Get(page1Command, CancellationToken.None);

        var page2Command = new QueryCommand<Stock> { Skip = 5, Take = 5 };
        page2Command.AddOrder(false, s => s.Id);
        var page2 = await query.Get(page2Command, CancellationToken.None);

        page1.Select(s => s.Id).Should().NotIntersectWith(page2.Select(s => s.Id),
            "pages should not overlap");
    }

    [Fact]
    public async Task Get_WithMultipleConditions_CombinesAsAnd()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock> { Take = 10 };
        command.AddCondition(s => s.IsActive);
        command.AddCondition(s => s.Symbol.StartsWith("A"));

        var result = await query.Get(command, CancellationToken.None);

        result.Should().OnlyContain(s => s.IsActive && s.Symbol.StartsWith("A"));
    }

    [Fact]
    public async Task Get_WithInclude_LoadsNavigation()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock> { Take = 3 };
        command.AddIncludes(s => s.Industry);

        var result = await query.Get(command, CancellationToken.None);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(s => s.Industry != null);
    }

    [Fact]
    public async Task Get_WithDescendingOrder_SortsCorrectly()
    {
        var query = fixture.CreateQuery<StockPrice>();
        var command = new QueryCommand<StockPrice> { Take = 10 };
        command.AddOrder(true, p => p.Date);

        var result = await query.Get(command, CancellationToken.None);

        result.Should().NotBeEmpty();
        result.Select(p => p.Date).Should().BeInDescendingOrder();
    }

    // ── Single / First ────────────────────────────────────────────────────────

    [Fact]
    public async Task Single_WithCondition_ReturnsSingleEntity()
    {
        // Get a known symbol first
        var query = fixture.CreateQuery<Stock>();
        var allCommand = new QueryCommand<Stock> { Take = 1 };
        var first = (await query.Get(allCommand, CancellationToken.None)).First();

        var singleCommand = new QueryCommand<Stock>();
        singleCommand.AddCondition(s => s.Id == first.Id);

        var result = await query.Single(singleCommand, CancellationToken.None);

        result.Should().NotBeNull();
        result!.Id.Should().Be(first.Id);
        result.Symbol.Should().Be(first.Symbol);
    }

    [Fact]
    public async Task Single_NoMatch_ReturnsNull()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock>();
        command.AddCondition(s => s.Symbol == "ZZZZNOTEXIST999");

        var result = await query.Single(command, CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact]
    public async Task First_WithOrderAndProjection_ReturnsCorrectResult()
    {
        var query = fixture.CreateQuery<StockPrice>();
        var command = new QueryCommand<StockPrice, DateOnly>
        {
            Projection = p => p.Date
        };
        command.AddOrder(true, p => p.Date);

        var result = await query.First(command, CancellationToken.None);

        result.Should().NotBe(default, "there should be price data in the database");
    }

    // ── Count ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Count_NoCondition_ReturnsPositiveCount()
    {
        var query = fixture.CreateQuery<Stock>();

        var result = await query.Count(null, CancellationToken.None);

        result.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Count_WithCondition_ReturnsFilteredCount()
    {
        var query = fixture.CreateQuery<Stock>();

        var totalCount = await query.Count(null, CancellationToken.None);
        var activeCount = await query.Count(s => s.IsActive, CancellationToken.None);

        activeCount.Should().BeLessOrEqualTo(totalCount);
    }

    // ── Complex projections ───────────────────────────────────────────────────

    private record StockSymbolName(string Symbol, string Name);

    [Fact]
    public async Task Get_WithRecordProjection_TranslatesToSql()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock, StockSymbolName>
        {
            Projection = s => new StockSymbolName(s.Symbol, s.Name),
            Take = 5
        };
        command.AddOrder(false, s => s.Symbol);

        var result = await query.Get(command, CancellationToken.None);

        result.Should().HaveCountLessOrEqualTo(5);
        result.Should().OnlyContain(r => !string.IsNullOrWhiteSpace(r.Symbol));
        result.Select(r => r.Symbol).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_WithNavigationProjection_TranslatesToJoin()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock, string>
        {
            Projection = s => s.Industry.Name,
            Take = 5
        };

        var result = await query.Get(command, CancellationToken.None);

        result.Should().HaveCountLessOrEqualTo(5);
        result.Should().OnlyContain(name => !string.IsNullOrWhiteSpace(name));
    }

    // ── AsSplitQuery threshold ────────────────────────────────────────────────

    [Fact]
    public async Task Get_WithMultipleIncludes_UsesSplitQueryWithoutError()
    {
        var query = fixture.CreateQuery<Stock>();
        var command = new QueryCommand<Stock> { Take = 3 };
        command.AddIncludes(s => s.Industry);
        command.AddIncludes(s => s.StockMarket);

        // This should trigger AsSplitQuery (>= 2 includes) and still work
        var result = await query.Get(command, CancellationToken.None);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(s => s.Industry != null && s.StockMarket != null);
    }

    // ── GetGrouped ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetGrouped_GroupByStockId_MaxDate_TranslatesToSql()
    {
        var query = fixture.CreateQuery<StockScoreHistory>();
        var command = new GroupedQueryCommand<StockScoreHistory, int, LatestSnapshotProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestSnapshotProjection(
                g.Key,
                g.Max(h => h.SnapshotDate)),
            Take = 10
        };

        var result = await query.GetGrouped(command, CancellationToken.None);

        result.Should().NotBeEmpty("there should be score history in the database");
        result.Should().HaveCountLessOrEqualTo(10);
        result.Should().OnlyContain(r => r.StockId > 0);
    }

    [Fact]
    public async Task GetGrouped_WithCondition_FiltersBeforeGrouping()
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7);
        var query = fixture.CreateQuery<StockScoreHistory>();
        var command = new GroupedQueryCommand<StockScoreHistory, int, LatestSnapshotProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestSnapshotProjection(
                g.Key,
                g.Max(h => h.SnapshotDate))
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff);

        var result = await query.GetGrouped(command, CancellationToken.None);

        result.Should().NotBeEmpty();
        result.Should().OnlyContain(r => r.MaxDate >= cutoff);
    }

    [Fact]
    public async Task GetGrouped_WithDateWindowCondition_MatchesClosestPastPattern()
    {
        // Mirrors GetClosestPastPerStockAsync: filter to [earliest, latestAllowed] window
        var latestAllowed = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7);
        var earliest = latestAllowed.AddDays(-14);
        var query = fixture.CreateQuery<StockScoreHistory>();
        var command = new GroupedQueryCommand<StockScoreHistory, int, LatestSnapshotProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestSnapshotProjection(
                g.Key,
                g.Max(h => h.SnapshotDate))
        };
        command.AddCondition(h => h.SnapshotDate >= earliest && h.SnapshotDate <= latestAllowed);

        var result = await query.GetGrouped(command, CancellationToken.None);

        // Window may be empty depending on snapshot frequency; verify constraint holds when data exists.
        if (result.Count > 0)
        {
            result.Should().OnlyContain(r => r.MaxDate >= earliest && r.MaxDate <= latestAllowed);
        }
    }

    [Fact]
    public async Task GetGrouped_WithOrderAndSkipTake_PagesCorrectly()
    {
        var query = fixture.CreateQuery<StockScoreHistory>();
        var page1Command = new GroupedQueryCommand<StockScoreHistory, int, LatestSnapshotProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestSnapshotProjection(
                g.Key,
                g.Max(h => h.SnapshotDate)),
            Take = 5
        };
        page1Command.AddOrder(descending: true, r => (object)r.MaxDate);

        var page2Command = new GroupedQueryCommand<StockScoreHistory, int, LatestSnapshotProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new LatestSnapshotProjection(
                g.Key,
                g.Max(h => h.SnapshotDate)),
            Skip = 5,
            Take = 5
        };
        page2Command.AddOrder(descending: true, r => (object)r.MaxDate);

        var page1 = await query.GetGrouped(page1Command, CancellationToken.None);
        var page2 = await query.GetGrouped(page2Command, CancellationToken.None);

        page1.Should().HaveCount(5);
        page2.Should().HaveCount(5);
        page1.Select(r => r.StockId).Should().NotIntersectWith(page2.Select(r => r.StockId));
    }

    [Fact]
    public async Task GetGrouped_WithConvictionScoreMax_TranslatesToSql()
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-14);
        var query = fixture.CreateQuery<StockScoreHistory>();
        var command = new GroupedQueryCommand<StockScoreHistory, int, ScoreAggregateProjection>
        {
            GroupBy = h => h.StockId,
            Projection = g => new ScoreAggregateProjection(
                g.Key,
                g.Max(h => h.SnapshotDate),
                g.Max(h => h.ConvictionScore)),
            Take = 10
        };
        command.AddCondition(h => h.SnapshotDate >= cutoff && h.ConvictionScore != null);
        command.AddOrder(descending: true, r => (object)r.MaxConvictionScore!);

        var result = await query.GetGrouped(command, CancellationToken.None);

        result.Should().NotBeEmpty();
        result.Should().BeInDescendingOrder(r => r.MaxConvictionScore);
    }

    // ── Projection records for GroupBy tests ──────────────────────────────────

    private record LatestSnapshotProjection(int StockId, DateOnly MaxDate);

    private record ScoreAggregateProjection(int StockId, DateOnly MaxDate, double? MaxConvictionScore);
}
