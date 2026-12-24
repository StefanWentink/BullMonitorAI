using SignalForge.Application.Reference;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class IssuerRecord
{
    public Guid Id { get; set; }
    public required string DisplayName { get; set; }
}

internal sealed class SecurityRecord
{
    public Guid Id { get; set; }
    public required string SecurityType { get; set; }
}

internal sealed class SecurityIssuerEvidenceRecord
{
    public Guid Id { get; set; }
    public Guid IssuerId { get; set; }
    public Guid SecurityId { get; set; }
    public required string SourceKey { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }
    public IdentityReviewStatus ReviewStatus { get; set; }
    public IssuerRecord Issuer { get; set; } = null!;
    public SecurityRecord Security { get; set; } = null!;
    public DataSourceRecord Source { get; set; } = null!;
}

internal sealed class SecurityListingEvidenceRecord
{
    public Guid Id { get; set; }
    public Guid SecurityId { get; set; }
    public required string Exchange { get; set; }
    public required string Ticker { get; set; }
    public required string SourceKey { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }
    public IdentityReviewStatus ReviewStatus { get; set; }
    public SecurityRecord Security { get; set; } = null!;
    public DataSourceRecord Source { get; set; } = null!;
}

internal sealed class ReferenceIdentifierEvidenceRecord
{
    public Guid Id { get; set; }
    public Guid? IssuerId { get; set; }
    public Guid? SecurityId { get; set; }
    public required string IdentifierType { get; set; }
    public required string Value { get; set; }
    public required string SourceKey { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }
    public IdentityReviewStatus ReviewStatus { get; set; }
    public IssuerRecord? Issuer { get; set; }
    public SecurityRecord? Security { get; set; }
    public DataSourceRecord Source { get; set; } = null!;
}

internal sealed class ClassificationSchemeRecord
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Version { get; set; }
    public required string SourceKey { get; set; }
    public DataSourceRecord Source { get; set; } = null!;
}

internal sealed class ClassificationNodeRecord
{
    public Guid Id { get; set; }
    public Guid SchemeId { get; set; }
    public Guid? ParentId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public ClassificationSchemeRecord Scheme { get; set; } = null!;
    public ClassificationNodeRecord? Parent { get; set; }
}

internal sealed class IssuerClassificationEvidenceRecord
{
    public Guid Id { get; set; }
    public Guid IssuerId { get; set; }
    public Guid ClassificationNodeId { get; set; }
    public required string SourceKey { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveThrough { get; set; }
    public IdentityReviewStatus ReviewStatus { get; set; }
    public IssuerRecord Issuer { get; set; } = null!;
    public ClassificationNodeRecord ClassificationNode { get; set; } = null!;
    public DataSourceRecord Source { get; set; } = null!;
}
