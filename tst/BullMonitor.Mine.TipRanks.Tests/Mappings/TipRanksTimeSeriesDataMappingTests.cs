using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Mine.TipRanks.Tests.Mappings;

/// <summary>
/// Unit tests for the five new time-series mapping extensions:
/// <see cref="TipRanksEarningsCalendarExtensions"/>,
/// <see cref="TipRanksHedgeFundExtensions"/>,
/// <see cref="TipRanksDividendExtensions"/>,
/// <see cref="TipRanksOptionsActivityExtensions"/>,
/// <see cref="TipRanksTechnicalExtensions"/> (RSI/MACD/Bollinger + MergeExtended).
/// </summary>
public sealed class TipRanksTimeSeriesDataMappingTests
{
    private const string Symbol = "NVDA";

    // ── ToEarningsCalendar ────────────────────────────────────────────────────

    [Fact]
    public void ToEarningsCalendar_MapsAllFields()
    {
        var entries = new List<TipRanksEarningsCalendarEntryDto>
        {
            new()
            {
                FiscalYear    = 2025,
                FiscalPeriod  = 1,
                Date          = "2025-02-25",
                EpsEstimate   = 0.83,
                ReportedEps   = 0.89,
                RevenueEstimate = 32_500_000_000.0,
                Revenue         = new TipRanksEarningsRevenueDto { TotalRevenue = 35_082_000_000.0 },
            },
        };

        var result = entries.ToEarningsCalendar(Symbol);

        result.Should().ContainSingle();
        var r = result[0];
        r.Symbol.Should().Be(Symbol);
        r.FiscalYear.Should().Be(2025);
        r.FiscalQuarter.Should().Be(1);
        r.ReportedDate.Should().Be(new DateOnly(2025, 2, 25));
        r.EpsEstimate.Should().Be(0.83);
        r.EpsActual.Should().Be(0.89);
        r.RevenueEstimate.Should().Be(32_500_000_000.0);
        r.RevenueActual.Should().Be(35_082_000_000.0);
    }

    [Fact]
    public void ToEarningsCalendar_SkipsEntriesWithNullFiscalYearOrPeriod()
    {
        var entries = new List<TipRanksEarningsCalendarEntryDto>
        {
            new() { FiscalYear = null, FiscalPeriod = 1 },
            new() { FiscalYear = 2025, FiscalPeriod = null },
            new() { FiscalYear = 2025, FiscalPeriod = 2 },
        };

        entries.ToEarningsCalendar(Symbol).Should().ContainSingle();
    }

    [Fact]
    public void ToEarningsCalendar_NullOrEmptyList_ReturnsEmpty()
    {
        ((List<TipRanksEarningsCalendarEntryDto>?)null).ToEarningsCalendar(Symbol).Should().BeEmpty();
        new List<TipRanksEarningsCalendarEntryDto>().ToEarningsCalendar(Symbol).Should().BeEmpty();
    }

    [Fact]
    public void ToEarningsCalendar_UnparsableReportedDate_ReturnsNullDate()
    {
        var entries = new List<TipRanksEarningsCalendarEntryDto>
        {
            new() { FiscalYear = 2025, FiscalPeriod = 3, Date = "not-a-date" },
        };

        var result = entries.ToEarningsCalendar(Symbol);

        result.Should().ContainSingle();
        result[0].ReportedDate.Should().BeNull();
    }

    // ── ToHedgeFundActivity ───────────────────────────────────────────────────

    [Fact]
    public void ToHedgeFundActivity_MapsAllFields()
    {
        var dto = new TipRanksHedgeFundsContainerDto
        {
            Holding =
            [
                new TipRanksHedgeFundHoldingEntryDto
                {
                    Date   = "2025-03-31",
                    Amount = 180_000_000L,
                },
            ],
        };

        var result = dto.ToHedgeFundActivity(Symbol);

        result.Should().ContainSingle();
        var r = result[0];
        r.Symbol.Should().Be(Symbol);
        r.Date.Should().Be(new DateOnly(2025, 3, 31));
        r.TotalShares.Should().Be(180_000_000L);
        r.TotalHolders.Should().BeNull();
        r.HoldersChange.Should().BeNull();
        r.SharesChange.Should().BeNull();
    }

