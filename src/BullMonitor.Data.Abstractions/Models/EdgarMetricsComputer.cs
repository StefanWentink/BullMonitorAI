using BullMonitor.Common.Utilities;
using static BullMonitor.Common.Utilities.CalculationUtilities;
using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Computes <see cref="EdgarMetrics"/> from raw <see cref="EdgarFundamental"/> rows.
/// Pure static — no I/O, no DI.
/// All margins/ratios are decimal fractions (0.35 = 35 %).
/// Null is returned for any metric when insufficient data is available.
/// </summary>
public static class EdgarMetricsComputer
{
    // ── Concept name constants (must match strings stored by EdgarFundamentalsImportService) ──

    private const string GrossProfit       = "GrossProfit";
    private const string CostOfRevenue     = "CostOfRevenue";
    private const string NetIncomeLoss      = "NetIncomeLoss";
    private const string OperatingCashFlow  = "NetCashProvidedByUsedInOperatingActivities";
    private const string CapEx              = "PaymentsToAcquirePropertyPlantAndEquipment";
    private const string StockholdersEquity = "StockholdersEquity";
    private const string LongTermDebt       = "LongTermDebt";
    private const string Cash               = "CashAndCashEquivalentsAtCarryingValue";
    private const string Rd                 = "ResearchAndDevelopmentExpense";
    private const string EpsDiluted         = "EarningsPerShareDiluted";
    private const string TotalAssets        = "Assets";
    private const string OperatingIncome    = "OperatingIncomeLoss";
    private const string InterestExpense    = "InterestExpense";
    private const string ShareBasedComp     = "ShareBasedCompensation";
    private const string DilutedShares      = "WeightedAverageNumberOfDilutedSharesOutstanding";
    private const string Sga                = "SellingGeneralAndAdministrativeExpense";

    /// <summary>
    /// Revenue has multiple possible GAAP concept names — match any that contain "Revenue"
    /// or use the legacy "SalesRevenueNet" tag. Excludes CostOfRevenue via prefix check.
    /// </summary>
    private static bool IsRevenue(EdgarFundamental row) =>
        (row.Concept.Contains("Revenue") && !row.Concept.StartsWith("Cost"))
        || row.Concept == "SalesRevenueNet";

    // ── Entry point ───────────────────────────────────────────────────────────────────────────

