using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Services;
using BullMonitor.Data.EF.Tests.Infrastructure;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.EF.Tests;

/// <summary>
/// Integration tests for <see cref="StockScoreHistoryQueryService"/>
/// running against a real database to prove LINQ-to-SQL translation works.
/// </summary>
[Trait("Category", "Integration")]
public class StockScoreHistoryQueryServiceTests(IntegrationDbFixture fixture)
    : IClassFixture<IntegrationDbFixture>
{
    private StockScoreHistoryQueryService CreateService()
        => new(fixture.CreateQuery<StockScoreHistory>());

    [Fact]
    public async Task GetTopStockIds_ReturnsNonEmptyList()
    {
        var service = CreateService();

        var result = await service.GetTopStockIdsAsync(take: 50, maxAgeDays: 14);

        result.Should().NotBeEmpty("there should be scored stocks in history");
        result.Should().HaveCountLessOrEqualTo(50);
    }

    [Fact]
    public async Task GetTopStockIds_ReturnsDistinctIds()
    {
        var service = CreateService();

        var result = await service.GetTopStockIdsAsync(take: 100, maxAgeDays: 14);

        result.Should().OnlyHaveUniqueItems("each stock should appear only once");
    }

    [Fact]
    public async Task GetTopStockIds_WithSkip_DoesNotOverlap()
    {
        var service = CreateService();

        var page1 = await service.GetTopStockIdsAsync(take: 50, skip: 0, maxAgeDays: 14);
        var page2 = await service.GetTopStockIdsAsync(take: 50, skip: 50, maxAgeDays: 14);

        page1.Should().NotIntersectWith(page2, "pages should not overlap");
    }

    [Fact]
    public async Task GetTopStockIds_IsOrderedByConvictionScoreDescending()
    {
        var service = CreateService();

        // Get top 20 IDs, then fetch their latest scores to verify ordering
        var topIds = await service.GetTopStockIdsAsync(take: 20, maxAgeDays: 14);
        if (topIds.Count < 2) return; // Not enough data to verify ordering

        var scores = new List<double>();
        foreach (var id in topIds)
        {
            var latest = await service.GetLatestForStockAsync(id, maxAgeDays: 14);
            if (latest?.ConvictionScore is double score)
                scores.Add(score);
        }

        scores.Should().BeInDescendingOrder("top stock IDs should be ordered by ConvictionScore descending");
    }

    [Fact]
    public async Task GetLatestForStock_WithValidStock_ReturnsSnapshot()
    {
        var service = CreateService();

        // Get a known stock ID from the top
        var topIds = await service.GetTopStockIdsAsync(take: 1, maxAgeDays: 14);
        topIds.Should().NotBeEmpty();

        var result = await service.GetLatestForStockAsync(topIds[0], maxAgeDays: 14);

        result.Should().NotBeNull();
        result!.StockId.Should().Be(topIds[0]);
        result.ConvictionScore.Should().NotBeNull();
    }

    [Fact]
    public async Task GetLatestForStock_WithInvalidStock_ReturnsNull()
    {
        var service = CreateService();

        var result = await service.GetLatestForStockAsync(stockId: -999, maxAgeDays: 14);

        result.Should().BeNull();
    }

    [Fact]
    public async Task GetHistoryForStock_ReturnsOrderedByDateAscending()
    {
        var service = CreateService();

        var topIds = await service.GetTopStockIdsAsync(take: 1, maxAgeDays: 14);
        topIds.Should().NotBeEmpty();

        var result = await service.GetHistoryForStockAsync(topIds[0], days: 90);

        result.Should().NotBeEmpty();
        result.Select(h => h.SnapshotDate).Should().BeInAscendingOrder();
        result.Should().OnlyContain(h => h.StockId == topIds[0]);
    }

    [Fact]
    public async Task GetScoredStockCount_ReturnsPositiveCount()
    {
        var service = CreateService();

        var count = await service.GetScoredStockCountAsync(maxAgeDays: 14);

        count.Should().BeGreaterThan(0, "there should be scored stocks in history");
    }

    [Fact]
    public async Task GetScoredStockCount_IsConsistentWithGetTopStockIds()
    {
        var service = CreateService();

        var count = await service.GetScoredStockCountAsync(maxAgeDays: 14);
        // Requesting more than exist should return count items
        var allIds = await service.GetTopStockIdsAsync(take: count + 100, maxAgeDays: 14);

        allIds.Should().HaveCount(count,
            "GetTopStockIds with take > count should return exactly count items");
    }
}
