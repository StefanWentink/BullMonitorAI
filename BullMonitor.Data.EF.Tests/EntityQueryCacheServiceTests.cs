using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.EF.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.EF.Tests;

/// <summary>
/// Tests <see cref="Services.EntityQueryCacheService{T}"/> via the <see cref="IEntityQueryService{T}"/> interface.
/// Uses a fake <see cref="IEntityQuery{T}"/> that returns a fixed in-memory list.
/// </summary>
public class EntityQueryCacheServiceTests
{
    public class TestItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public DateOnly Date { get; set; }
    }

    private record NameProjection(string Name);

    /// <summary>
    /// Minimal <see cref="IEntityQuery{T}"/> that stores items in memory —
    /// only <see cref="Get{TProjection}"/> is used by the cache service for the initial load.
    /// </summary>
    private sealed class FakeEntityQuery(List<TestItem> items) : IEntityQuery<TestItem>
    {
        public Task<List<TProjection>> Get<TProjection>(
            IQueryCommand<TestItem, TProjection> command,
            CancellationToken cancellationToken)
        {
            IEnumerable<TestItem> q = items;

            foreach (var condition in command.Conditions)
                q = q.Where(condition.Compile());

            var projection = command.Projection.Compile();
            return Task.FromResult(q.Select(projection).ToList());
        }

        public Task<TProjection?> Single<TProjection>(
            IQueryCommand<TestItem, TProjection> command,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<TProjection?> First<TProjection>(
            IQueryCommand<TestItem, TProjection> command,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<long> Count(
            System.Linq.Expressions.Expression<Func<TestItem, bool>>? condition,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<List<TProjection>> GetGrouped<TKey, TProjection>(
            IGroupedQueryCommand<TestItem, TKey, TProjection> command,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private static List<TestItem> SampleItems =>
    [
        new() { Id = 1, Name = "Apple",   Date = new DateOnly(2025, 1, 1) },
        new() { Id = 2, Name = "Banana",  Date = new DateOnly(2025, 2, 1) },
        new() { Id = 3, Name = "Cherry",  Date = new DateOnly(2025, 3, 1) },
        new() { Id = 4, Name = "Date",    Date = new DateOnly(2025, 4, 1) },
        new() { Id = 5, Name = "Elder",   Date = new DateOnly(2025, 5, 1) },
    ];

    private static IEntityQueryService<TestItem> CreateService(List<TestItem>? items = null)
        => new EntityQueryCacheService<TestItem>(new FakeEntityQuery(items ?? SampleItems));

    [Fact]
    public async Task Get_NoConditions_ReturnsAll()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        var result = await svc.Get(command, CancellationToken.None);
        result.Should().HaveCount(5);
    }

    [Fact]
    public async Task Get_WithCondition_FiltersCorrectly()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        command.AddCondition(x => x.Id > 3);
        var result = await svc.Get(command, CancellationToken.None);
        result.Should().HaveCount(2);
        result.Select(x => x.Id).Should().BeEquivalentTo([4, 5]);
    }

    [Fact]
    public async Task Get_WithProjection_ProjectsCorrectly()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem, NameProjection>
        {
            Projection = x => new NameProjection(x.Name)
        };
        command.AddCondition(x => x.Id == 1);
        var result = await svc.Get(command, CancellationToken.None);
        result.Should().ContainSingle().Which.Name.Should().Be("Apple");
    }

    [Fact]
    public async Task Get_WithOrderDescending_OrdersCorrectly()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        command.AddOrder(true, x => x.Date);
        var result = await svc.Get(command, CancellationToken.None);
        result.Select(x => x.Id).Should().ContainInOrder([5, 4, 3, 2, 1]);
    }

    [Fact]
    public async Task Get_WithTake_LimitsResults()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem> { Take = 2 };
        var result = await svc.Get(command, CancellationToken.None);
        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task Get_WithSkipAndTake_PagesCorrectly()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem> { Skip = 2, Take = 2 };
        var result = await svc.Get(command, CancellationToken.None);
        result.Should().HaveCount(2);
        result.Select(x => x.Id).Should().BeEquivalentTo([3, 4]);
    }

    [Fact]
    public async Task Single_ReturnsFirstMatch()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        command.AddCondition(x => x.Name == "Cherry");
        var result = await svc.Single(command, CancellationToken.None);
        result.Should().NotBeNull();
        result!.Id.Should().Be(3);
    }

    [Fact]
    public async Task Single_NoMatch_ReturnsNull()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        command.AddCondition(x => x.Name == "NotExists");
        var result = await svc.Single(command, CancellationToken.None);
        result.Should().BeNull();
    }

    [Fact]
    public async Task First_WithOrder_ReturnsFirstByOrder()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem>();
        command.AddOrder(true, x => x.Date);
        var result = await svc.First(command, CancellationToken.None);
        result.Should().NotBeNull();
        result!.Id.Should().Be(5); // Most recent date
    }

    [Fact]
    public async Task First_WithProjection_ProjectsCorrectly()
    {
        var svc = CreateService();
        var command = new QueryCommand<TestItem, NameProjection>
        {
            Projection = x => new NameProjection(x.Name)
        };
        command.AddOrder(false, x => x.Name);
        var result = await svc.First(command, CancellationToken.None);
        result.Should().NotBeNull();
        result!.Name.Should().Be("Apple"); // Alphabetically first
    }

    [Fact]
    public async Task Count_NoCondition_CountsAll()
    {
        var svc = CreateService();
        var result = await svc.Count(null, CancellationToken.None);
        result.Should().Be(5);
    }

    [Fact]
    public async Task Count_WithCondition_CountsFiltered()
    {
        var svc = CreateService();
        var result = await svc.Count(x => x.Id >= 3, CancellationToken.None);
        result.Should().Be(3);
    }

    [Fact]
    public async Task Get_CachesAcrossMultipleCalls()
    {
        // The cache loads data once; subsequent calls with different commands
        // should still work against the same cached data.
        var svc = CreateService();

        var all = await svc.Get(new QueryCommand<TestItem>(), CancellationToken.None);
        all.Should().HaveCount(5);

        var command = new QueryCommand<TestItem>();
        command.AddCondition(x => x.Id == 1);
        var filtered = await svc.Get(command, CancellationToken.None);
        filtered.Should().HaveCount(1);
    }
}