    [Fact]
    public void ToHedgeFundActivity_SkipsEntriesWithNullOrUnparsableDate()
    {
        var dto = new TipRanksHedgeFundsContainerDto
        {
            Holding =
            [
                new TipRanksHedgeFundHoldingEntryDto { Date = null,        Amount = 10 },
                new TipRanksHedgeFundHoldingEntryDto { Date = "bad-date",  Amount = 10 },
                new TipRanksHedgeFundHoldingEntryDto { Date = "2025-01-31", Amount = 50 },
            ],
        };

        dto.ToHedgeFundActivity(Symbol).Should().ContainSingle();
    }

    [Fact]
    public void ToHedgeFundActivity_ParsesIso8601DateTimeString()
    {
        var dto = new TipRanksHedgeFundsContainerDto
        {
            Holding =
            [
                new TipRanksHedgeFundHoldingEntryDto { Date = "2023-12-31T00:00:00.000Z", Amount = 161_622_965L },
            ],
        };

        var result = dto.ToHedgeFundActivity(Symbol);

        result.Should().ContainSingle();
        result[0].Date.Should().Be(new DateOnly(2023, 12, 31));
        result[0].TotalShares.Should().Be(161_622_965L);
    }

    [Fact]
    public void ToHedgeFundActivity_NullDto_ReturnsEmpty()
    {
        ((TipRanksHedgeFundsContainerDto?)null).ToHedgeFundActivity(Symbol).Should().BeEmpty();
    }

    // ── ToDividends ───────────────────────────────────────────────────────────

    [Fact]
    public void ToDividends_MapsAllFields()
    {
        var entries = new List<TipRanksDividendEntryDto>
        {
            new()
            {
                ExecutionDate = "2025-03-10",
                PayDate       = "2025-03-28",
                Amount        = 0.73m,
                Yield         = 0.0135,
                PayoutInterval = "quarterly",
            },
        };

        var result = entries.ToDividends(Symbol);

        result.Should().ContainSingle();
        var r = result[0];
        r.Symbol.Should().Be(Symbol);
        r.ExDate.Should().Be(new DateOnly(2025, 3, 10));
        r.PayDate.Should().Be(new DateOnly(2025, 3, 28));
        r.Amount.Should().Be(0.73m);
        r.Yield.Should().Be(0.0135);
        r.Frequency.Should().Be("quarterly");
    }

    [Fact]
    public void ToDividends_SkipsEntriesWithNullOrUnparsableExDate()
    {
        var entries = new List<TipRanksDividendEntryDto>
        {
            new() { ExecutionDate = null,        Amount = 0.5m },
            new() { ExecutionDate = "bad",        Amount = 0.5m },
            new() { ExecutionDate = "2025-06-10", Amount = 0.5m },
        };

        entries.ToDividends(Symbol).Should().ContainSingle();
    }

    [Fact]
    public void ToDividends_ParsesIso8601DateTimeStrings()
    {
        var entries = new List<TipRanksDividendEntryDto>
        {
            new()
            {
                ExecutionDate  = "2026-05-21T00:00:00.000Z",
                PayDate        = "2026-06-11T00:00:00.000Z",
                Amount         = 0.91m,
                Yield          = 0.0096,
                PayoutInterval = "quarterly",
            },
        };

        var result = entries.ToDividends(Symbol);

        result.Should().ContainSingle();
        result[0].ExDate.Should().Be(new DateOnly(2026, 5, 21));
        result[0].PayDate.Should().Be(new DateOnly(2026, 6, 11));
    }

    [Fact]
    public void ToDividends_UnparsablePayDate_StoresNullPayDate()
    {
        var entries = new List<TipRanksDividendEntryDto>
        {
            new() { ExecutionDate = "2025-03-10", PayDate = "not-a-date", Amount = 0.73m },
        };

        entries.ToDividends(Symbol)[0].PayDate.Should().BeNull();
    }

