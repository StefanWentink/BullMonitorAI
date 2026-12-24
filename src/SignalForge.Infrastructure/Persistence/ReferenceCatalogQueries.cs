using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Reference;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class ReferenceCatalogQueries(IDbContextFactory<SignalForgeDbContext> ContextFactory) : IReferenceCatalogQueries
{
    private const int PageSize = 50;

    public async Task<ReferenceCatalogPage> ListAsync(Guid? securityId, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.Securities.AsNoTracking();
        if (securityId is not null)
        {
            query = query.Where(security => security.Id == securityId);
        }
        var securities = await query.OrderBy(security => security.Id).Take(PageSize + 1).ToListAsync(cancellationToken);
        var hasMore = securities.Count > PageSize;
        var selected = securities.Take(PageSize).ToArray();
        var securityIds = selected.Select(security => security.Id).ToArray();
        var listings = await context.SecurityListingEvidence.AsNoTracking()
            .Where(item => securityIds.Contains(item.SecurityId))
            .OrderBy(item => item.Exchange).ThenBy(item => item.Ticker).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var issuerLinks = await context.SecurityIssuerEvidence.AsNoTracking().Include(item => item.Issuer)
            .Where(item => securityIds.Contains(item.SecurityId)).OrderBy(item => item.Id).ToListAsync(cancellationToken);
        var issuerIds = issuerLinks.Select(item => item.IssuerId).Distinct().ToArray();
        var classifications = await context.IssuerClassificationEvidence.AsNoTracking()
            .Include(item => item.ClassificationNode).ThenInclude(node => node.Scheme)
            .Include(item => item.ClassificationNode).ThenInclude(node => node.Parent)
            .Where(item => issuerIds.Contains(item.IssuerId)).OrderBy(item => item.Id).ToListAsync(cancellationToken);

        var result = selected.Select(security => new ReferenceSecurityView(
            security.Id,
            security.SecurityType,
            listings.Where(item => item.SecurityId == security.Id).Select(ToListing).ToArray(),
            issuerLinks.Where(item => item.SecurityId == security.Id)
                .Select(link => ToIssuer(link, classifications)).ToArray())).ToArray();
        return new ReferenceCatalogPage(result, hasMore);
    }

    private static ReferenceListingView ToListing(SecurityListingEvidenceRecord item) =>
        new(item.Exchange, item.Ticker, item.SourceKey, item.ObservedAt, item.EffectiveFrom, item.EffectiveThrough, item.ReviewStatus);

    private static ReferenceIssuerView ToIssuer(SecurityIssuerEvidenceRecord item, IReadOnlyList<IssuerClassificationEvidenceRecord> classifications) =>
        new(item.IssuerId, item.Issuer.DisplayName, item.SourceKey, item.ObservedAt, item.EffectiveFrom, item.EffectiveThrough,
            item.ReviewStatus, classifications.Where(classification => classification.IssuerId == item.IssuerId).Select(ToClassification).ToArray());

    private static ReferenceClassificationView ToClassification(IssuerClassificationEvidenceRecord item) =>
        new(item.ClassificationNode.Scheme.Name, item.ClassificationNode.Scheme.Version, item.ClassificationNode.Code,
            item.ClassificationNode.Name, item.ClassificationNode.Parent?.Name, item.SourceKey, item.ObservedAt,
            item.EffectiveFrom, item.EffectiveThrough, item.ReviewStatus);
}