    public static EdgarMetrics? Compute(IReadOnlyList<EdgarFundamental> rows)
    {
        if (rows.Count == 0) return null;

        // Deduplicate: EDGAR can produce multiple rows for the same (Concept, PeriodEnd, FiscalPeriod)
        // e.g. original 10-Q + amended 10-Q/A, or Q4 vs FY sharing the same PeriodEnd.
        // FiscalPeriod in the key keeps quarterly and annual rows separate.
        // Most recently synced filing wins within each group.
        var deduped = rows
            .GroupBy(r => (r.Concept, r.PeriodEnd, r.FiscalPeriod))
            .Select(g => g.OrderByDescending(r => r.Date).First())
            .ToList();

        var annual = deduped
            .Where(r => r.FiscalPeriod == "FY" && r.Form == "10-K")
            .OrderByDescending(x => x.PeriodEnd)
            .ToList();

        // For quarterly data, prefer amendments (10-Q/A) over originals (10-Q) when both exist
        // for the same concept+period. GroupBy again on (Concept, PeriodEnd) to collapse forms.
        var quarterly = deduped
            .Where(r => r.FiscalPeriod is "Q1" or "Q2" or "Q3" or "Q4")
            .GroupBy(r => (r.Concept, r.PeriodEnd))
            .Select(g => g
                .OrderByDescending(r => r.Form.EndsWith("/A", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenByDescending(r => r.Date)
                .First())
            .OrderByDescending(x => x.PeriodEnd)
            .ToList();

        var revenue = LatestAnnual(annual, IsRevenue);
        var grossProfit = LatestAnnualSingle(annual, GrossProfit)
            ?? (revenue.HasValue && LatestAnnualSingle(annual, CostOfRevenue) is double cogs
                ? revenue.Value - cogs
                : null);
        var netIncome = LatestAnnualSingle(annual, NetIncomeLoss);
        var ocf = LatestAnnualSingle(annual, OperatingCashFlow);
        var capex = LatestAnnualSingle(annual, CapEx);
        var equity = LatestAnnualSingle(annual, StockholdersEquity);

        double? grossMarginLatest = Divide(grossProfit, revenue);
        double? netMarginLatest = Divide(netIncome, revenue);
        double? roeTtm = Divide(netIncome, equity);

        var fcfAnnual = ocf.HasValue && capex.HasValue
            ? ocf.Value - Math.Abs(capex.Value)
            : (double?)null;
        double? fcfMarginLatest = Divide(fcfAnnual, revenue);

        double? ocfNiRatio = Divide(ocf, netIncome);

        double? fcfMarginSlope8Q = ComputeFcfMarginSlope(quarterly, annual);

        double? revenueCagr5Y = ComputeCagr(annual, IsRevenue, 5);
        double? revenueCagr3Y = revenueCagr5Y.HasValue ? null : ComputeCagr(annual, IsRevenue, 3);
        double? epsCagr5Y = ComputeCagr(annual, r => r.Concept == EpsDiluted, 5);
        double? epsCagr3Y = epsCagr5Y.HasValue ? null : ComputeCagr(annual, r => r.Concept == EpsDiluted, 3);

        double? debtTrend = ComputeDebtTrend(annual);

        double? rdToRevenue = Divide(
            LatestAnnualSingle(annual, Rd),
            revenue);

        int? piotroski = ComputePiotroski(annual);

        double? grossMarginTrend = ComputeGrossMarginTrend(annual);
        double? interestCoverage = ComputeInterestCoverage(annual);

        // SBC-adjusted FCF margin: penalises companies that fund growth via dilution
        var sbc = LatestAnnualSingle(annual, ShareBasedComp);
        double? sbcAdjustedFcfMargin = ocf.HasValue && capex.HasValue && sbc.HasValue && revenue.HasValue && revenue.Value != 0
            ? (ocf.Value - Math.Abs(capex.Value) - Math.Abs(sbc.Value)) / revenue.Value
            : null;

        // Dilution rate: YoY change in weighted-average diluted shares (negative = buybacks)
        double? dilutionRate = ComputeDilutionRate(annual);

        // SGA/Revenue trend: negative slope = operating leverage improving
        double? sgaToRevenueTrend = ComputeSgaToRevenueTrend(annual);

        // ── Quarterly trend metrics ───────────────────────────────────────────────
        double? netMarginSlope8Q = ComputeNetMarginSlope8Q(quarterly);
        double? revenueGrowthAcceleration6Q = ComputeRevenueGrowthAcceleration(quarterly);
        double? quarterlyRoeTrend6Q = ComputeQuarterlyRoeTrend(quarterly);

        // ── EPS curve shape (E-22) ────────────────────────────────────────────────
        var (epsCurveSlope8Q, epsCurveR2) = ComputeEpsCurveShape(quarterly);
        double? epsYoYGrowthLatest = ComputeEpsYoYGrowthLatest(quarterly);

        // Return null when we have no useful data at all.
        if (grossMarginLatest is null && netMarginLatest is null && roeTtm is null &&
            fcfMarginLatest is null && revenueCagr5Y is null && epsCagr5Y is null &&
            piotroski is null)
            return null;

        return new EdgarMetrics
        {
            GrossMarginLatest = grossMarginLatest,
            NetMarginLatest = netMarginLatest,
            RoeTtm = roeTtm,
            FcfMarginLatest = fcfMarginLatest,
            OcfNiRatio = ocfNiRatio,
            FcfMarginSlope8Q = fcfMarginSlope8Q,
            RevenueCagr5Y = revenueCagr5Y,
            RevenueCagr3Y = revenueCagr3Y,
            EpsCagr5Y = epsCagr5Y,
            EpsCagr3Y = epsCagr3Y,
            DebtTrend = debtTrend,
            RdToRevenue = rdToRevenue,
            PiotroskiScore = piotroski,
            GrossMarginTrend = grossMarginTrend,
            InterestCoverage = interestCoverage,
            SbcAdjustedFcfMargin = sbcAdjustedFcfMargin,
            DilutionRate = dilutionRate,
            SgaToRevenueTrend = sgaToRevenueTrend,
            NetMarginSlope8Q = netMarginSlope8Q,
            RevenueGrowthAcceleration6Q = revenueGrowthAcceleration6Q,
            QuarterlyRoeTrend6Q = quarterlyRoeTrend6Q,
            EpsCurveSlope8Q = epsCurveSlope8Q,
            EpsCurveR2 = epsCurveR2,
            EpsYoYGrowthLatest = epsYoYGrowthLatest,
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────────────────

    private static double? LatestAnnual(IEnumerable<EdgarFundamental> annual, Func<EdgarFundamental, bool> predicate) =>
        annual
            .Where(predicate)
            .OrderByDescending(r => r.PeriodEnd)
            .Select(r => (double?)r.Value)
            .FirstOrDefault();

    private static double? LatestAnnualSingle(IEnumerable<EdgarFundamental> annual, string concept) =>
        annual
            .Where(r => r.Concept == concept)
            .OrderByDescending(r => r.PeriodEnd)
            .Select(r => (double?)r.Value)
            .FirstOrDefault();

    private static double? Divide(double? numerator, double? denominator) =>
        numerator.HasValue && denominator.HasValue && denominator.Value != 0
            ? numerator.Value / denominator.Value
            : null;

    /// <summary>
    /// OLS slope of FCF margin over the last 8 quarterly periods.
    /// Falls back to annual 10-K FCF margins (min 3 years) when fewer than 4 quarterly
    /// periods have both OCF and revenue data — common for companies where EDGAR quarterly
    /// CapEx or revenue uses a non-standard concept name.
    /// </summary>
    private static double? ComputeFcfMarginSlope(
        IReadOnlyList<EdgarFundamental> quarterly,
        IReadOnlyList<EdgarFundamental> annual)
    {
        var slope = ComputeQuarterlyFcfMarginSlope(quarterly);
        if (slope.HasValue) return slope;
        return ComputeAnnualFcfMarginSlope(annual);
    }

    private static double? ComputeQuarterlyFcfMarginSlope(
        IReadOnlyList<EdgarFundamental> quarterly)
    {
        var ocfQ = quarterly
            .Where(r => r.Concept == OperatingCashFlow)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(8)
            .ToDictionary(r => r.PeriodEnd);

        if (ocfQ.Count < 3) return null;

        var capexQ = quarterly
            .Where(r => r.Concept == CapEx)
            .ToDictionary(r => r.PeriodEnd);

        var revMap = BuildRevenueMap(quarterly);

        var margins = ocfQ.Keys
            .Where(d => revMap.ContainsKey(d) && revMap[d] != 0)
            .OrderBy(d => d)
            .Select(d =>
            {
                var fcf = (double)ocfQ[d].Value -
                    (capexQ.TryGetValue(d, out var cx) ? Math.Abs((double)cx.Value) : 0.0);
                return fcf / revMap[d];
            })
            .ToList();

        if (margins.Count < 3) return null;

        return OlsSlope(margins);
    }

    /// <summary>
    /// Annual fallback: OLS slope of FCF margin (FCF / Revenue) from the last 5 10-K filings.
    /// Requires at least 3 annual rows with both OCF and revenue data.
    /// The slope is divided by 4 to convert annual-year units to quarterly-quarter units
    /// so the <see cref="ScoringCurves.FcfTrend"/> thresholds remain meaningful.
    /// </summary>
    private static double? ComputeAnnualFcfMarginSlope(
        IReadOnlyList<EdgarFundamental> annual)
    {
        var ocfA = annual
            .Where(r => r.Concept == OperatingCashFlow)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(5)
            .ToDictionary(r => r.PeriodEnd);

        if (ocfA.Count < 3) return null;

        var capexA = annual
            .Where(r => r.Concept == CapEx)
            .ToDictionary(r => r.PeriodEnd);

        var revMap = BuildRevenueMap(annual);

        var margins = ocfA.Keys
            .Where(d => revMap.ContainsKey(d) && revMap[d] != 0)
            .OrderBy(d => d)
            .Select(d =>
            {
                var fcf = (double)ocfA[d].Value -
                    (capexA.TryGetValue(d, out var cx) ? Math.Abs((double)cx.Value) : 0.0);
                return fcf / revMap[d];
            })
            .ToList();

        if (margins.Count < 3) return null;

        // Annual slope is in units of margin-change-per-year; divide by 4 to
        // normalise to per-quarter units matching the ScoringCurves.FcfTrend thresholds.
        return OlsSlope(margins) / 4.0;
    }

    /// <summary>N-year CAGR from annual rows: ((latest/oldest)^(1/N)) − 1.</summary>
    private static double? ComputeCagr(
        IReadOnlyList<EdgarFundamental> annual,
        Func<EdgarFundamental, bool> predicate,
        int years)
    {
        var sorted = annual
            .Where(predicate)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(years + 1)
            .ToList();

        if (sorted.Count < years + 1) return null;

        var latest = (double)sorted[0].Value;
        var oldest = (double)sorted[^1].Value;
        if (oldest <= 0 || latest <= 0) return null;

        return Math.Pow(latest / oldest, 1.0 / years) - 1.0;
    }

    /// <summary>YoY change in net debt (LTD − Cash) as a fraction of prior-year net debt.</summary>
    private static double? ComputeDebtTrend(IReadOnlyList<EdgarFundamental> annual)
    {
        var debts = annual
            .Where(r => r.Concept == LongTermDebt)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(2)
            .ToList();

        var cashes = annual
            .Where(r => r.Concept == Cash)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(2)
            .ToList();

        if (debts.Count < 2 || cashes.Count < 2) return null;

        var netDebtNow = (double)(debts[0].Value - cashes[0].Value);
        var netDebtPrev = (double)(debts[1].Value - cashes[1].Value);

        if (netDebtPrev == 0) return null;

        return (netDebtNow - netDebtPrev) / Math.Abs(netDebtPrev);
    }

    /// <summary>
    /// Simplified Piotroski F-Score (0–9) using available EDGAR annual data.
    /// Nine binary signals: profitability (4), leverage (3), efficiency (2).
    /// </summary>
    private static int? ComputePiotroski(IReadOnlyList<EdgarFundamental> annual)
    {
        var netIncomeCurrent = LatestAnnualValue(annual, NetIncomeLoss, 0);
        var netIncomePrev = LatestAnnualValue(annual, NetIncomeLoss, 1);
        var ocfCurrent = LatestAnnualValue(annual, OperatingCashFlow, 0);
        var assetsCurrent = LatestAnnualValue(annual, TotalAssets, 0);
        var assetsPrev = LatestAnnualValue(annual, TotalAssets, 1);
        var debtCurrent = LatestAnnualValue(annual, LongTermDebt, 0);
        var debtPrev = LatestAnnualValue(annual, LongTermDebt, 1);

        if (assetsCurrent is null || assetsCurrent.Value == 0) return null;

        int scored = 0;
        int score = 0;

        // ── Profitability ─────────────────────────────────────────────────────

        // F1: ROA > 0
        if (netIncomeCurrent.HasValue)
        {
            scored++;
            if (netIncomeCurrent.Value / assetsCurrent.Value > 0) score++;
        }

        // F2: OCF > 0
        if (ocfCurrent.HasValue)
        {
            scored++;
            if (ocfCurrent.Value > 0) score++;
        }

        // F3: ΔROA > 0 (ROA improved YoY)
        if (netIncomeCurrent.HasValue && netIncomePrev.HasValue && assetsPrev.HasValue && assetsPrev.Value != 0)
        {
            scored++;
            var roaCurr = netIncomeCurrent.Value / assetsCurrent.Value;
            var roaPrev = netIncomePrev.Value / assetsPrev.Value;
            if (roaCurr > roaPrev) score++;
        }

        // F4: Accruals (OCF/assets > ROA) — Sloan signal
        if (ocfCurrent.HasValue && netIncomeCurrent.HasValue)
        {
            scored++;
            if (ocfCurrent.Value / assetsCurrent.Value > netIncomeCurrent.Value / assetsCurrent.Value) score++;
        }

        // ── Leverage ──────────────────────────────────────────────────────────

        // F5: Δ LTD/assets decreased
        if (debtCurrent.HasValue && debtPrev.HasValue && assetsPrev.HasValue && assetsPrev.Value != 0)
        {
            scored++;
            if (debtCurrent.Value / assetsCurrent.Value < debtPrev.Value / assetsPrev.Value) score++;
        }

        // ── Operating efficiency ──────────────────────────────────────────────

        var revCurrent = LatestAnnual(annual, IsRevenue);
        var revPrev = LatestAnnualSkip(annual, IsRevenue, 1);

        if (revCurrent is not null)
        {
            var gpCurrent = LatestAnnualValue(annual, GrossProfit, 0)
                ?? (revCurrent.Value - (LatestAnnualValue(annual, CostOfRevenue, 0) ?? double.NaN));
            var gpPrev = LatestAnnualValue(annual, GrossProfit, 1)
                ?? (revPrev.HasValue ? revPrev.Value - (LatestAnnualValue(annual, CostOfRevenue, 1) ?? double.NaN) : null);

            // F6: Δ gross margin improved
            if (gpCurrent is double gpC && !double.IsNaN(gpC) &&
                gpPrev is double gpP && !double.IsNaN(gpP) &&
                revCurrent is > 0 && revPrev is > 0)
            {
                scored++;
                if (gpC / revCurrent.Value > gpP / revPrev.Value) score++;
            }

            // F7: Asset turnover improved
            if (revCurrent.HasValue && revPrev.HasValue && assetsPrev.HasValue && assetsPrev.Value != 0)
            {
                scored++;
                if (revCurrent.Value / assetsCurrent.Value > revPrev.Value / assetsPrev.Value) score++;
            }
        }

        return scored >= 3 ? score : null;
    }

    private static double? LatestAnnualValue(IReadOnlyList<EdgarFundamental> annual, string concept, int skip) =>
        annual
            .Where(r => r.Concept == concept)
            .OrderByDescending(r => r.PeriodEnd)
            .Skip(skip)
            .Select(r => (double?)r.Value)
            .FirstOrDefault();

    private static double? LatestAnnualSkip(IEnumerable<EdgarFundamental> annual, Func<EdgarFundamental, bool> predicate, int skip) =>
        annual
            .Where(predicate)
            .OrderByDescending(r => r.PeriodEnd)
            .Skip(skip)
            .Select(r => (double?)r.Value)
            .FirstOrDefault();

    /// <summary>
    /// Builds a lookup of revenue values by PeriodEnd, matching any revenue concept.
    /// Uses TryAdd so the first match per period wins (dedup-safe).
    /// </summary>
    private static Dictionary<DateOnly, double> BuildRevenueMap(IEnumerable<EdgarFundamental> rows) =>
        rows
            .Where(IsRevenue)
            .GroupBy(r => r.PeriodEnd)
            .ToDictionary(g => g.Key, g => (double)g.First().Value);

    /// <summary>
    /// OLS slope of gross margin over the last 5 annual filings (oldest → newest).
    /// Positive = moat widening; negative = pricing power eroding.
    /// Falls back to computing gross profit as Revenue − CostOfRevenue when GrossProfit is not filed.
    /// Returns null when fewer than 3 annual filings have both gross profit and revenue.
    /// </summary>
    private static double? ComputeGrossMarginTrend(IReadOnlyList<EdgarFundamental> annual)
    {
        var revenueByPeriod = BuildRevenueMap(annual);

        var costByPeriod = annual
            .Where(r => r.Concept == CostOfRevenue)
            .ToDictionary(r => r.PeriodEnd, r => (double)r.Value);

        // Build gross profit per period: prefer filed GrossProfit, fall back to Revenue − COGS
        var gpByPeriod = new Dictionary<DateOnly, double>();
        foreach (var r in annual.Where(r => r.Concept == GrossProfit))
            gpByPeriod.TryAdd(r.PeriodEnd, (double)r.Value);

        foreach (var (period, rev) in revenueByPeriod)
        {
            if (!gpByPeriod.ContainsKey(period) && costByPeriod.TryGetValue(period, out var cogs))
                gpByPeriod.TryAdd(period, rev - cogs);
        }

        var margins = gpByPeriod
            .Where(kv => revenueByPeriod.ContainsKey(kv.Key) && revenueByPeriod[kv.Key] != 0)
            .OrderByDescending(kv => kv.Key)
            .Take(5)
            .OrderBy(kv => kv.Key)
            .Select(kv => kv.Value / revenueByPeriod[kv.Key])
            .ToList();

        if (margins.Count < 3) return null;

        return OlsSlope(margins);
    }

    /// <summary>
    /// Interest coverage ratio: operating income (EBIT) / interest expense, latest annual.
    /// Returns null when either concept is unavailable or interest expense is zero/negative.
    /// </summary>
    private static double? ComputeInterestCoverage(IReadOnlyList<EdgarFundamental> annual)
    {
        var ebit = LatestAnnualSingle(annual, OperatingIncome);
        var interest = LatestAnnualSingle(annual, InterestExpense);

        if (ebit is null || interest is null || interest.Value <= 0) return null;
        return ebit.Value / interest.Value;
    }

    /// <summary>
    /// YoY change in weighted-average diluted shares outstanding.
    /// Negative = net buybacks (shareholder-friendly); positive = dilution.
    /// Expressed as a fraction (0.03 = 3% dilution).
    /// </summary>
    private static double? ComputeDilutionRate(IReadOnlyList<EdgarFundamental> annual)
    {
        var shares = annual
            .Where(r => r.Concept == DilutedShares)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(2)
            .ToList();

        if (shares.Count < 2) return null;

        var current = (double)shares[0].Value;
        var prior = (double)shares[1].Value;

        if (prior <= 0) return null;
        return (current - prior) / prior;
    }

    /// <summary>
    /// OLS slope of SGA/Revenue over the last 5 annual filings (oldest → newest).
    /// Negative = improving operating leverage (scale economies).
    /// Positive = SGA growing faster than revenue (loss of efficiency).
    /// Returns null when fewer than 3 annual filings have both SGA and revenue.
    /// </summary>
    private static double? ComputeSgaToRevenueTrend(IReadOnlyList<EdgarFundamental> annual)
    {
        var revenueByPeriod = BuildRevenueMap(annual);

        var sgaRows = annual
            .Where(r => r.Concept == Sga && revenueByPeriod.ContainsKey(r.PeriodEnd) && revenueByPeriod[r.PeriodEnd] != 0)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(5)
            .OrderBy(r => r.PeriodEnd)
            .ToList();

        if (sgaRows.Count < 3) return null;

        var ratios = sgaRows
            .Select(r => (double)r.Value / revenueByPeriod[r.PeriodEnd])
            .ToList();

        return OlsSlope(ratios);
    }

    /// <summary>
    /// OLS slope of net margin (NI/Revenue) over the last 8 quarterly periods.
    /// Positive = margin expanding; negative = compression.
    /// More responsive than annual-only NetMarginLatest — catches trends between 10-K filings.
    /// </summary>
    private static double? ComputeNetMarginSlope8Q(IReadOnlyList<EdgarFundamental> quarterly)
    {
        var niQ = quarterly
            .Where(r => r.Concept == NetIncomeLoss)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(8)
            .ToDictionary(r => r.PeriodEnd, r => (double)r.Value);

        if (niQ.Count < 4) return null;

        var revMap = BuildRevenueMap(quarterly);

        var margins = niQ.Keys
            .Where(d => revMap.ContainsKey(d) && revMap[d] != 0)
            .OrderBy(d => d)
            .Select(d => niQ[d] / revMap[d])
            .ToList();

        if (margins.Count < 4) return null;
        return OlsSlope(margins);
    }

    /// <summary>
    /// OLS slope of YoY quarterly revenue growth rates over the last 6 quarters.
    /// For each quarter, computes (Revenue_Q − Revenue_Q-4) / Revenue_Q-4.
    /// Positive slope = growth is accelerating (inflection point — O'Neil "C" criterion).
    /// Negative slope = deceleration, even if absolute growth is still positive.
    /// </summary>
    private static double? ComputeRevenueGrowthAcceleration(IReadOnlyList<EdgarFundamental> quarterly)
    {
        var revByPeriod = quarterly
            .Where(IsRevenue)
            .OrderByDescending(r => r.PeriodEnd)
            .GroupBy(r => r.PeriodEnd)
            .ToDictionary(g => g.Key, g => (double)g.First().Value);

        if (revByPeriod.Count < 8) return null; // need 6 quarters + 4 prior quarters for YoY

        var periods = revByPeriod.Keys.OrderByDescending(d => d).ToList();

        var growthRates = new List<double>();
        for (int i = 0; i < Math.Min(6, periods.Count - 4); i++)
        {
            var current = periods[i];
            // Find the period ~4 quarters back (closest to 365 days prior)
            var targetPrior = current.AddDays(-365);
            var prior = periods.Skip(i + 1)
                .OrderBy(d => Math.Abs(d.DayNumber - targetPrior.DayNumber))
                .FirstOrDefault();

            if (prior == default || !revByPeriod.TryGetValue(prior, out var priorRev) || priorRev <= 0)
                continue;

            growthRates.Add((revByPeriod[current] - priorRev) / priorRev);
        }

        if (growthRates.Count < 4) return null;

        // Reverse so oldest is first for OLS (slope direction: positive = accelerating)
        growthRates.Reverse();
        return OlsSlope(growthRates);
    }

    /// <summary>
    /// OLS slope of quarterly ROE (NI/Equity) over the last 6 quarters.
    /// Positive = capital efficiency improving (cyclical turn or scale).
    /// Negative = returns deteriorating.
    /// </summary>
    private static double? ComputeQuarterlyRoeTrend(IReadOnlyList<EdgarFundamental> quarterly)
    {
        var niQ = quarterly
            .Where(r => r.Concept == NetIncomeLoss)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(8)
            .ToDictionary(r => r.PeriodEnd, r => (double)r.Value);

        var eqQ = quarterly
            .Where(r => r.Concept == StockholdersEquity)
            .ToDictionary(r => r.PeriodEnd, r => (double)r.Value);

        if (niQ.Count < 4) return null;

        var roeValues = niQ.Keys
            .Where(d => eqQ.ContainsKey(d) && eqQ[d] != 0)
            .OrderBy(d => d)
            .Select(d => niQ[d] / eqQ[d])
            .ToList();

        if (roeValues.Count < 4) return null;
        return OlsSlope(roeValues);
    }

    // ── EPS Curve Shape (E-22) ────────────────────────────────────────────────────

    /// <summary>
    /// Computes the shape of the quarterly EPS curve over the last 8 quarters.
    /// Returns (slope, R²) where:
    /// - Slope = EPS change per quarter (in $/quarter units)
    /// - R² = goodness of fit (0–1): how smooth/consistent the trajectory is
    ///
    /// A stock with slope=0.05, R²=0.92 has a textbook smooth upward EPS curve.
    /// A stock with slope=0.05, R²=0.30 has rising EPS but volatile/lumpy quarters.
    /// </summary>
    private static (double? Slope, double? R2) ComputeEpsCurveShape(IReadOnlyList<EdgarFundamental> quarterly)
    {
        var epsValues = quarterly
            .Where(r => r.Concept == EpsDiluted)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(8)
            .OrderBy(r => r.PeriodEnd) // oldest first for OLS
            .Select(r => (double)r.Value)
            .ToList();

        if (epsValues.Count < 4) return (null, null);

        var rawSlope = OlsSlope(epsValues);

        // Normalise slope by mean |EPS| to make it scale-invariant.
        // A stock with $2 EPS and slope $0.10/Q → 5%/Q.
        // A stock with $0.50 EPS and slope $0.025/Q → 5%/Q.
        var meanAbsEps = epsValues.Average(v => Math.Abs(v));
        var normalisedSlope = meanAbsEps > 0.01 ? rawSlope / meanAbsEps : 0.0;

        // R² = 1 − (SS_res / SS_tot)
        var mean = epsValues.Average();
        var ssTot = epsValues.Sum(v => (v - mean) * (v - mean));

        if (ssTot == 0) return (normalisedSlope, 1.0); // all values identical — perfect fit to a flat line

        var ssRes = 0.0;
        for (var i = 0; i < epsValues.Count; i++)
        {
            var predicted = mean + rawSlope * (i - (epsValues.Count - 1) / 2.0);
            ssRes += (epsValues[i] - predicted) * (epsValues[i] - predicted);
        }

        var r2 = 1.0 - ssRes / ssTot;
        return (normalisedSlope, Math.Max(0.0, r2)); // clamp R² to [0, 1]
    }

    /// <summary>
    /// YoY EPS growth for the most recent quarter: (EPS_Q − EPS_Q-4) / |EPS_Q-4|.
    /// Uses filed EDGAR diluted EPS — authoritative, not analyst estimates.
    /// </summary>
    private static double? ComputeEpsYoYGrowthLatest(IReadOnlyList<EdgarFundamental> quarterly)
    {
        var epsRows = quarterly
            .Where(r => r.Concept == EpsDiluted)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(5) // need current + 4 quarters back
            .ToList();

        if (epsRows.Count < 5) return null;

        var current = (double)epsRows[0].Value;
        var yearAgo = (double)epsRows[4].Value;

        if (yearAgo == 0) return null;
        return (current - yearAgo) / Math.Abs(yearAgo);
    }
}
