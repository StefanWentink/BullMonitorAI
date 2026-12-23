namespace SignalForge.Application.Reference;

public enum SecurityTickerResolutionStatus
{
    NotFound,
    Resolved,
    NeedsReview,
    Ambiguous
}

public sealed record SecurityTickerResolution(
    SecurityTickerResolutionStatus Status,
    Guid? SecurityId,
    IReadOnlyList<SecurityTickerEvidence> Candidates);

public interface ISecurityTickerResolver
{
    /// <summary>Resolves only against supplied evidence; callers must establish its completeness and historical availability.</summary>
    SecurityTickerResolution Resolve(string exchange, string ticker, DateOnly effectiveDate, IEnumerable<SecurityTickerEvidence> evidence);
}

public sealed class SecurityTickerResolver : ISecurityTickerResolver
{
    public SecurityTickerResolution Resolve(
        string exchange,
        string ticker,
        DateOnly effectiveDate,
        IEnumerable<SecurityTickerEvidence> evidence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exchange);
        ArgumentException.ThrowIfNullOrWhiteSpace(ticker);
        ArgumentNullException.ThrowIfNull(evidence);

        var candidates = evidence.Where(item =>
            string.Equals(item.Exchange, exchange, StringComparison.Ordinal) &&
            string.Equals(item.Ticker, ticker, StringComparison.Ordinal) &&
            (item.EffectiveFrom is null || item.EffectiveFrom <= effectiveDate) &&
            (item.EffectiveThrough is null || item.EffectiveThrough >= effectiveDate)).ToArray();

        if (candidates.Length == 0)
        {
            return new SecurityTickerResolution(SecurityTickerResolutionStatus.NotFound, null, candidates);
        }

        if (candidates.Select(item => item.SecurityId).Distinct().Skip(1).Any())
        {
            return new SecurityTickerResolution(SecurityTickerResolutionStatus.Ambiguous, null, candidates);
        }

        if (candidates.Any(item => item.EffectiveFrom is null || item.EffectiveThrough is null || item.ReviewStatus != IdentityReviewStatus.Confirmed))
        {
            return new SecurityTickerResolution(SecurityTickerResolutionStatus.NeedsReview, null, candidates);
        }

        return new SecurityTickerResolution(SecurityTickerResolutionStatus.Resolved, candidates[0].SecurityId, candidates);
    }
}
