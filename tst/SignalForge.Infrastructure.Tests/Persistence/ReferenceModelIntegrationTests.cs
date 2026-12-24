using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SignalForge.Application.Reference;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Persistence.Configurations;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class ReferenceModelIntegrationTests
{
    [SkippableFact]
    [Trait("Category", "Integration")]
    public async Task ReferenceTables_TwoShareClassesAndClassification_RoundTripWithinRolledBackTransaction()
    {
        var connectionString = Environment.GetEnvironmentVariable("SIGNALFORGE_TEST_CONNECTION_STRING") ?? string.Empty;
        Skip.If(string.IsNullOrWhiteSpace(connectionString), "Set SIGNALFORGE_TEST_CONNECTION_STRING to an explicitly authorized SignalForge test database.");
        SignalForgeDatabaseTarget.Validate(connectionString);
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new SignalForgeDbContext(options);
        await using var transaction = await context.Database.BeginTransactionAsync();
        var fixture = await AddFixtureAsync(context);
        context.ChangeTracker.Clear();

        await AssertFixtureAsync(context, fixture);
        await AssertCatalogAsync(context, transaction, fixture);
        await transaction.RollbackAsync();
        (await context.Issuers.AsNoTracking().AnyAsync(item => item.Id == fixture.IssuerId)).Should().BeFalse();
    }

    private static async Task<ReferenceFixture> AddFixtureAsync(SignalForgeDbContext context)
    {
        var issuerId = Guid.NewGuid();
        var firstSecurityId = Guid.NewGuid();
        var secondSecurityId = Guid.NewGuid();
        var schemeId = Guid.NewGuid();
        var sectorId = Guid.NewGuid();
        var industryId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var source = DataSourceConfiguration.FinraDailyShortSaleVolumeKey;

        context.Issuers.Add(new IssuerRecord { Id = issuerId, DisplayName = "Synthetic issuer" });
        context.Securities.AddRange(
            new SecurityRecord { Id = firstSecurityId, SecurityType = "Synthetic share class A" },
            new SecurityRecord { Id = secondSecurityId, SecurityType = "Synthetic share class B" });
        context.ClassificationSchemes.Add(new ClassificationSchemeRecord { Id = schemeId, Name = $"Synthetic {schemeId:N}", Version = "test", SourceKey = source });
        await context.SaveChangesAsync();

        context.ClassificationNodes.Add(new ClassificationNodeRecord { Id = sectorId, SchemeId = schemeId, Code = "test-sector", Name = "Synthetic sector" });
        await context.SaveChangesAsync();
        context.ClassificationNodes.Add(new ClassificationNodeRecord { Id = industryId, SchemeId = schemeId, ParentId = sectorId, Code = "test-industry", Name = "Synthetic industry" });
        context.SecurityIssuerEvidence.AddRange(
            new SecurityIssuerEvidenceRecord { Id = Guid.NewGuid(), IssuerId = issuerId, SecurityId = firstSecurityId, SourceKey = source, ObservedAt = now, ReviewStatus = IdentityReviewStatus.NeedsReview },
            new SecurityIssuerEvidenceRecord { Id = Guid.NewGuid(), IssuerId = issuerId, SecurityId = secondSecurityId, SourceKey = source, ObservedAt = now, ReviewStatus = IdentityReviewStatus.NeedsReview });
        context.SecurityListingEvidence.Add(new SecurityListingEvidenceRecord { Id = Guid.NewGuid(), SecurityId = firstSecurityId, Exchange = "TEST", Ticker = "TEST.A", SourceKey = source, ObservedAt = now, ReviewStatus = IdentityReviewStatus.NeedsReview });
        context.IssuerClassificationEvidence.Add(new IssuerClassificationEvidenceRecord { Id = Guid.NewGuid(), IssuerId = issuerId, ClassificationNodeId = industryId, SourceKey = source, ObservedAt = now, ReviewStatus = IdentityReviewStatus.NeedsReview });
        await context.SaveChangesAsync();
        return new ReferenceFixture(issuerId, firstSecurityId, secondSecurityId, sectorId, industryId);
    }

    private static async Task AssertFixtureAsync(SignalForgeDbContext context, ReferenceFixture fixture)
    {
        var links = await context.SecurityIssuerEvidence.AsNoTracking().Where(item => item.IssuerId == fixture.IssuerId).ToListAsync();
        var listing = await context.SecurityListingEvidence.AsNoTracking().SingleAsync(item => item.SecurityId == fixture.FirstSecurityId);
        var industry = await context.ClassificationNodes.AsNoTracking().SingleAsync(item => item.Id == fixture.IndustryId);
        var assignment = await context.IssuerClassificationEvidence.AsNoTracking().SingleAsync(item => item.IssuerId == fixture.IssuerId);

        links.Select(item => item.SecurityId).Should().BeEquivalentTo([fixture.FirstSecurityId, fixture.SecondSecurityId]);
        listing.Ticker.Should().Be("TEST.A");
        listing.EffectiveFrom.Should().BeNull();
        listing.EffectiveThrough.Should().BeNull();
        listing.ReviewStatus.Should().Be(IdentityReviewStatus.NeedsReview);
        industry.ParentId.Should().Be(fixture.SectorId);
        assignment.ClassificationNodeId.Should().Be(fixture.IndustryId);
    }

    private static async Task AssertCatalogAsync(SignalForgeDbContext context, IDbContextTransaction transaction, ReferenceFixture fixture)
    {
        var factory = new TransactionContextFactory(context.Database.GetDbConnection(), transaction.GetDbTransaction());
        var queries = new ReferenceCatalogQueries(factory);
        var page = await queries.ListAsync(fixture.FirstSecurityId, CancellationToken.None);

        page.HasMore.Should().BeFalse();
        var security = page.Securities.Should().ContainSingle().Which;
        security.Id.Should().Be(fixture.FirstSecurityId);
        security.Listings.Should().ContainSingle().Which.Ticker.Should().Be("TEST.A");
        var issuer = security.Issuers.Should().ContainSingle().Which;
        issuer.Name.Should().Be("Synthetic issuer");
        issuer.ReviewStatus.Should().Be(IdentityReviewStatus.NeedsReview);
        var classification = issuer.Classifications.Should().ContainSingle().Which;
        classification.Name.Should().Be("Synthetic industry");
        classification.ParentName.Should().Be("Synthetic sector");
        classification.EffectiveFrom.Should().BeNull();
    }

    private sealed class TransactionContextFactory(DbConnection Connection, DbTransaction Transaction) : IDbContextFactory<SignalForgeDbContext>
    {
        public SignalForgeDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<SignalForgeDbContext>().UseSqlServer(Connection).Options;
            var context = new SignalForgeDbContext(options);
            context.Database.UseTransaction(Transaction);
            return context;
        }
    }

    private sealed record ReferenceFixture(Guid IssuerId, Guid FirstSecurityId, Guid SecondSecurityId, Guid SectorId, Guid IndustryId);
}
