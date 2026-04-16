using System.Text.Json;
using BullMonitor.Mine.Finra.Dtos;
using BullMonitor.Mine.Finra.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.Finra.Tests.Dtos;

/// <summary>
/// Verifies that <see cref="FinraShortInterestRecordDto"/> is correctly deserialised from the
/// live FINRA <c>consolidatedShortInterest</c> JSON shape, including:
/// <list type="bullet">
///   <item>Integer <c>accountingYearMonthNumber</c> (NOT a quoted string).</item>
///   <item>Nullable fields present in the response but not mapped in the DTO are silently ignored.</item>
///   <item>The downstream <see cref="FinraShortInterestExtensions.ToDomainModel"/> mapping
///       produces a well-formed domain object from the deserialised DTO.</item>
/// </list>
/// </summary>
public sealed class FinraShortInterestRecordDtoSerializationTests
{
    // Exact JSON slice from a live FINRA API response (two records for symbol "A").
    // accountingYearMonthNumber is a bare integer — this was the root cause of a
    // prior JsonException when the DTO declared it as string?.
    private const string Json = """
        [
            {
                "stockSplitFlag": null,
                "previousShortPositionQuantity": 4778684,
                "averageDailyVolumeQuantity": 2228753,
                "issueName": "Agilent Technologies Inc.",
                "currentShortPositionQuantity": 4547639,
                "changePreviousNumber": -231045,
                "accountingYearMonthNumber": 20260331,
                "settlementDate": "2026-03-31",
                "marketClassCode": "NYSE",
                "symbolCode": "A",
                "daysToCoverQuantity": 2.04,
                "issuerServicesGroupExchangeCode": "A",
                "revisionFlag": null,
                "changePercent": -4.83
            },
            {
                "stockSplitFlag": null,
                "previousShortPositionQuantity": 4555365,
                "averageDailyVolumeQuantity": 2524906,
                "issueName": "Agilent Technologies Inc.",
                "currentShortPositionQuantity": 4778684,
                "changePreviousNumber": 223319,
                "accountingYearMonthNumber": 20260313,
                "settlementDate": "2026-03-13",
                "marketClassCode": "NYSE",
                "symbolCode": "A",
                "daysToCoverQuantity": 1.89,
                "issuerServicesGroupExchangeCode": "A",
                "revisionFlag": null,
                "changePercent": 4.9
            }
        ]
        """;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // ── Deserialization ───────────────────────────────────────────────────────

    [Fact]
    public void Deserialize_TwoRecords_CountIsTwo()
    {
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions);

        dtos.Should().NotBeNull();
        dtos!.Count.Should().Be(2);
    }

    [Fact]
    public void Deserialize_FirstRecord_AllMappedFieldsAreCorrect()
    {
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions)!;
        var first = dtos[0];

        first.SymbolCode.Should().Be("A");
        first.IssueName.Should().Be("Agilent Technologies Inc.");
        first.SettlementDate.Should().Be("2026-03-31");
        first.AccountingYearMonthNumber.Should().Be(20260331);       // integer in JSON — key regression guard
        first.CurrentShortPositionQuantity.Should().Be(4_547_639L);
        first.PreviousShortPositionQuantity.Should().Be(4_778_684L);
        first.AverageDailyVolumeQuantity.Should().Be(2_228_753L);
        first.DaysToCoverQuantity.Should().Be(2.04m);
        first.ChangePercent.Should().Be(-4.83m);
        first.MarketClassCode.Should().Be("NYSE");
    }

    [Fact]
    public void Deserialize_SecondRecord_AllMappedFieldsAreCorrect()
    {
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions)!;
        var second = dtos[1];

        second.SymbolCode.Should().Be("A");
        second.IssueName.Should().Be("Agilent Technologies Inc.");
        second.SettlementDate.Should().Be("2026-03-13");
        second.AccountingYearMonthNumber.Should().Be(20260313);
        second.CurrentShortPositionQuantity.Should().Be(4_778_684L);
        second.PreviousShortPositionQuantity.Should().Be(4_555_365L);
        second.AverageDailyVolumeQuantity.Should().Be(2_524_906L);
        second.DaysToCoverQuantity.Should().Be(1.89m);
        second.ChangePercent.Should().Be(4.9m);
        second.MarketClassCode.Should().Be("NYSE");
    }

    [Fact]
    public void Deserialize_UnmappedFields_DoNotThrow()
    {
        // stockSplitFlag, changePreviousNumber, issuerServicesGroupExchangeCode, revisionFlag
        // are present in the JSON but not mapped in the DTO — they must be silently ignored.
        var act = () => JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions);

        act.Should().NotThrow();
    }

    // ── Domain model mapping ──────────────────────────────────────────────────

    [Fact]
    public void ToDomainModel_FirstRecord_ProducesCorrectDomainObject()
    {
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions)!;
        var domain = dtos[0].ToDomainModel();

        domain.Should().NotBeNull();
        domain!.Symbol.Should().Be("A");
        domain.SettlementDate.Should().Be(new DateOnly(2026, 3, 31));
        domain.CurrentShortPositionQuantity.Should().Be(4_547_639L);
        domain.PreviousShortPositionQuantity.Should().Be(4_778_684L);
        domain.AverageDailyVolumeQuantity.Should().Be(2_228_753L);
        domain.DaysToCoverQuantity.Should().Be(2.04m);
        domain.ChangePercent.Should().Be(-4.83m);
        domain.MarketClassCode.Should().Be("NYSE");
    }

    [Fact]
    public void ToDomainModel_SecondRecord_ProducesCorrectDomainObject()
    {
        var dtos = JsonSerializer.Deserialize<IReadOnlyList<FinraShortInterestRecordDto>>(Json, JsonOptions)!;
        var domain = dtos[1].ToDomainModel();

        domain.Should().NotBeNull();
        domain!.Symbol.Should().Be("A");
        domain.SettlementDate.Should().Be(new DateOnly(2026, 3, 13));
        domain.CurrentShortPositionQuantity.Should().Be(4_778_684L);
        domain.PreviousShortPositionQuantity.Should().Be(4_555_365L);
        domain.AverageDailyVolumeQuantity.Should().Be(2_524_906L);
        domain.DaysToCoverQuantity.Should().Be(1.89m);
        domain.ChangePercent.Should().Be(4.9m);
        domain.MarketClassCode.Should().Be("NYSE");
    }
}
