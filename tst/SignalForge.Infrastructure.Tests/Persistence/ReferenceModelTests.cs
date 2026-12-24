using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class ReferenceModelTests
{
    [Fact]
    public void Model_ReferenceEvidence_PreservesUnknownDatesAndSourceRelationships()
    {
        using var context = CreateContext();
        var types = new[]
        {
            typeof(SecurityListingEvidenceRecord), typeof(SecurityIssuerEvidenceRecord),
            typeof(ReferenceIdentifierEvidenceRecord), typeof(IssuerClassificationEvidenceRecord)
        };

        foreach (var type in types)
        {
            var entity = context.Model.FindEntityType(type) ?? throw new InvalidOperationException($"Missing {type.Name} mapping.");
            entity.FindProperty("EffectiveFrom")?.IsNullable.Should().BeTrue();
            entity.FindProperty("EffectiveThrough")?.IsNullable.Should().BeTrue();
            entity.FindProperty("ObservedAt")?.IsNullable.Should().BeFalse();
            entity.GetForeignKeys().Should().Contain(key => key.PrincipalEntityType.ClrType == typeof(DataSourceRecord));
        }
    }

    [Fact]
    public void Model_ClassificationParentMustBelongToSameScheme()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(ClassificationNodeRecord)) ?? throw new InvalidOperationException("Missing classification mapping.");

        var parent = entity.GetForeignKeys().Single(key => key.PrincipalEntityType.ClrType == typeof(ClassificationNodeRecord));
        parent.Properties.Select(property => property.Name).Should().Equal("SchemeId", "ParentId");
        parent.PrincipalKey.Properties.Select(property => property.Name).Should().Equal("SchemeId", "Id");
    }

    [Fact]
    public void GenerateCreateScript_ReferenceModelUsesDistinctTablesAndProtectsEvidenceBoundaries()
    {
        using var context = CreateContext();

        var sql = context.Database.GenerateCreateScript();

        foreach (var table in new[] { "Issuers", "Securities", "SecurityIssuerEvidence", "SecurityListingEvidence", "ReferenceIdentifierEvidence", "ClassificationSchemes", "ClassificationNodes", "IssuerClassificationEvidence" })
        {
            sql.Should().Contain($"CREATE TABLE [{table}]");
        }
        sql.Should().Contain("CK_ReferenceIdentifierEvidence_Target");
        sql.Should().Contain("CK_SecurityListingEvidence_Dates");
        sql.Should().Contain("Latin1_General_100_BIN2");
    }

    private static SignalForgeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>()
            .UseSqlServer("Server=signalforge-test.invalid;Database=SignalForgeTest;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        return new SignalForgeDbContext(options);
    }
}