    [Fact]
    public void ToDividends_NullList_ReturnsEmpty()
    {
        ((List<TipRanksDividendEntryDto>?)null).ToDividends(Symbol).Should().BeEmpty();
    }

    [Fact]
    public void ToHedgeFundActivity_ComputesSharesChangeAndLatestHolderCount()
    {
        var dto = new TipRanksHedgeFundsContainerDto
        {
            Ratings = ["fund-A", "fund-B", "fund-C"],
            Holding =
            [
                new TipRanksHedgeFundHoldingEntryDto { Date = "2024-12-31T00:00:00.000Z", Amount = 200_000_000L },
                new TipRanksHedgeFundHoldingEntryDto { Date = "2025-03-31T00:00:00.000Z", Amount = 180_000_000L },
            ],
        };

        var result = dto.ToHedgeFundActivity(Symbol);

        result.Should().HaveCount(2);
        result[0].SharesChange.Should().BeNull();          // first entry — no previous period
        result[0].TotalHolders.Should().BeNull();          // holder count only known for latest
        result[1].SharesChange.Should().Be(-20_000_000L); // 180M - 200M
        result[1].TotalHolders.Should().Be(3);             // Ratings.Count
        result[1].Date.Should().Be(new DateOnly(2025, 3, 31));
    }

    [Fact]
    public void ToHedgeFundActivity_NullRatings_LatestHolderCountIsNull()
    {
        var dto = new TipRanksHedgeFundsContainerDto
        {
            Holding = [ new TipRanksHedgeFundHoldingEntryDto { Date = "2025-03-31", Amount = 50 } ],
        };

        dto.ToHedgeFundActivity(Symbol)[0].TotalHolders.Should().BeNull();
    }

    // ── ToOptionsActivityData (date parsing) ──────────────────────────────────

    [Fact]
    public void ToOptionsActivityData_ParsesIso8601LastTradeDate()
    {
        var contracts = new List<TipRanksOptionContractDto>
        {
            new() { Type = "call", Volume = 125L, LastTrade = "2026-04-07T00:00:00.000Z" },
            new() { Type = "put",  Volume = 83L,  LastTrade = "2026-04-07T00:00:00.000Z" },
        };

        var result = contracts.ToOptionsActivityData(Symbol)!;

        result.Date.Should().Be(new DateOnly(2026, 4, 7));
        result.CallVolume.Should().Be(125L);
        result.PutVolume.Should().Be(83L);
    }

    // ── MergeExtended (moving averages) ───────────────────────────────────────

    [Fact]
    public void MergeExtended_PopulatesMovingAveragesFromExtended()
    {
        // Verifies that TipRanksMaValueDto.Value is populated from JSON "score" key.
        var extended = new TipRanksStockExtraTechnicalDayDto
        {
            MovingAverages = new TipRanksMovingAveragesExtDto
            {
                Ma50 = new TipRanksMovingAverageValueDto
                {
                    Simple      = new TipRanksMaValueDto { Value = 393.88 },
                    Exponential = new TipRanksMaValueDto { Value = 398.44 },
                },
                Ma200 = new TipRanksMovingAverageValueDto
                {
                    Simple = new TipRanksMaValueDto { Value = 420.0 },
                },
            },
        };

        var merged = ((TechnicalData?)null).MergeExtended(extended)!;

        merged.Sma50.Should().BeApproximately(393.88, 0.01);
        merged.Ema50.Should().BeApproximately(398.44, 0.01);
        merged.Sma200.Should().BeApproximately(420.0, 0.01);
        merged.Rsi14.Should().BeNull();
    }

    [Fact]
    public void ToOptionsActivityData_AggregatesContractVolumes()
    {
        var contracts = new List<TipRanksOptionContractDto>
        {
            new() { Type = "call", Volume = 50_000L, LastTrade = "2025-04-11" },
            new() { Type = "call", Volume = 35_000L, LastTrade = "2025-04-11" },
            new() { Type = "put",  Volume = 61_200L, LastTrade = "2025-04-11" },
        };

        var result = contracts.ToOptionsActivityData(Symbol);

        result.Should().NotBeNull();
        result!.Symbol.Should().Be(Symbol);
        result.Date.Should().Be(new DateOnly(2025, 4, 11));
        result.CallVolume.Should().Be(85_000L);
        result.PutVolume.Should().Be(61_200L);
        result.PutCallRatio.Should().BeApproximately(61_200.0 / 85_000.0, 0.001);
    }

