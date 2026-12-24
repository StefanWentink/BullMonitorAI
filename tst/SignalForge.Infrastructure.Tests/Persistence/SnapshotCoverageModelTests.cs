using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class SnapshotCoverageModelTests
{
    [Fact]
    public void Model_SnapshotCoverage_UsesStableKeyPrimaryKeyAndConcurrencyToken()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(SnapshotCoverageRecord))!;

        entity.FindPrimaryKey()!.Properties.Select(property => property.Name).Should().Equal(nameof(SnapshotCoverageRecord.ScopeKeyHash));
        entity.FindProperty(nameof(SnapshotCoverageRecord.ScopeKeyHash))!.GetColumnType().Should().Be("binary(32)");
        entity.FindProperty(nameof(SnapshotCoverageRecord.Status))!.GetMaxLength().Should().Be(32);
        entity.FindProperty(nameof(SnapshotCoverageRecord.Version))!.IsConcurrencyToken.Should().BeTrue();
        entity.GetIndexes().Any(index => index.Properties.Select(property => property.Name).SequenceEqual(
            new[] { nameof(SnapshotCoverageRecord.Source), nameof(SnapshotCoverageRecord.Dataset), nameof(SnapshotCoverageRecord.Entity) }))
            .Should().BeTrue();
    }

    [Fact]
    public void Model_SnapshotCoverage_PreservesFreshnessRetryAndAttemptCounts()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(SnapshotCoverageRecord))!;

        foreach (var name in new[]
        {
            nameof(SnapshotCoverageRecord.LastAttemptAt),
            nameof(SnapshotCoverageRecord.LastSuccessfulCheckAt),
            nameof(SnapshotCoverageRecord.NextDueAt),
            nameof(SnapshotCoverageRecord.RetryNotBefore),
            nameof(SnapshotCoverageRecord.ClaimToken),
            nameof(SnapshotCoverageRecord.ClaimExpiresAt),
            nameof(SnapshotCoverageRecord.ExpectedItemCount),
            nameof(SnapshotCoverageRecord.ValidatedItemCount)
        })
        {
            entity.FindProperty(name).Should().NotBeNull();
        }

        entity.GetProperties().Where(property => property.Name is nameof(SnapshotCoverageRecord.LastSuccessfulCheckAt)
                or nameof(SnapshotCoverageRecord.NextDueAt)
                or nameof(SnapshotCoverageRecord.RetryNotBefore)
                or nameof(SnapshotCoverageRecord.ClaimToken)
                or nameof(SnapshotCoverageRecord.ClaimExpiresAt)
                or nameof(SnapshotCoverageRecord.ExpectedItemCount)
                or nameof(SnapshotCoverageRecord.ValidatedItemCount))
            .Should().AllSatisfy(property => property.IsNullable.Should().BeTrue());
    }

    [Fact]
    public void GenerateCreateScript_SnapshotCoveragePersistsSeparateScopeComponents()
    {
        using var context = CreateContext();
        var script = context.Database.GenerateCreateScript();

        script.Should().Contain("CREATE TABLE [SnapshotCoverage]");
        script.Should().Contain("[ScopeKeyHash] binary(32) NOT NULL");
        script.Should().Contain("[Source] nvarchar(100) NOT NULL");
        script.Should().Contain("[Dataset] nvarchar(100) NOT NULL");
        script.Should().Contain("[Entity] nvarchar(200) NOT NULL");
        script.Should().Contain("[Scope] nvarchar(400) NOT NULL");
        script.Should().Contain("[Status] nvarchar(32) NOT NULL");
        script.Should().Contain("[ClaimToken] uniqueidentifier NULL");
        script.Should().Contain("[ClaimExpiresAt] datetimeoffset NULL");
        script.Should().Contain("[Version] rowversion NOT NULL");
    }

    private static SignalForgeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>()
            .UseSqlServer("Server=signalforge-test.invalid;Database=SignalForgeTest;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        return new SignalForgeDbContext(options);
    }
}
