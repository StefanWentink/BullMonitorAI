using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class SignalForgeDbContextTests
{
    [Fact]
    public void Model_FinraVolumes_UseSixDecimalPlacesAndFileForeignKey()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(FinraVolumeRecord))!;

        foreach (var name in new[] { nameof(FinraVolumeRecord.ShortVolume), nameof(FinraVolumeRecord.ShortExemptVolume), nameof(FinraVolumeRecord.TotalVolume) })
        {
            var property = entity.FindProperty(name)!;
            property.GetPrecision().Should().Be(28);
            property.GetScale().Should().Be(6);
        }

        entity.GetForeignKeys().Should().ContainSingle(key => key.PrincipalEntityType.ClrType == typeof(FinraFileRecord));
    }

    [Fact]
    public void Model_FinraFiles_CarryNoOwnProvenanceAndReferenceUniqueRetrieval()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(FinraFileRecord))!;

        entity.FindProperty("SourceUri").Should().BeNull();
        entity.FindProperty("RetrievedAt").Should().BeNull();
        entity.GetIndexes().Should().Contain(index => index.IsUnique && index.Properties.Single().Name == nameof(FinraFileRecord.RetrievalId));
    }

    [Fact]
    public void Model_Retrievals_ReferenceSourceRegistryAndJob()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(RetrievalRecord))!;

        entity.GetForeignKeys().Select(key => key.PrincipalEntityType.ClrType)
            .Should().BeEquivalentTo([typeof(DataSourceRecord), typeof(SyncJobRecord)]);
    }

    [Fact]
    public void Model_FinraSource_IsSeededInRegistry()
    {
        using var context = CreateContext();
        var script = context.Database.GenerateCreateScript();

        script.Should().Contain("INSERT INTO [DataSources]");
        script.Should().Contain("finra-daily-short-sale-volume");
    }

    [Fact]
    public void Model_JobVersion_IsConcurrencyTokenGeneratedOnAddOrUpdate()
    {
        using var context = CreateContext();
        var property = context.Model.FindEntityType(typeof(SyncJobRecord))!.FindProperty(nameof(SyncJobRecord.Version))!;

        property.IsConcurrencyToken.Should().BeTrue();
        property.ValueGenerated.Should().Be(ValueGenerated.OnAddOrUpdate);
    }

    [Fact]
    public void GenerateCreateScript_UsesSeparateTablesAndExpectedSqlTypes()
    {
        using var context = CreateContext();

        var script = context.Database.GenerateCreateScript();

        script.Should().Contain("CREATE TABLE [SyncJobs]");
        script.Should().Contain("CREATE TABLE [DataSources]");
        script.Should().Contain("CREATE TABLE [Retrievals]");
        script.Should().Contain("CREATE TABLE [FinraFiles]");
        script.Should().Contain("binary(32)");
        script.Should().Contain("CREATE TABLE [FinraVolumes]");
        script.Should().Contain("decimal(28,6)");
        script.Should().Contain("rowversion");
    }

    private static SignalForgeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>()
            .UseSqlServer("Server=signalforge-test.invalid;Database=SignalForgeTest;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        return new SignalForgeDbContext(options);
    }
}
