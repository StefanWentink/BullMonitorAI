namespace SignalForge.Application.Reference;

public sealed record ReferenceListingView(string Exchange, string Ticker, string Source, DateTimeOffset ObservedAt, DateOnly? EffectiveFrom, DateOnly? EffectiveThrough, IdentityReviewStatus ReviewStatus);

public sealed record ReferenceClassificationView(string Scheme, string Version, string Code, string Name, string? ParentName, string Source, DateTimeOffset ObservedAt, DateOnly? EffectiveFrom, DateOnly? EffectiveThrough, IdentityReviewStatus ReviewStatus);

public sealed record ReferenceIssuerView(Guid Id, string Name, string Source, DateTimeOffset ObservedAt, DateOnly? EffectiveFrom, DateOnly? EffectiveThrough, IdentityReviewStatus ReviewStatus, IReadOnlyList<ReferenceClassificationView> Classifications);

public sealed record ReferenceSecurityView(Guid Id, string SecurityType, IReadOnlyList<ReferenceListingView> Listings, IReadOnlyList<ReferenceIssuerView> Issuers);

public sealed record ReferenceCatalogPage(IReadOnlyList<ReferenceSecurityView> Securities, bool HasMore);

public interface IReferenceCatalogQueries
{
    Task<ReferenceCatalogPage> ListAsync(Guid? securityId, CancellationToken cancellationToken);
}