    [Fact]
    public void ToOptionsActivityData_NullDto_ReturnsNull()
    {
        ((List<TipRanksOptionContractDto>?)null).ToOptionsActivityData(Symbol).Should().BeNull();
    }

    [Fact]
    public void ToOptionsActivityData_EmptyList_ReturnsNull()
    {
        new List<TipRanksOptionContractDto>().ToOptionsActivityData(Symbol).Should().BeNull();
    }

    // ── ToTechnicalData — RSI / MACD / Bollinger ──────────────────────────────

    [Fact]
    public void ToTechnicalData_DoesNotPopulateExtendedIndicators()
    {
        // RSI, MACD and Bollinger come from MergeExtended (stock-technical-analysis endpoint),
        // not from the base aianalyst TipRanksTechnicalDto.
        var dto = new TipRanksTechnicalDto
        {
            Score    = 72,
            RatingId = "positive",
        };

        var result = dto.ToTechnicalData(Symbol)!;

        result.Score.Should().Be(72);
        result.Rsi14.Should().BeNull();
        result.MacdLine.Should().BeNull();
        result.BollingerUpper.Should().BeNull();
    }

    [Fact]
    public void ToTechnicalData_NullDto_ReturnsNull()
    {
        ((TipRanksTechnicalDto?)null).ToTechnicalData(Symbol).Should().BeNull();
    }

    // ── MergeExtended ─────────────────────────────────────────────────────────

    [Fact]
    public void MergeExtended_OverlaysExtendedIndicatorsOntoBase()
    {
        var baseTechnical = new TechnicalData
        {
            Symbol    = Symbol,
            AsOfDate  = DateTime.UtcNow,
            Rsi14     = 40.0,
            MacdLine  = 0.5,
            Sma50     = 450.0,
        };

        var extended = new TipRanksStockExtraTechnicalDayDto
        {
            Indicators = new TipRanksIndicatorsDto
            {
                Rsi14    = new TipRanksIndicatorScoreDto { Score = 62.1 },
                Macd1226 = new TipRanksIndicatorScoreDto { Score = 1.8 },
            },
        };

        var merged = baseTechnical.MergeExtended(extended)!;

        // Extended indicators overwrite base
        merged.Rsi14.Should().Be(62.1);
        merged.MacdLine.Should().Be(1.8);
        // MacdSignal and Histogram are not available from technical-analysis endpoint
        merged.MacdSignal.Should().BeNull();
        merged.MacdHistogram.Should().BeNull();

        // Base-only fields are preserved
        merged.Sma50.Should().Be(450.0);
        merged.Symbol.Should().Be(Symbol);
    }

    [Fact]
    public void MergeExtended_NullExtended_ReturnsBaseUnchanged()
    {
        var baseTechnical = new TechnicalData { Symbol = Symbol, Rsi14 = 55.0 };

        var merged = baseTechnical.MergeExtended(null)!;

        merged.Rsi14.Should().Be(55.0);
        merged.Symbol.Should().Be(Symbol);
    }

    [Fact]
    public void MergeExtended_NullBase_BuildsFromExtended()
    {
        var extended = new TipRanksStockExtraTechnicalDayDto
        {
            Indicators = new TipRanksIndicatorsDto
            {
                Rsi14 = new TipRanksIndicatorScoreDto { Score = 70.0 },
            },
        };

        var merged = ((TechnicalData?)null).MergeExtended(extended)!;

        merged.Rsi14.Should().Be(70.0);
    }

    [Fact]
    public void MergeExtended_BothNull_ReturnsNull()
    {
        ((TechnicalData?)null).MergeExtended(null).Should().BeNull();
    }
}
