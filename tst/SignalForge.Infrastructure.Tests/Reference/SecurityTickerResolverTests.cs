using FluentAssertions;
using SignalForge.Application.Reference;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Reference;

public sealed class SecurityTickerResolverTests
{
    private static readonly Guid FirstSecurity = Guid.Parse("2fa432f1-9e04-4fe2-9dc8-7619cae22a33");
    private static readonly Guid SecondSecurity = Guid.Parse("5c2cf9a0-c073-4108-89e3-7b6f9259126e");
    private static readonly DateOnly FirstDay = new(2020, 1, 1);
    private static readonly DateOnly LastDay = new(2020, 12, 31);
    private readonly SecurityTickerResolver _resolver = new();

    [Theory]
    [InlineData(2020, 1, 1)]
    [InlineData(2020, 12, 31)]
    public void Resolve_ConfirmedBoundedEvidence_IncludesBothEndpoints(int year, int month, int day)
    {
        var item = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);

        var result = _resolver.Resolve("XNYS", "OLD", new DateOnly(year, month, day), [item]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Resolved);
        result.SecurityId.Should().Be(FirstSecurity);
        result.Candidates.Should().Equal(item);
    }

    [Fact]
    public void Resolve_ReusedTicker_ResolvesOnlySecurityValidOnRequestedDate()
    {
        var old = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var reused = Evidence(SecondSecurity, "OLD", new DateOnly(2021, 1, 1), new DateOnly(2021, 12, 31));

        var result = _resolver.Resolve("XNYS", "OLD", new DateOnly(2021, 3, 1), [old, reused]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Resolved);
        result.SecurityId.Should().Be(SecondSecurity);
        result.Candidates.Should().Equal(reused);
    }

    [Fact]
    public void Resolve_RenamedSecurity_DoesNotMatchOldTickerOutsideEffectivePeriod()
    {
        var old = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var renamed = Evidence(FirstSecurity, "NEW", new DateOnly(2021, 1, 1), new DateOnly(2021, 12, 31));

        var result = _resolver.Resolve("XNYS", "OLD", new DateOnly(2021, 3, 1), [old, renamed]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.NotFound);
        result.SecurityId.Should().BeNull();
        result.Candidates.Should().BeEmpty();
    }

    [Fact]
    public void Resolve_ConflictingEvidence_DoesNotChooseSecurity()
    {
        var first = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var second = Evidence(SecondSecurity, "OLD", FirstDay, LastDay);

        var result = _resolver.Resolve("XNYS", "OLD", FirstDay, [first, second]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Ambiguous);
        result.SecurityId.Should().BeNull();
        result.Candidates.Should().Equal(first, second);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Resolve_UnknownEffectiveBoundary_RequiresReview(bool unknownStart, bool unknownEnd)
    {
        var item = Evidence(FirstSecurity, "OLD", unknownStart ? null : FirstDay, unknownEnd ? null : LastDay);

        var result = _resolver.Resolve("XNYS", "OLD", new DateOnly(2020, 6, 1), [item]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.NeedsReview);
        result.SecurityId.Should().BeNull();
        result.Candidates.Should().Equal(item);
    }

    [Fact]
    public void Resolve_UnreviewedPossibleCompetitor_DoesNotResolveConfirmedMatch()
    {
        var confirmed = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var possible = Evidence(SecondSecurity, "OLD", null, LastDay, IdentityReviewStatus.NeedsReview);

        var result = _resolver.Resolve("XNYS", "OLD", FirstDay, [confirmed, possible]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Ambiguous);
        result.SecurityId.Should().BeNull();
        result.Candidates.Should().Equal(confirmed, possible);
    }

    [Fact]
    public void Resolve_UnreviewedEvidence_RequiresReview()
    {
        var item = Evidence(FirstSecurity, "OLD", FirstDay, LastDay, IdentityReviewStatus.NeedsReview);

        var result = _resolver.Resolve("XNYS", "OLD", FirstDay, [item]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.NeedsReview);
        result.SecurityId.Should().BeNull();
    }

    [Fact]
    public void Resolve_WrongExchangeOrTicker_DoesNotMatch()
    {
        var item = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);

        var exchange = _resolver.Resolve("XNAS", "OLD", FirstDay, [item]);
        var symbol = _resolver.Resolve("XNYS", "old", FirstDay, [item]);

        exchange.Status.Should().Be(SecurityTickerResolutionStatus.NotFound);
        symbol.Status.Should().Be(SecurityTickerResolutionStatus.NotFound);
    }

    [Fact]
    public void Resolve_ConfirmingSourcesForSameSecurity_RetainsBothEvidenceItems()
    {
        var first = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var second = new SecurityTickerEvidence(FirstSecurity, "XNYS", "OLD", "another-source", FirstDay, LastDay, IdentityReviewStatus.Confirmed);

        var result = _resolver.Resolve("XNYS", "OLD", FirstDay, [first, second]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Resolved);
        result.SecurityId.Should().Be(FirstSecurity);
        result.Candidates.Should().Equal(first, second);
    }

    [Fact]
    public void Resolve_PotentialMappingOutsideKnownBoundary_DoesNotBlockResolution()
    {
        var confirmed = Evidence(FirstSecurity, "OLD", FirstDay, LastDay);
        var future = Evidence(SecondSecurity, "OLD", new DateOnly(2021, 1, 1), null, IdentityReviewStatus.NeedsReview);

        var result = _resolver.Resolve("XNYS", "OLD", LastDay, [confirmed, future]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Resolved);
        result.SecurityId.Should().Be(FirstSecurity);
        result.Candidates.Should().Equal(confirmed);
    }

    [Fact]
    public void Resolve_DifferentShareClassTickers_KeepSeparateSecurityIds()
    {
        var first = Evidence(FirstSecurity, "CLASS.A", FirstDay, LastDay);
        var second = Evidence(SecondSecurity, "CLASS.B", FirstDay, LastDay);

        var result = _resolver.Resolve("XNYS", "CLASS.B", FirstDay, [first, second]);

        result.Status.Should().Be(SecurityTickerResolutionStatus.Resolved);
        result.SecurityId.Should().Be(SecondSecurity);
        result.Candidates.Should().Equal(second);
    }

    [Fact]
    public void Evidence_ReversedInterval_Throws()
    {
        var action = () => Evidence(FirstSecurity, "OLD", LastDay, FirstDay);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Evidence_EmptySecurityId_Throws()
    {
        var action = () => Evidence(Guid.Empty, "OLD", FirstDay, LastDay);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Evidence_InvalidReviewStatus_Throws()
    {
        var action = () => Evidence(FirstSecurity, "OLD", FirstDay, LastDay, (IdentityReviewStatus)100);

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static SecurityTickerEvidence Evidence(
        Guid securityId,
        string ticker,
        DateOnly? from,
        DateOnly? through,
        IdentityReviewStatus reviewStatus = IdentityReviewStatus.Confirmed) =>
        new(securityId, "XNYS", ticker, "test-source", from, through, reviewStatus);
}
