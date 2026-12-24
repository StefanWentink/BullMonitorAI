using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckScopeTests
{
    [Fact]
    public void GetStableKeyHash_IsDeterministicForEquivalentScopes()
    {
        var first = new SnapshotCheckScope("source", "dataset", "entity", "scope");
        var second = new SnapshotCheckScope("source", "dataset", "entity", "scope");

        first.GetStableKeyHash().Should().Equal(second.GetStableKeyHash());
    }

    [Theory]
    [InlineData("source", "dataset", "entity", "scope", "source", "dataset", "entity", "scope|other")]
    [InlineData("source", "dataset", "entity", "scope", "source", "dataset", "entity|scope", "other")]
    [InlineData("source", "dataset", "entity", "scope", "source", "dataset|entity", "scope", "other")]
    [InlineData("source", "dataset", "entity", "scope", "source|dataset", "entity", "scope", "other")]
    [InlineData("source", "dataset", "entity", "scope", "source", "data|set", "entity", "scope")]
    public void GetStableKeyHash_LengthPrefixingAvoidsComponentBoundaryAmbiguity(
        string sourceA,
        string datasetA,
        string entityA,
        string scopeA,
        string sourceB,
        string datasetB,
        string entityB,
        string scopeB)
    {
        var first = new SnapshotCheckScope(sourceA, datasetA, entityA, scopeA);
        var second = new SnapshotCheckScope(sourceB, datasetB, entityB, scopeB);

        first.GetStableKeyHash().Should().NotEqual(second.GetStableKeyHash());
    }

    [Fact]
    public void GetStableKeyHash_ProducesSha256Length()
    {
        var scope = new SnapshotCheckScope("source", "dataset", "entity", "scope");

        scope.GetStableKeyHash().Should().HaveCount(32);
    }

    [Fact]
    public void Scope_ExceedingSqlStorageLength_RejectsInput()
    {
        var action = () => new SnapshotCheckScope("s", "d", new string('e', SnapshotCheckScope.EntityMaximumLength + 1), "scope");

        action.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("entity");
    }
}
