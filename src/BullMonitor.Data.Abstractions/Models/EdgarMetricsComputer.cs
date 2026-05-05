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

    // Revenue has multiple possible GAAP names — provider stores whichever was found.
    private static readonly string[] RevenueConceptMap =
    [
        "Revenues",
        "RevenueFromContractWithCustomerExcludingAssessedTax",
        "SalesRevenueNet",
        "RevenueFromContractWithCustomerIncludingAssessedTax",
    ];

    private const string GrossProfit       = "GrossProfit";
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

    // ── Entry point ───────────────────────────────────────────────────────────────────────────

    public static EdgarMetrics? Compute(IReadOnlyList<EdgarFundamental> rows)
    {
        if (rows.Count == 0) return null;

        // Deduplicate: EDGAR can produce multiple rows for the same (Concept, PeriodEnd)
        // e.g. original 10-Q + amended 10-Q/A. Keep the most recently synced filing per pair.
        var deduped = rows
            .GroupBy(r => (r.Concept, r.PeriodEnd))
            .Select(g => g.OrderByDescending(r => r.Date).First())
            .ToList();

        var annual    = deduped.Where(r => r.FiscalPeriod == "FY" && r.Form == "10-K").ToList();
        var quarterly = deduped.Where(r => r.FiscalPeriod is "Q1" or "Q2" or "Q3" or "Q4").ToList();

        var revenue    = LatestAnnual(annual, RevenueConceptMap);
        var grossProfit= LatestAnnualSingle(annual, GrossProfit);
        var netIncome  = LatestAnnualSingle(annual, NetIncomeLoss);
        var ocf        = LatestAnnualSingle(annual, OperatingCashFlow);
        var capex      = LatestAnnualSingle(annual, CapEx);
        var equity     = LatestAnnualSingle(annual, StockholdersEquity);

        double? grossMarginLatest = Divide(grossProfit, revenue);
        double? netMarginLatest   = Divide(netIncome, revenue);
        double? roeTtm            = Divide(netIncome, equity);

        var fcfAnnual = ocf.HasValue && capex.HasValue
            ? ocf.Value - Math.Abs(capex.Value)
            : (double?)null;
        double? fcfMarginLatest = Divide(fcfAnnual, revenue);

        double? ocfNiRatio = Divide(ocf, netIncome);

        double? fcfMarginSlope8Q = ComputeFcfMarginSlope(quarterly, annual, RevenueConceptMap);

        double? revenueCagr5Y = ComputeCagr(annual, RevenueConceptMap, 5);
        double? revenueCagr3Y = revenueCagr5Y.HasValue ? null : ComputeCagr(annual, RevenueConceptMap, 3);
        double? epsCagr5Y     = ComputeCagr(annual, [EpsDiluted], 5);
        double? epsCagr3Y     = epsCagr5Y.HasValue ? null : ComputeCagr(annual, [EpsDiluted], 3);

        double? debtTrend = ComputeDebtTrend(annual);

        double? rdToRevenue = Divide(
            LatestAnnualSingle(annual, Rd),
            revenue);

        int? piotroski = ComputePiotroski(annual);

        double? grossMarginTrend  = ComputeGrossMarginTrend(annual, RevenueConceptMap);
        double? interestCoverage  = ComputeInterestCoverage(annual);

        // Return null when we have no useful data at all.
        if (grossMarginLatest is null && netMarginLatest is null && roeTtm is null &&
            fcfMarginLatest is null && revenueCagr5Y is null && epsCagr5Y is null &&
            piotroski is null)
            return null;

        return new EdgarMetrics
        {
            GrossMarginLatest  = grossMarginLatest,
            NetMarginLatest    = netMarginLatest,
            RoeTtm             = roeTtm,
            FcfMarginLatest    = fcfMarginLatest,
            OcfNiRatio         = ocfNiRatio,
            FcfMarginSlope8Q   = fcfMarginSlope8Q,
            RevenueCagr5Y      = revenueCagr5Y,
            RevenueCagr3Y      = revenueCagr3Y,
            EpsCagr5Y          = epsCagr5Y,
            EpsCagr3Y          = epsCagr3Y,
            DebtTrend          = debtTrend,
            RdToRevenue        = rdToRevenue,
            PiotroskiScore     = piotroski,
            GrossMarginTrend   = grossMarginTrend,
            InterestCoverage   = interestCoverage,
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────────────────

    private static double? LatestAnnual(IEnumerable<EdgarFundamental> annual, string[] conceptMap)
    {
        foreach (var name in conceptMap)
        {
            var v = annual
                .Where(r => r.Concept == name)
                .OrderByDescending(r => r.PeriodEnd)
                .Select(r => (double?)r.Value)
                .FirstOrDefault();
            if (v.HasValue) return v;
        }
        return null;
    }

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
        IReadOnlyList<EdgarFundamental> annual,
        string[] revenueMap)
    {
        var slope = ComputeQuarterlyFcfMarginSlope(quarterly, revenueMap);
        if (slope.HasValue) return slope;
        return ComputeAnnualFcfMarginSlope(annual, revenueMap);
    }

    private static double? ComputeQuarterlyFcfMarginSlope(
        IReadOnlyList<EdgarFundamental> quarterly,
        string[] revenueMap)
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

        var revMap = new Dictionary<DateOnly, double>();
        foreach (var name in revenueMap)
        {
            foreach (var r in quarterly.Where(x => x.Concept == name))
                revMap.TryAdd(r.PeriodEnd, (double)r.Value);
            if (revMap.Count > 0) break;
        }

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
        IReadOnlyList<EdgarFundamental> annual,
        string[] revenueMap)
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

        var revMap = new Dictionary<DateOnly, double>();
        foreach (var name in revenueMap)
        {
            foreach (var r in annual.Where(x => x.Concept == name))
                revMap.TryAdd(r.PeriodEnd, (double)r.Value);
            if (revMap.Count > 0) break;
        }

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
        string[] conceptMap,
        int years)
    {
        foreach (var name in conceptMap)
        {
            var sorted = annual
                .Where(r => r.Concept == name)
                .OrderByDescending(r => r.PeriodEnd)
                .Take(years + 1)
                .ToList();

            if (sorted.Count < years + 1) continue;

            var latest  = (double)sorted[0].Value;
            var oldest  = (double)sorted[^1].Value;
            if (oldest <= 0 || latest <= 0) continue;

            return Math.Pow(latest / oldest, 1.0 / years) - 1.0;
        }
        return null;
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

        var netDebtNow  = (double)(debts[0].Value - cashes[0].Value);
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
        var netIncomePrev    = LatestAnnualValue(annual, NetIncomeLoss, 1);
        var ocfCurrent       = LatestAnnualValue(annual, OperatingCashFlow, 0);
        var assetsCurrent    = LatestAnnualValue(annual, TotalAssets, 0);
        var assetsPrev       = LatestAnnualValue(annual, TotalAssets, 1);
        var debtCurrent      = LatestAnnualValue(annual, LongTermDebt, 0);
        var debtPrev         = LatestAnnualValue(annual, LongTermDebt, 1);

        if (assetsCurrent is null || assetsCurrent.Value == 0) return null;

        int scored = 0;
        int score  = 0;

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

        var revenueName = RevenueConceptMap
            .FirstOrDefault(n => annual.Any(r => r.Concept == n));

        if (revenueName is not null)
        {
            var gpCurrent  = LatestAnnualValue(annual, GrossProfit, 0);
            var gpPrev     = LatestAnnualValue(annual, GrossProfit, 1);
            var revCurrent = LatestAnnualValue(annual, revenueName, 0);
            var revPrev    = LatestAnnualValue(annual, revenueName, 1);

            // F6: Δ gross margin improved
            if (gpCurrent.HasValue && gpPrev.HasValue && revCurrent is > 0 && revPrev is > 0)
            {
                scored++;
                if (gpCurrent.Value / revCurrent.Value > gpPrev.Value / revPrev.Value) score++;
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

    /// <summary>Ordinary least-squares slope of an ordered sequence.</summary>
    private static double OlsSlope(IReadOnlyList<double> values)
    {
        int n = values.Count;
        double xMean = (n - 1) / 2.0;
        double yMean = values.Average();
        double ssXx = 0, ssXy = 0;
        for (int i = 0; i < n; i++)
        {
            ssXx += (i - xMean) * (i - xMean);
            ssXy += (i - xMean) * (values[i] - yMean);
        }
        return ssXx == 0 ? 0 : ssXy / ssXx;
    }

    /// <summary>
    /// OLS slope of gross margin over the last 5 annual filings (oldest → newest).
    /// Positive = moat widening; negative = pricing power eroding.
    /// Returns null when fewer than 3 annual filings have both gross profit and revenue.
    /// </summary>
    private static double? ComputeGrossMarginTrend(
        IReadOnlyList<EdgarFundamental> annual, string[] revenueMap)
    {
        // Build revenue lookup by period end
        var revenueByPeriod = new Dictionary<DateOnly, double>();
        foreach (var name in revenueMap)
        {
            foreach (var r in annual.Where(x => x.Concept == name))
                revenueByPeriod.TryAdd(r.PeriodEnd, (double)r.Value);
            if (revenueByPeriod.Count > 0) break;
        }

        var grossProfitRows = annual
            .Where(r => r.Concept == GrossProfit && revenueByPeriod.ContainsKey(r.PeriodEnd) && revenueByPeriod[r.PeriodEnd] != 0)
            .OrderByDescending(r => r.PeriodEnd)
            .Take(5)
            .OrderBy(r => r.PeriodEnd)
            .ToList();

        if (grossProfitRows.Count < 3) return null;

        var margins = grossProfitRows
            .Select(r => (double)r.Value / revenueByPeriod[r.PeriodEnd])
            .ToArray();

        return OlsSlope(margins);
    }

    /// <summary>
    /// Interest coverage ratio: operating income (EBIT) / interest expense, latest annual.
    /// Returns null when either concept is unavailable or interest expense is zero/negative.
    /// </summary>
    private static double? ComputeInterestCoverage(IReadOnlyList<EdgarFundamental> annual)
    {
        var ebit     = LatestAnnualSingle(annual, OperatingIncome);
        var interest = LatestAnnualSingle(annual, InterestExpense);

        if (ebit is null || interest is null || interest.Value <= 0) return null;
        return ebit.Value / interest.Value;
    }
}
