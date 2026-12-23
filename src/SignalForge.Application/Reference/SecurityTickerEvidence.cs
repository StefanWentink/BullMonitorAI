namespace SignalForge.Application.Reference;

public enum IdentityReviewStatus
{
    NeedsReview,
    Confirmed
}

/// <summary>Effective dates are inclusive; a null boundary is unknown, not open-ended.</summary>
public sealed record SecurityTickerEvidence
{
    public SecurityTickerEvidence(
        Guid securityId,
        string exchange,
        string ticker,
        string source,
        DateOnly? effectiveFrom,
        DateOnly? effectiveThrough,
        IdentityReviewStatus reviewStatus)
    {
        if (securityId == Guid.Empty)
        {
            throw new ArgumentException("A security identifier is required.", nameof(securityId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(exchange);
        ArgumentException.ThrowIfNullOrWhiteSpace(ticker);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        if (effectiveFrom > effectiveThrough)
        {
            throw new ArgumentException("The effective start must not be after the effective end.", nameof(effectiveThrough));
        }

        if (!Enum.IsDefined(reviewStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(reviewStatus));
        }

        SecurityId = securityId;
        Exchange = exchange;
        Ticker = ticker;
        Source = source;
        EffectiveFrom = effectiveFrom;
        EffectiveThrough = effectiveThrough;
        ReviewStatus = reviewStatus;
    }

    public Guid SecurityId { get; }
    public string Exchange { get; }
    public string Ticker { get; }
    public string Source { get; }
    public DateOnly? EffectiveFrom { get; }
    public DateOnly? EffectiveThrough { get; }
    public IdentityReviewStatus ReviewStatus { get; }
}
