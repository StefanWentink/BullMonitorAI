using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using Microsoft.Extensions.Options;
using static BullMonitor.Data.Analysis.Services.V2.ScoringPrimitives;

namespace BullMonitor.Data.Analysis.Services.V2;

/// <summary>
/// Scoring Engine v2 — 4 pillars + Conviction Gate.
/// <para>
/// Architecture:
/// <list type="bullet">
///   <item><b>Pillar 1 — Foundation</b> (15%): Quarterly fundamentals — earnings, profitability, balance sheet, capital efficiency, shareholder returns</item>
///   <item><b>Pillar 2 — Current Signal</b> (22%): Point-in-time snapshot — analysts, insiders, sentiment, technicals, valuation</item>
///   <item><b>Pillar 3 — Signal Momentum</b> (38%): Change over time — deltas, velocity, acceleration, streaks, bursts, reversals</item>
///   <item><b>Pillar 4 — Relative Positioning</b> (25%): Context — sector strength, stock vs sector, stock vs market, peer rank</item>
/// </list>
/// </para>
/// <para>
/// Injectable singleton. Pure computation — no I/O, no DbContext.
/// All data arrives via <see cref="StockAnalysisData"/>.
/// </para>
/// </summary>
internal sealed class ScoringEngineV2(IOptions<StockAnalysisOptions> OptionsAccessor)
{
    // ── Pillar weights ─────────────────────────────────────────────────────────
    // Last updated: 2026-07-09 — post July rebalance (see BACKTEST-ANALYSIS.md §9.11)
    // Foundation      15% — unchanged: long-horizon bedrock, 77w: +2.73% avg 30d
    // CurrentSignal   22% — reduced from 25%: weaker vs RP in breakout fingerprints
    //                        (weekly ≥20%: CS 1.39x lift vs RP 1.98x; streak 8/12d: CS 1.27–1.32x vs RP 2.46–2.51x)
    // SignalMomentum  38% — reduced from 40%: still lead driver but RP closing the gap
    //                        (weekly ≥20%: SM 1.78x; 12w rolling TopN: +12.29% avg 30d, 70.6% hit rate)
    // RelativePos.    25% — raised from 20%: strongest breakout pillar across all regimes
    //                        (streak 8/12d: 2.46–2.51x lift; weekly 20–30%: 1.71–1.98x lift)
    //                        (12w rolling TopN: +17.88% avg 30d, 70.6% hit rate — highest of all pillars)

    private const double FoundationWeight = 0.15;
    private const double CurrentSignalWeight = 0.22;
    private const double SignalMomentumWeight = 0.38;
    private const double RelativePositioningWeight = 0.25;

    // ── Main entry point ─────────────────────────────────────────────────────

    public ScoringResult Score(StockAnalysisData data)
    {
        var foundation = ComputeFoundation(data);
        var currentSignal = ComputeCurrentSignal(data);
        var signalMomentum = ComputeSignalMomentum(data);
        var relativePositioning = ComputeRelativePositioning(data);

        var rawScore = ComputeRawScore(foundation, currentSignal, signalMomentum, relativePositioning);
        var (finalScore, gateDetails) = ApplyConvictionGate(rawScore, foundation, currentSignal, signalMomentum, relativePositioning, data);

        var allDimensions = new List<ScoreDimension>();
        allDimensions.Add(foundation ?? new ScoreDimension("Foundation", "Foundation", "", 0, null, 0.15, []));
        allDimensions.Add(currentSignal ?? new ScoreDimension("CurrentSignal", "Current Signal", "", 1, null, 0.22, []));
        allDimensions.Add(signalMomentum ?? new ScoreDimension("SignalMomentum", "Signal Momentum", "", 2, null, 0.38, []));
        allDimensions.Add(relativePositioning ?? new ScoreDimension("RelativePositioning", "Relative Positioning", "", 3, null, 0.25, []));

        return new ScoringResult
        {
            FoundationScore = foundation?.Score,
            CurrentSignalScore = currentSignal?.Score,
            SignalMomentumScore = signalMomentum?.Score,
            RelativePositioningScore = relativePositioning?.Score,
            RawScore = rawScore,
            FinalScore = finalScore,
            FoundationDimension = foundation,
            CurrentSignalDimension = currentSignal,
            SignalMomentumDimension = signalMomentum,
            RelativePositioningDimension = relativePositioning,
            FoundationGateMultiplier = gateDetails.FoundationGate,
            ConfluenceMultiplier = gateDetails.Confluence,
            RiskDampeningMultiplier = gateDetails.RiskDampening,
            CoherenceMultiplier = gateDetails.Coherence,
            EarningsProximityMultiplier = gateDetails.EarningsProximity,
            PtPurityMultiplier = gateDetails.PtPurity,
            MomentumExhaustionMultiplier = gateDetails.MomentumExhaustion,
            ConflictFlagged = gateDetails.ConflictFlagged,
            AllDimensions = allDimensions,
        };
    }

    // ── Raw score computation ────────────────────────────────────────────────

    private static double? ComputeRawScore(
        ScoreDimension? foundation,
        ScoreDimension? currentSignal,
        ScoreDimension? signalMomentum,
        ScoreDimension? relativePositioning)
    {
        var items = new List<(double? Value, double Weight)>
        {
            (foundation?.Score, FoundationWeight),
            (currentSignal?.Score, CurrentSignalWeight),
            (signalMomentum?.Score, SignalMomentumWeight),
            (relativePositioning?.Score, RelativePositioningWeight),
        };

        return WeightedAverage(items) is double raw ? Math.Round(raw, 1) : null;
    }

    // ══════════════════════════════════════════════════════════════════════════
    // PILLAR 1 — FOUNDATION
    // ══════════════════════════════════════════════════════════════════════════

    private ScoreDimension? ComputeFoundation(StockAnalysisData data)
    {
        var profitability = ComputeProfitability(data);
        var revenueStability = ComputeRevenueStability(data);
        var balanceSheet = ComputeBalanceSheet(data);
        var capitalEfficiency = ComputeCapitalEfficiency(data);
        var shareholderReturns = ComputeShareholderReturns(data);

        return AggregateSubpillars("Foundation", "Foundation", "Long-term business quality: profitability trends, balance sheet strength, capital efficiency, and shareholder returns.", 0, [
            (profitability, 0.35),
            (balanceSheet, 0.15),
            (capitalEfficiency, 0.05),
            (revenueStability, 0.30),
            (shareholderReturns, 0.15),
        ]);
    }

    // ── 1.1 Earnings Power ───────────────────────────────────────────────────

    private static ScoreDimension? ComputeEarningsPower(StockAnalysisData data)
    {
        var earnings = data.EarningsHistory;
        var z = data.LatestZacks;

        // Beat rates
        var last4 = GetLastNQuarters(earnings, 4);
        var last8 = GetLastNQuarters(earnings, 8);

        double? epsBeatRate4 = last4.Count >= 2 ? BeatRate(last4, e => e.EpsActual, e => e.EpsEstimate) : null;
        double? epsBeatRate8 = last8.Count >= 2 ? BeatRate(last8, e => e.EpsActual, e => e.EpsEstimate) : null;
        double? epsSurpriseMag4 = last4.Count >= 2 ? AvgSurprise(last4, e => e.EpsSurprisePercent) : null;
        double? revBeatRate4 = last4.Count >= 2 ? BeatRate(last4, e => e.RevenueActual, e => e.RevenueEstimate) : null;
        double? revBeatRate8 = last8.Count >= 2 ? BeatRate(last8, e => e.RevenueActual, e => e.RevenueEstimate) : null;
        double? revSurpriseMag4 = last4.Count >= 2 ? AvgSurprise(last4, e => e.RevenueSurprisePercent) : null;

        // Growth
        var growth = ComputeYoYGrowth(earnings);
        double? epsGrowthLatest = growth.EpsGrowthLatest.HasValue ? Sigmoid(growth.EpsGrowthLatest.Value, 0.15, 5) : null;
        double? epsGrowthPrior = growth.EpsGrowthPrior.HasValue ? Sigmoid(growth.EpsGrowthPrior.Value, 0.15, 5) : null;
        double? revGrowthLatest = growth.RevenueGrowthLatest.HasValue ? Sigmoid(growth.RevenueGrowthLatest.Value, 0.10, 5) : null;
        double? epsGrowthAccel = growth.EpsGrowthAcceleration.HasValue ? Sigmoid(growth.EpsGrowthAcceleration.Value, 0.0, 10) : null;
        double? revGrowthAccel = growth.RevenueGrowthAcceleration.HasValue ? Sigmoid(growth.RevenueGrowthAcceleration.Value, 0.0, 10) : null;
        // Forward growth proxy: next year EPS estimate vs current year
        double? zacksForwardGrowth = z?.EpsNextYearEstimate is decimal next && z?.EpsCurrentYearEstimate is decimal curr && curr != 0
            ? Sigmoid((double)((next - curr) / Math.Abs(curr)), 0.15, 5)
            : null;

        // EPS estimate confidence (dispersion multiplier)
        double? epsConfidence = ComputeEpsEstimateConfidence(earnings);

        // Surprise acceleration (OLS slope of surprise % over last 6Q)
        double? epsSurpriseAccel = ComputeSurpriseAcceleration(earnings, e => e.EpsSurprisePercent);
        double? revSurpriseAccel = ComputeSurpriseAcceleration(earnings, e => e.RevenueSurprisePercent);

        return BuildSubpillar("EarningsPower", "Earnings Power", "EPS and revenue beat rates, surprise magnitudes, growth acceleration, and forward estimates.", 0, [
            ("EpsBeatRate4Q", epsBeatRate4, 0.06),
            ("EpsBeatRate8Q", epsBeatRate8, 0.04),
            ("EpsSurpriseMagnitude4Q", epsSurpriseMag4.HasValue ? Sigmoid(epsSurpriseMag4.Value, 0.05, 20) : null, 0.16),
            ("RevenueBeatRate4Q", revBeatRate4, 0.02),
            ("RevenueBeatRate8Q", revBeatRate8, 0.02),
            ("RevenueSurpriseMagnitude4Q", revSurpriseMag4.HasValue ? Sigmoid(revSurpriseMag4.Value, 0.03, 30) : null, 0.14),
            ("EpsGrowthYoYLatest", epsGrowthLatest, 0.12),
            ("EpsGrowthYoYPrior", epsGrowthPrior, 0.04),
            ("RevenueGrowthYoYLatest", revGrowthLatest, 0.06),
            ("EpsGrowthAcceleration", epsGrowthAccel, 0.00),
            ("RevenueGrowthAcceleration", revGrowthAccel, 0.04),
            ("ZacksForwardEpsGrowth5Y", zacksForwardGrowth, 0.04),
            ("EpsEstimateConfidence", epsConfidence, 0.00),
            ("EpsSurpriseAcceleration", epsSurpriseAccel.HasValue ? Sigmoid(epsSurpriseAccel.Value, 0.0, 15) : null, 0.12),
            ("RevenueSurpriseAcceleration", revSurpriseAccel.HasValue ? Sigmoid(revSurpriseAccel.Value, 0.0, 15) : null, 0.28),
        ]);
    }

    // ── 1.2 Profitability ────────────────────────────────────────────────────

    private static ScoreDimension? ComputeProfitability(StockAnalysisData data)
    {
        var qr = GetLatestQuarterlyRatio(data);
        if (qr is null && data.EdgarMetrics is null) return null;

        var em = data.EdgarMetrics;

        // Revenue-scale confidence: EDGAR trend signals are noisy on tiny revenue bases.
        // Use market cap as proxy (strongly correlated with revenue scale).
        // Ramp from 0.3 at $0 to 1.0 at $5B market cap. This prevents penny-stock
        // pharma/biotech from dominating the leaderboard on meaningless margin swings.
        double revenueScaleConfidence = 1.0;
        double? marketCapBillions = data.LatestFinviz?.MarketCap is decimal fmc ? (double)fmc / 1_000_000_000.0
            : data.LatestTipRanks?.MarketCap is long trmc ? trmc / 1_000_000_000.0
            : null;
        if (marketCapBillions.HasValue)
            revenueScaleConfidence = Math.Clamp(0.3 + 0.7 * (marketCapBillions.Value / 5.0), 0.3, 1.0);

        // EDGAR: EPS curve shape — slope gated by R² (low R² = noisy slope, discount)
        double? epsCurveScore = null;
        if (em?.EpsCurveSlope8Q is double slope && em.EpsCurveR2 is double r2)
        {
            var slopeScore = Sigmoid(slope, 0.02, 15);
            var confidence = Math.Clamp(r2, 0, 1);
            epsCurveScore = slopeScore * confidence * revenueScaleConfidence;
        }

        // EDGAR: Gross margin trend (moat widening/narrowing)
        double? grossMarginTrend = em?.GrossMarginTrend is double gmt ? Sigmoid(gmt, 0, 30) * revenueScaleConfidence : null;

        // EDGAR: SGA/Revenue trend (operating leverage)
        double? sgaTrend = em?.SgaToRevenueTrend is double sga ? InverseSigmoid(sga, 0, 20) * revenueScaleConfidence : null;

        // EDGAR: Net margin slope 8Q (quarterly margin expansion)
        double? netMarginSlope = em?.NetMarginSlope8Q is double nms ? Sigmoid(nms, 0, 25) * revenueScaleConfidence : null;

        return BuildSubpillar("Profitability", "Profitability", "Margin expansion trends from EDGAR filings: EPS curve shape, gross margin trend, SGA operating leverage, and net margin slope.", 1, [
            ("GrossProfitMargin", NullSigmoid(qr?.GrossProfitMargin, 0.40, 5), 0.00),
            ("OperatingProfitMargin", NullSigmoid(qr?.OperatingProfitMargin, 0.15, 8), 0.00),
            ("NetProfitMargin", NullSigmoid(qr?.NetProfitMargin, 0.10, 8), 0.05),
            ("EbitdaMargin", NullSigmoid(qr?.EbitdaMargin, 0.20, 6), 0.00),
            ("EbitMargin", NullSigmoid(qr?.EbitMargin, 0.12, 8), 0.00),
            ("ReturnOnEquity", NullSigmoid(qr?.ReturnOnEquity, 0.15, 6), 0.00),
            ("ReturnOnAssets", NullSigmoid(qr?.ReturnOnAssets, 0.08, 10), 0.00),
            ("ReturnOnInvestedCapital", NullSigmoid(qr?.ReturnOnInvestedCapital, 0.12, 6), 0.00),
            ("ReturnOnCapitalEmployed", NullSigmoid(qr?.ReturnOnCapitalEmployed, 0.12, 6), 0.00),
            ("ReturnOnTangibleAssets", NullSigmoid(qr?.ReturnOnTangibleAssets, 0.10, 6), 0.00),
            ("FreeCashFlowYield", NullSigmoid(qr?.FreeCashFlowYield, 0.05, 15), 0.00),
            ("IncomeQuality", NullSigmoid(qr?.IncomeQuality, 1.0, 3), 0.08),
            ("EpsCurveShape", epsCurveScore, 0.21),
            ("GrossMarginTrend", grossMarginTrend, 0.21),
            ("SgaToRevenueTrend", sgaTrend, 0.21),
            ("NetMarginSlope8Q", netMarginSlope, 0.24),
        ]);
    }

    // ── 1.3 Revenue Stability & Diversification ──────────────────────────────

    private static ScoreDimension? ComputeRevenueStability(StockAnalysisData data)
    {
        var qr = GetLatestQuarterlyRatio(data);
        var kpis = data.Kpis;
        var em = data.EdgarMetrics;

        double? revenuePerShare = NullSigmoid(qr?.RevenuePerShare, 20, 0.05);

        // Revenue per share growth (latest vs 4Q ago)
        double? rpsGrowth = null;
        var qrSorted = data.QuarterlyRatios
            .Where(q => q.RevenuePerShare.HasValue)
            .OrderByDescending(q => q.FiscalYear)
            .ThenByDescending(q => q.FiscalPeriod)
            .ToList();
        if (qrSorted.Count >= 5 && qrSorted[0].RevenuePerShare.HasValue && qrSorted[4].RevenuePerShare.HasValue)
        {
            var growth = ScoringPrimitives.Growth(qrSorted[0].RevenuePerShare, qrSorted[4].RevenuePerShare);
            rpsGrowth = growth.HasValue ? Sigmoid(growth.Value, 0.08, 8) : null;
        }

        // Segment diversification from KPIs
        var (segmentCount, hhi, topDependency, segmentConsistency) = ComputeSegmentMetrics(kpis);

        // EDGAR: Revenue CAGR 5Y (3Y fallback for younger companies)
        double? revenueCagr = (em?.RevenueCagr5Y ?? em?.RevenueCagr3Y) is double cagr ? Sigmoid(cagr, 0.08, 8) : null;

        return BuildSubpillar("RevenueStability", "Revenue Stability", "Revenue per share growth, business segment diversification, and long-term filed revenue CAGR.", 2, [
            ("RevenuePerShare", revenuePerShare, 0.00),
            ("RevenuePerShareGrowth4Q", rpsGrowth, 0.25),
            ("SegmentCount", segmentCount.HasValue ? LinearCurve(segmentCount.Value, 1, 6) : null, 0.10),
            ("SegmentConcentrationHHI", hhi, 0.15),
            ("TopSegmentDependency", topDependency, 0.15),
            ("SegmentRevenueConsistency", segmentConsistency, 0.10),
            ("RevenueCagr5Y", revenueCagr, 0.25),
        ]);
    }

    // ── 1.4 Balance Sheet Health ─────────────────────────────────────────────

    private static ScoreDimension? ComputeBalanceSheet(StockAnalysisData data)
    {
        var qr = GetLatestQuarterlyRatio(data);
        if (qr is null) return null;

        return BuildSubpillar("BalanceSheet", "Balance Sheet Health", "Liquidity ratios, debt levels, interest coverage, and cash conversion efficiency.", 3, [
            ("CurrentRatio", NullSigmoid(qr.CurrentRatio, 1.5, 3), 0.22),
            ("QuickRatio", NullSigmoid(qr.QuickRatio, 1.0, 4), 0.38),
            ("DebtToEquity", NullInverseSigmoid(qr.DebtToEquityRatio, 1.0, 2), 0.08),
            ("DebtToAssets", NullInverseSigmoid(qr.DebtToAssetsRatio, 0.5, 4), 0.10),
            ("InterestCoverage", NullSigmoid(qr.InterestCoverageRatio, 5.0, 0.5), 0.00),
            ("NetDebtToEbitda", NullInverseSigmoid(qr.NetDebtToEbitda, 2.0, 1.5), 0.22),
            ("CashConversionCycle", NullInverseSigmoid(qr.CashConversionCycle, 45, 0.03), 0.00),
        ]);
    }

    // ── 1.5 Capital Efficiency ───────────────────────────────────────────────

    private static ScoreDimension? ComputeCapitalEfficiency(StockAnalysisData data)
    {
        var qr = GetLatestQuarterlyRatio(data);
        var em = data.EdgarMetrics;
        if (qr is null && em is null) return null;

        // EDGAR: FCF margin slope (efficiency improving over time)
        // Apply revenue-scale dampener — same logic as Profitability trends
        double? mcBillions = data.LatestFinviz?.MarketCap is decimal fmcCe ? (double)fmcCe / 1_000_000_000.0
            : data.LatestTipRanks?.MarketCap is long trmcCe ? trmcCe / 1_000_000_000.0
            : null;
        double revenueScaleConf = mcBillions.HasValue
            ? Math.Clamp(0.3 + 0.7 * (mcBillions.Value / 5.0), 0.3, 1.0)
            : 1.0;

        double? fcfMarginSlope = em?.FcfMarginSlope8Q is double fms ? Sigmoid(fms, 0, 25) * revenueScaleConf : null;

        // EDGAR: SBC-adjusted FCF margin (more honest for tech)
        double? sbcAdjFcfMargin = em?.SbcAdjustedFcfMargin is double safm ? Sigmoid(safm, 0.10, 8) : null;

        return BuildSubpillar("CapitalEfficiency", "Capital Efficiency", "EDGAR-based FCF margin trends and SBC-adjusted cash flow quality.", 4, [
            ("AssetTurnover", NullSigmoid(qr?.AssetTurnover, 0.7, 3), 0.00),
            ("ReceivablesTurnover", NullSigmoid(qr?.ReceivablesTurnover, 8, 0.2), 0.00),
            ("InventoryTurnover", NullSigmoid(qr?.InventoryTurnover, 6, 0.3), 0.00),
            ("FcfOcfRatio", NullSigmoid(qr?.FreeCashFlowOperatingCashFlowRatio, 0.7, 5), 0.00),
            ("OperatingCfPerShare", NullSigmoid(qr?.OperatingCashFlowPerShare, 3, 0.3), 0.00),
            ("FreeCashFlowPerShare", NullSigmoid(qr?.FreeCashFlowPerShare, 2, 0.4), 0.00),
            ("RdToRevenue", qr?.ResearchAndDevelopmentToRevenue.HasValue == true ? LinearCurve(qr.ResearchAndDevelopmentToRevenue!.Value, 0, 0.25) : null, 0.00),
            ("SbcToRevenue", NullSigmoid(qr?.StockBasedCompensationToRevenue, 0.10, 15), 0.00),
            ("FcfMarginSlope8Q", fcfMarginSlope, 0.55),
            ("SbcAdjustedFcfMargin", sbcAdjFcfMargin, 0.45),
        ]);
    }

    // ── 1.6 Shareholder Returns ──────────────────────────────────────────────

    private static ScoreDimension? ComputeShareholderReturns(StockAnalysisData data)
    {
        var dividends = data.Dividends;
        var buybacks = data.Buybacks;
        var qr = GetLatestQuarterlyRatio(data);

        // Dividend yield
        var latestDiv = dividends.OrderByDescending(d => d.Date).FirstOrDefault();
        double? divYield = latestDiv?.Yield is double y ? Sigmoid(y, 0.02, 40) : null;

        // Dividend consistency (how many of last 8 quarters had dividends)
        var divDates = dividends.Select(d => d.Date).ToHashSet();
        var last8Quarters = Enumerable.Range(0, 8)
            .Select(i => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-3 * i)))
            .ToList();
        int divQuarters = last8Quarters.Count(q => divDates.Any(d => Math.Abs(d.DayNumber - q.DayNumber) < 100));
        double? divConsistency = dividends.Count > 0 ? (double)divQuarters / 8.0 : null;

        // Dividend growth
        var sortedDivs = dividends.OrderByDescending(d => d.Date).ToList();
        double? divGrowth = null;
        if (sortedDivs.Count >= 5 && sortedDivs[0].Amount > 0 && sortedDivs[4].Amount > 0)
        {
            var g = ScoringPrimitives.Growth((double?)sortedDivs[0].Amount, (double?)sortedDivs[4].Amount);
            divGrowth = g.HasValue ? Sigmoid(g.Value, 0.05, 15) : null;
        }

        // Buyback presence and magnitude
        var recent4Q = buybacks
            .OrderByDescending(b => b.Date)
            .Take(4)
            .ToList();
        double? buybackPresence = buybacks.Count > 0 ? (recent4Q.Any(b => b.Value > 0) ? 1.0 : 0.0) : null;
        double? buybackMagnitude = null;
        if (recent4Q.Count > 0)
        {
            var totalBuyback = recent4Q.Sum(b => (double)b.Value);
            // Normalize relative to a rough market cap estimate — use sigmoid
            buybackMagnitude = totalBuyback > 0 ? Sigmoid(totalBuyback / 1e9, 0.02, 30) : 0.0;
        }

        // Equity/book metrics
        double? equityPerShare = NullSigmoid(qr?.ShareholdersEquityPerShare, 15, 0.05);
        double? tangibleBookPerShare = NullSigmoid(qr?.TangibleBookValuePerShare, 10, 0.07);
        double? netIncomePerShare = NullSigmoid(qr?.NetIncomePerShare, 3, 0.3);

        // EDGAR: Dilution rate (negative = buyback, positive = dilution)
        var em = data.EdgarMetrics;
        double? dilutionRate = em?.DilutionRate is double dr ? InverseSigmoid(dr, 0, 15) : null;

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation):
        //   DividendConsistency 0.30→0.10: confirmed negative (mono=0.25, -0.021@4w, -0.022@8w, -0.022@12w).
        //   Dividend-paying stocks underperform in this growth-stock universe — consistent across all horizons.
        //   BuybackPresence 0.23→0.35: 5.00× breakout fingerprint lift (N=895-1826) across ALL scenarios.
        //   Foundation context: buyback-active companies = management confidence + reduced float.
        //   BuybackMagnitude 0.00→0.15: activated — magnitude dimension orthogonal to binary presence.
        //   DilutionRate 0.10→0.20: dilution reduction is a positive fundamental signal.
        //   DividendGrowth 0.25→0.20: modestly reduced to fund other signals.
        return BuildSubpillar("ShareholderReturns", "Shareholder Returns", "Dividends, buybacks (5.00× breakout — dominant), share dilution, and per-share value creation. DividendConsistency reduced: confirmed inverse in growth-stock universe.", 5, [
            ("DividendYield", divYield, 0.00),
            ("DividendConsistency", divConsistency, 0.10),
            ("DividendGrowth", divGrowth, 0.20),
            ("BuybackPresence", buybackPresence, 0.35),
            ("BuybackMagnitude", buybackMagnitude, 0.15),
            ("ShareholdersEquityPerShare", equityPerShare, 0.00),
            ("TangibleBookPerShare", tangibleBookPerShare, 0.00),
            ("NetIncomePerShare", netIncomePerShare, 0.00),
            ("DilutionRate", dilutionRate, 0.20),
        ]);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // PILLAR 2 — CURRENT SIGNAL
    // ══════════════════════════════════════════════════════════════════════════

    private ScoreDimension? ComputeCurrentSignal(StockAnalysisData data)
    {
        var earningsPower = ComputeEarningsPower(data);
        var analystConsensus = ComputeAnalystConsensus(data);
        var priceTarget = ComputePriceTarget(data);
        var compositeScores = ComputeCompositeScores(data);
        var insiderPosition = ComputeInsiderPosition(data);
        var institutional = ComputeInstitutionalPositioning(data);
        var optionsFlow = ComputeOptionsFlow(data);
        var investorCrowd = ComputeInvestorCrowd(data);
        var newsSentiment = ComputeNewsSentiment(data);
        var shortInterest = ComputeShortInterest(data);
        var valuation = ComputeValuation(data);
        var technicalPosition = ComputeTechnicalPosition(data);

        // Weights revised 2026-07-13:
        //   InvestorCrowd 0.07→0.11: only STRONG-graded subpillar in signal-alpha (0.0896 median, 66.2% HitRate).
        //   compositeScores 0.08→0.06: AiScores nulled (action-1) reduces residual value.
        //   insiderPosition 0.02→0.01: weak signal-alpha across all leaves.
        //   shortInterest 0.03→0.02: weak median excess.
        return AggregateSubpillars("CurrentSignal", "Current Signal", "Today's market signals: analyst consensus, price targets, composite scores, investor crowd (STRONG-graded), sentiment, and valuation.", 1, [
            (earningsPower, 0.20),
            (analystConsensus, 0.10),
            (priceTarget, 0.10),
            (compositeScores, 0.06),
            (insiderPosition, 0.01),
            (institutional, 0.07),
            (optionsFlow, 0.07),
            (investorCrowd, 0.11),
            (newsSentiment, 0.05),
            (shortInterest, 0.02),
            (valuation, 0.10),
            (technicalPosition, 0.11),
        ]);
    }

    // ── 2.1 Analyst Consensus ────────────────────────────────────────────────

    private static ScoreDimension? ComputeAnalystConsensus(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        if (tr is null) return null;

        int allTotal = (tr.AnalystBuyCount ?? 0) + (tr.AnalystHoldCount ?? 0) + (tr.AnalystSellCount ?? 0);
        int bestTotal = (tr.BestAnalystBuyCount ?? 0) + (tr.BestAnalystHoldCount ?? 0) + (tr.BestAnalystSellCount ?? 0);

        double? allBuyDominance = allTotal > 0 ? (double)(tr.AnalystBuyCount ?? 0) / allTotal : null;
        double? bestBuyDominance = bestTotal > 0 ? (double)(tr.BestAnalystBuyCount ?? 0) / bestTotal : null;
        double? sellAbsence = allTotal > 0 ? 1.0 - (double)(tr.AnalystSellCount ?? 0) / allTotal : null;
        double? bestSellAbsence = bestTotal > 0 ? 1.0 - (double)(tr.BestAnalystSellCount ?? 0) / bestTotal : null;

        // Quality-weighted consensus from individual analyst ratings
        double? qualityWeighted = ComputeQualityWeightedConsensus(data.AnalystRatings);

        // NEW (unvalidated, pending backtest): is quality-weighted consensus itself improving?
        // Compares current 90d window vs the prior 90d window (91-180 days ago).
        double? qualityWeightedPrior = ComputeQualityWeightedConsensus(data.AnalystRatings, 180, 90);
        double? qualityWeightedDelta = qualityWeighted.HasValue && qualityWeightedPrior.HasValue
            ? Sigmoid(qualityWeighted.Value - qualityWeightedPrior.Value, 0, 3)
            : null;

        // Consensus from snapshot history (latest all-analysts)
        var latestAll = data.ConsensusHistory
            .Where(c => !c.IsTopAnalysts)
            .OrderByDescending(c => c.Date)
            .FirstOrDefault();
        double? consensusRating = latestAll is not null ? MapConsensusRating(latestAll) : null;

        // Top analysts consensus
        var latestTop = data.ConsensusHistory
            .Where(c => c.IsTopAnalysts)
            .OrderByDescending(c => c.Date)
            .FirstOrDefault();
        double? topConsensusRating = latestTop is not null ? MapConsensusRating(latestTop) : null;

        // Weights revised 2026-08-20 (skip-period leaf quintile backtest, 48K obs):
        //   QualityWeightedConsensusDelta zeroed (0.04→0.00): weak/inverted spread at all horizons
        //   (12w spread 0.0058, Q1>Q5, mono=0.75 but magnitude negligible). Not a genuine signal.
        //   BestBuyDominance restored (0.08→0.12) — budget returned since the delta leaf didn't pan out.
        return BuildSubpillar("AnalystConsensus", "Analyst Consensus", "Buy/hold/sell distribution from all and top-rated analysts, quality-weighted consensus. ConsensusDelta zeroed: confirmed weak/inverse in leaf backtest.", 0, [
            ("AllAnalystConsensus", consensusRating, 0.00),
            ("TopAnalystConsensus", topConsensusRating, 0.10),
            ("QualityWeightedConsensus", qualityWeighted, 0.30),
            ("QualityWeightedConsensusDelta", qualityWeightedDelta, 0.00),
            ("AllBuyDominance", allBuyDominance, 0.08),
            ("BestBuyDominance", bestBuyDominance, 0.12),
            ("AllSellAbsence", sellAbsence, 0.24),
            ("BestSellAbsence", bestSellAbsence, 0.16),
        ]);
    }

    // ── 2.2 Price Target ─────────────────────────────────────────────────────

    private static ScoreDimension? ComputePriceTarget(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        if (tr is null) return null;

        double? allUpside = tr.AnalystUpsidePercent.HasValue ? Sigmoid(tr.AnalystUpsidePercent.Value / 100.0, 0.15, 5) : null;
        double? bestUpside = tr.BestAnalystUpsidePercent.HasValue ? Sigmoid(tr.BestAnalystUpsidePercent.Value / 100.0, 0.15, 5) : null;

        // Highest PT upside
        double? highUpside = null;
        if (tr.AnalystHighPriceTarget.HasValue && data.LatestPrice?.Close > 0)
        {
            var upside = ((double)tr.AnalystHighPriceTarget.Value - (double)data.LatestPrice.Close) / (double)data.LatestPrice.Close;
            highUpside = Sigmoid(upside, 0.30, 3);
        }

        // PT coverage: analysts with PT vs total covering
        var recentPts = data.AnalystRatings
            .Where(a => a.PriceTarget.HasValue && a.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)))
            .ToList();
        double? ptCoverage = data.AnalystRatings.Count > 0
            ? LinearCurve((double)recentPts.Count / Math.Max(1, data.AnalystRatings.Count(a => a.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)))), 0.3, 1.0)
            : null;

        // PT convergence (1 - CoV of recent PTs)
        double? ptConvergence = null;
        if (recentPts.Count >= 3)
        {
            var pts = recentPts.Select(a => (double)a.PriceTarget!.Value).ToList();
            var avg = pts.Average();
            if (avg > 0)
            {
                var stdDev = Math.Sqrt(pts.Average(p => (p - avg) * (p - avg)));
                ptConvergence = 1.0 - Math.Clamp(stdDev / avg, 0, 0.5) / 0.5;
            }
        }

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation):
        //   AvgPriceTargetUpside 0.00: confirmed strongly inverse (mono=0.25, spread=-0.027@4w, -0.052@8w, -0.073@12w).
        //   TopAnalystPTUpside 0.25→0.00: negative at 4w (-0.037, mono=0.50) and 8w (-0.030, mono=0.25).
        //   High PT upside = highly speculative / lagging consensus — markets have already moved.
        //   HighestPTUpside 0.15→0.20: negative at 4w/8w but positive mono=1.00 at 12w+. Keep for longer-window signal.
        //   PTCoverage 0.20→0.45: best all-horizon performer (mono=0.75 at all, 0.012@4w, 0.023@8w, 0.030@12w).
        //   PTConvergence 0.00→0.35: activated — mono=0.75 at every horizon (0.016@4w, 0.028@8w, 0.040@12w).
        //   Convergence = analysts agree on a PT = confidence in the number.
        return BuildSubpillar("PriceTarget", "Price Target", "PT coverage breadth (dominant), PT convergence (activated — mono=0.75 all horizons), and highest PT upside (12w+ signal). All upside leaves zeroed: confirmed inverse.", 1, [
            ("AvgPriceTargetUpside", allUpside, 0.00),
            ("TopAnalystPTUpside", bestUpside, 0.00),
            ("HighestPTUpside", highUpside, 0.20),
            ("PTCoverage", ptCoverage, 0.45),
            ("PTConvergence", ptConvergence, 0.35),
        ]);
    }

    // ── 2.3 Composite Scores ─────────────────────────────────────────────────

    private static ScoreDimension? ComputeCompositeScores(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        var z = data.LatestZacks;

        double? smartScore = tr?.SmartScore.HasValue == true ? Math.Clamp((tr.SmartScore.Value - 1) / 9.0, 0, 1) : null;
        double? zacksRank = z?.ZacksRank is byte rank and > 0 and <= 5 ? (5.0 - rank) / 4.0 : null;

        // AiScore/AiFinancialScore/AiTechnicalScore/AiValuationScore: weight=0, values nulled.
        // These sub-scores are derived from SmartScore (redundant) and saturate at 100 for ~93% of
        // the TipRanks universe, producing 5.00× false LevelLift in BreakoutFingerprintEngine CSVs.
        // Keeping them as non-null polluted availability counts and masked genuinely discriminating leaves.
        return BuildSubpillar("CompositeScores", "Composite Scores", "Third-party composite ratings: TipRanks SmartScore and Zacks Rank — proven monotonic predictors.", 2, [
            ("SmartScore", smartScore, 0.45),
            ("AiScore", null, 0.00),
            ("ZacksRank", zacksRank, 0.55),
            ("AiFinancialScore", null, 0.00),
            ("AiTechnicalScore", null, 0.00),
            ("AiValuationScore", null, 0.00),
        ]);
    }

    // ── 2.4 Insider Position ─────────────────────────────────────────────────

    private static ScoreDimension? ComputeInsiderPosition(StockAnalysisData data)
    {
        var monthlies = data.InsiderMonthlySummaries
            .OrderByDescending(m => m.Date)
            .Take(3)
            .ToList();

        if (monthlies.Count == 0 && data.LatestTipRanks is null) return null;

        var tr = data.LatestTipRanks;

        // Net buy/sell ratio from monthly summaries
        int totalBuy = monthlies.Sum(m => m.BuyCount);
        int totalSell = monthlies.Sum(m => m.SellCount);
        double? netBuySellRatio = totalBuy + totalSell > 0 ? (double)totalBuy / (totalBuy + totalSell) : null;

        // Informative insider ratio
        int infBuy = monthlies.Sum(m => m.InformativeBuyCount);
        int infSell = monthlies.Sum(m => m.InformativeSellCount);
        double? informativeRatio = infBuy + infSell > 0 ? (double)infBuy / (infBuy + infSell) : null;

        // Dollar magnitude
        long buyAmt = monthlies.Sum(m => m.BuyAmount);
        long sellAmt = monthlies.Sum(m => m.SellAmount);
        double? dollarMagnitude = buyAmt + sellAmt > 0 ? (double)buyAmt / (buyAmt + sellAmt) : null;

        // Recent action (any buy in last 30 days)
        var recent30 = data.InsiderTransactions
            .Where(t => t.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .ToList();
        double? recentBuy = data.InsiderTransactions.Count > 0
            ? (recent30.Any(t => t.TransactionType.Contains("Buy", StringComparison.OrdinalIgnoreCase)) ? 1.0 : 0.0)
            : null;

        // Insider consensus (distinct insiders buying vs selling in 90d)
        var last90 = data.InsiderTransactions
            .Where(t => t.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)))
            .ToList();
        var buyers = last90.Where(t => t.TransactionType.Contains("Buy", StringComparison.OrdinalIgnoreCase)).Select(t => t.InsiderName).Distinct().Count();
        var sellers = last90.Where(t => t.TransactionType.Contains("Sell", StringComparison.OrdinalIgnoreCase)).Select(t => t.InsiderName).Distinct().Count();
        double? insiderConsensus = buyers + sellers > 0 ? (double)buyers / (buyers + sellers) : null;

        // Fallback from TipRanksRating if no monthly data
        double? trBuyRatio = null;
        if (tr?.InsiderBuyCount3M is int b3 && tr?.InsiderSellCount3M is int s3 && b3 + s3 > 0)
            trBuyRatio = (double)b3 / (b3 + s3);

        return BuildSubpillar("InsiderPosition", "Insider Position", "Net insider buying vs selling, informative transactions, dollar magnitude, and recent activity.", 3, [
            ("NetBuySellRatio3M", netBuySellRatio ?? trBuyRatio, 0.00),
            ("InformativeBuyRatio", informativeRatio, 0.00),
            ("BuyDollarMagnitude", dollarMagnitude, 0.00),
            ("RecentInsiderBuy30D", recentBuy, 0.00),
            ("InsiderConsensus90D", insiderConsensus, 0.00),
            ("InsiderBuyersCount90D", buyers + sellers > 0 ? LinearCurve(buyers, 0, 5) : null, 0.15),
        ]);
    }

    // ── 2.5 Institutional Positioning ────────────────────────────────────────

    private static ScoreDimension? ComputeInstitutionalPositioning(StockAnalysisData data)
    {
        var hf = data.HedgeFundTrend.OrderByDescending(h => h.Date).ToList();
        if (hf.Count == 0) return null;

        var latest = hf[0];
        double? holderCount = latest.TotalHolders.HasValue ? Sigmoid(latest.TotalHolders.Value, 50, 0.03) : null;
        double? holdersChange = latest.HoldersChange.HasValue ? Sigmoid(latest.HoldersChange.Value, 0, 0.1) : null;
        double? sharesChange = latest.TotalShares > 0 && latest.SharesChange.HasValue
            ? Sigmoid((double)latest.SharesChange.Value / latest.TotalShares.Value, 0, 5)
            : null;

        // Buyback support: binary — company actively repurchasing in last 4 quarters or not.
        // Backtest: +4.94% delta spread @12w. Clean signal — buybacks = management confidence + supply reduction.
        var recentBuybacks = data.Buybacks.OrderByDescending(b => b.Date).Take(4).ToList();
        double? buybackSupport = data.Buybacks.Count > 0
            ? (recentBuybacks.Any(b => b.Value > 0) ? 1.0 : 0.0)
            : null;

        // HedgeFundSharesChange: quarterly net share count change from 13F filings.
        // Backtest: -3.52% @4w, -3.21% @8w (N=12,177). 13F filings are 45 days old on publication —
        // the market has already priced in the move. Net change is a lagging indicator, not a forward signal.
        // Weight = 0.00. HolderCount and NetAccumulation absorb proportionally via auto-renorm.

        return BuildSubpillar("InstitutionalPositioning", "Institutional Positioning",
            "Hedge fund holder count (how many funds own it) and net accumulation (are funds adding or leaving) are the valid signals here. " +
            "SharesChange is zeroed — 13F filings lag 45 days, the market has already moved. " +
            "BuybackSupport: binary, +4.94% delta spread @12w — management buying back = confidence + reduced float.", 4, [
            // Weights revised 2026-06-02:
            // BuybackSupport: +3.67% Q1 spread @4w (Level AND Delta4w), 75% mono, N=17K. Better than ZacksRank.
            // Raised 0.15→0.25. HolderCount 0.45→0.40, NetAccumulation 0.30→0.25.
            ("HedgeFundHolderCount", holderCount, 0.40),
            ("HedgeFundNetAccumulation", holdersChange, 0.25),
            ("HedgeFundSharesChange", sharesChange, 0.00),
            ("BuybackSupport", buybackSupport, 0.25),
        ]);
    }

    // ── 2.5b Options Flow ────────────────────────────────────────────────────

    private static ScoreDimension? ComputeOptionsFlow(StockAnalysisData data)
    {
        var options = data.OptionsFlow.OrderByDescending(o => o.Date).ToList();
        if (options.Count == 0) return null;

        var latest = options[0];
        double? pcr = latest.PutCallRatio.HasValue ? InverseSigmoid(latest.PutCallRatio.Value, 0.7, 5) : null;

        // IV level (lower = less fear)
        double? ivLevel = latest.ImpliedVolatility.HasValue ? InverseSigmoid(latest.ImpliedVolatility.Value, 0.30, 8) : null;

        // Call dominance
        double? callDominance = null;
        if (latest.CallVolume > 0 || latest.PutVolume > 0)
        {
            var total = (latest.CallVolume ?? 0) + (latest.PutVolume ?? 0);
            callDominance = total > 0 ? (double)(latest.CallVolume ?? 0) / total : null;
        }

        return BuildSubpillar("OptionsFlow", "Options Flow", "Put/call ratio, implied volatility level, and call vs put volume dominance.", 5, [
            ("PutCallRatio", pcr, 0.45),
            ("ImpliedVolatility", ivLevel, 0.10),
            ("CallDominance", callDominance, 0.45),
        ]);
    }

    // ── 2.5c Investor Crowd ──────────────────────────────────────────────────

    private static ScoreDimension? ComputeInvestorCrowd(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        if (tr is null) return null;

        double? investorScore = tr.InvestorScore.HasValue ? LinearCurve(tr.InvestorScore.Value, 0, 100) : null;
        double? change7d = tr.InvestorChange7Days.HasValue ? Sigmoid(tr.InvestorChange7Days.Value, 0, 2) : null;
        double? change30d = tr.InvestorChange30Days.HasValue ? Sigmoid(tr.InvestorChange30Days.Value, 0, 1) : null;
        // Log-scale investor holding: raw count is log-distributed (100 → 500K).
        // Linear sigmoid on a log-distributed variable creates a bucket at the low end.
        // Log10 transform: 100→2.0, 1K→3.0, 10K→4.0, 50K→4.7, 200K→5.3.
        // Sigmoid(log10, midpoint=4.2, steepness=2.0) → 100→0.04, 1K→0.18, 10K→0.46, 50K→0.71, 200K→0.91.
        double? holding = tr.InvestorHolding is > 0
            ? Sigmoid(Math.Log10(tr.InvestorHolding.Value), 4.2, 2.0)
            : null;

        return BuildSubpillar("InvestorCrowd", "Investor Crowd", "TipRanks retail investor sentiment score, 7-day and 30-day investor flow changes.", 6, [
            ("InvestorScore", investorScore, 0.10),
            ("InvestorChange7D", change7d, 0.05),
            ("InvestorChange30D", change30d, 0.15),
            ("InvestorHolding", holding, 0.80),
        ]);
    }

    // ── 2.6 News & Media Sentiment ───────────────────────────────────────────

    private static ScoreDimension? ComputeNewsSentiment(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        var media = data.MediaCoverages.OrderByDescending(m => m.Date).ToList();
        var bloggers = data.BloggerPosts;

        // TipRanks news sentiment
        double? newsSentiment = tr?.NewsSentimentScore.HasValue == true ? Sigmoid(tr.NewsSentimentScore.Value, 0.5, 5) : null;
        double? newsBuzz = tr?.NewsBuzzRatio.HasValue == true ? Sigmoid(tr.NewsBuzzRatio.Value, 1.0, 2) : null;

        // Media coverage bullish ratio
        double? mediaBullish = null;
        double? mediaBearishAbsence = null;
        if (media.Count > 0)
        {
            var recent = media.Take(5).ToList();
            int totalMedia = recent.Sum(m => m.BuyCount + m.NeutralCount + m.SellCount);
            if (totalMedia > 0)
            {
                mediaBullish = (double)recent.Sum(m => m.BuyCount) / totalMedia;
                mediaBearishAbsence = 1.0 - (double)recent.Sum(m => m.SellCount) / totalMedia;
            }
        }

        // Blogger metrics
        double? bloggerBullish = tr?.BloggerRatioPositive;
        var recentBloggers = bloggers.Where(b => b.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30))).ToList();
        double? bloggerQualityWeighted = ComputeBloggerQualityWeighted(recentBloggers);
        double? bloggerConviction = ComputeBloggerConviction(recentBloggers);

        // F27.9 Buzz-Sentiment Divergence: high buzz + neutral/low sentiment = pre-breakout accumulation
        // When buzz is elevated (>1.0 ratio) but sentiment is neutral (0.3–0.6), institutions are building positions
        // before the narrative turns bullish. Score: buzz level × (1 - |sentiment - 0.5|)
        double? buzzSentimentDivergence = null;
        if (tr?.NewsBuzzRatio is > 0.5 && tr.NewsSentimentScore.HasValue)
        {
            var buzzStrength = Math.Min(tr.NewsBuzzRatio.Value / 2.0, 1.0); // 0→0, 2→1
            var sentimentNeutrality = 1.0 - Math.Abs(tr.NewsSentimentScore.Value - 0.45) * 2.5; // peaks at 0.45
            buzzSentimentDivergence = Math.Max(0, buzzStrength * Math.Max(0, sentimentNeutrality));
        }

        return BuildSubpillar("NewsSentiment", "News & Media Sentiment", "Media bullish ratio (strongest short-term signal), news sentiment, buzz-divergence pre-breakout, and blogger conviction.", 7, [
            ("NewsSentimentScore", newsSentiment, 0.14),
            ("NewsBuzzRatio", newsBuzz, 0.00),
            ("BuzzSentimentDivergence", buzzSentimentDivergence, 0.12),
            ("MediaBullishRatio", mediaBullish, 0.36),
            ("MediaBearishAbsence", mediaBearishAbsence, 0.10),
            ("BloggerBullishRatio", bloggerBullish, 0.13),
            ("BloggerQualityWeighted", bloggerQualityWeighted, 0.00),
            ("BloggerConviction", bloggerConviction, 0.15),
        ]);
    }

    // ── 2.7 Short Interest (Risk — inverse) ──────────────────────────────────

    private static ScoreDimension? ComputeShortInterest(StockAnalysisData data)
    {
        var finra = data.LatestFinraShortInterest;
        var finviz = data.LatestFinviz;
        var svd = data.ShortVolumeDaily.OrderByDescending(s => s.Date).ToList();

        double? shortFloat = null;
        if (finviz?.ShortFloat.HasValue == true)
            shortFloat = InverseSigmoid(finviz.ShortFloat.Value, 10, 0.3);
        else if (data.LatestTipRanks?.ShortInterestPercent is decimal sip)
            shortFloat = InverseSigmoid((double)sip, 10, 0.3);

        double? daysToCover = finra?.DaysToCoverQuantity is decimal dtc ? InverseSigmoid((double)dtc, 3, 1.0) : null;

        double? shortVolumeRatio = null;
        if (svd.Count >= 5)
        {
            var avg5 = svd.Take(5).Average(s => (double)s.ShortVolumeRatio);
            shortVolumeRatio = InverseSigmoid(avg5, 0.40, 8);
        }

        return BuildSubpillar("ShortInterest", "Short Interest", "Short float percentage, days to cover, and daily short volume ratio — lower is better.", 8, [
            ("ShortFloat", shortFloat, 0.50),
            ("DaysToCover", daysToCover, 0.40),
            ("ShortVolumeRatio5D", shortVolumeRatio, 0.10),
        ]);
    }

    // ── 2.8 Valuation Attractiveness ─────────────────────────────────────────

    private static ScoreDimension? ComputeValuation(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var tr = data.LatestTipRanks;
        var qr = GetLatestQuarterlyRatio(data);

        // Lower P/E = more attractive
        double? pe = null;
        if (finviz?.PeRatio.HasValue == true && finviz.PeRatio > 0)
            pe = InverseSigmoid((double)finviz.PeRatio.Value, 20, 0.1);
        else if (tr?.Pe.HasValue == true && tr.Pe > 0)
            pe = InverseSigmoid(tr.Pe.Value, 20, 0.1);

        double? forwardPe = finviz?.ForwardPeRatio.HasValue == true && finviz.ForwardPeRatio > 0
            ? InverseSigmoid((double)finviz.ForwardPeRatio.Value, 18, 0.12)
            : null;

        double? peg = null;
        if (finviz?.PegRatio.HasValue == true && finviz.PegRatio > 0)
            peg = InverseSigmoid((double)finviz.PegRatio.Value, 1.0, 2);
        else if (data.CoalescedPegRatio.HasValue && data.CoalescedPegRatio > 0)
            peg = InverseSigmoid(data.CoalescedPegRatio.Value, 1.0, 2);

        double? priceToSales = finviz?.PriceToSales.HasValue == true
            ? InverseSigmoid((double)finviz.PriceToSales.Value, 5, 0.4)
            : (tr?.PriceToSales.HasValue == true ? InverseSigmoid(tr.PriceToSales.Value, 5, 0.4) : null);

        double? priceToBook = finviz?.PriceToBook.HasValue == true
            ? InverseSigmoid((double)finviz.PriceToBook.Value, 3, 0.5)
            : (tr?.PriceToBook.HasValue == true ? InverseSigmoid(tr.PriceToBook.Value, 3, 0.5) : null);

        double? priceToFcf = tr?.PriceFreeCashFlowRatio.HasValue == true
            ? InverseSigmoid(tr.PriceFreeCashFlowRatio.Value, 20, 0.08)
            : (qr?.PriceToFreeCashFlowRatio.HasValue == true ? InverseSigmoid(qr.PriceToFreeCashFlowRatio.Value, 20, 0.08) : null);

        double? evToEbitda = qr?.EvToEbitda.HasValue == true
            ? InverseSigmoid(qr.EvToEbitda.Value, 12, 0.15)
            : null;

        double? earningsYield = qr?.EarningsYield.HasValue == true
            ? Sigmoid(qr.EarningsYield.Value, 0.05, 15)
            : null;

        // All traditional valuation multiples are confirmed inverse in the growth-stock universe
        // (quintile analysis 31-5-2026, 157K obs): PegRatio -5.88% @12w, PriceToSales -8.75% @12w,
        // PriceToBook -11.43% @12w, EvToEbitda confirmed inverse, PriceToFcf confirmed inverse.
        // High-multiple growth stocks are the outperformers — low multiples = value traps or declining businesses.
        // All leaves zeroed → sub-pillar returns null → auto-renormalized out of CurrentSignal.
        return BuildSubpillar("Valuation", "Valuation Attractiveness", "All multiples zeroed: confirmed inverse signals in growth universe (157K obs, 31-5-2026). Sub-pillar disabled.", 9, [
            ("PeAttractiveness", pe, 0.00),
            ("ForwardPeAttractiveness", forwardPe, 0.00),
            ("PegRatio", peg, 0.00),
            ("PriceToSales", priceToSales, 0.00),
            ("PriceToBook", priceToBook, 0.00),
            ("PriceToFcf", priceToFcf, 0.00),
            ("EvToEbitda", evToEbitda, 0.00),
            ("EarningsYield", earningsYield, 0.00),
        ]);
    }

    // ── 2.9 Technical Position ───────────────────────────────────────────────

    private static ScoreDimension? ComputeTechnicalPosition(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var tr = data.LatestTipRanks;

        // SMA distances (Finviz stores as %, e.g., 5.0 = 5% above SMA)
        double? sma20 = finviz?.Sma20Distance.HasValue == true ? Sigmoid(finviz.Sma20Distance.Value, 0, 0.3) : null;
        double? sma50 = finviz?.Sma50Distance.HasValue == true ? Sigmoid(finviz.Sma50Distance.Value, 0, 0.2) : null;
        double? sma200 = finviz?.Sma200Distance.HasValue == true ? Sigmoid(finviz.Sma200Distance.Value, 0, 0.1) : null;

        // RSI: sweet spot around 50-70
        double? rsi = finviz?.Rsi14.HasValue == true ? RsiCurve(finviz.Rsi14.Value) : (tr?.TechnicalRsi14.HasValue == true ? RsiCurve(tr.TechnicalRsi14.Value) : null);

        // 52-week range position
        double? range52w = null;
        if (finviz?.FiftyTwoWeekHigh.HasValue == true && finviz?.FiftyTwoWeekLow.HasValue == true && finviz.Price.HasValue)
        {
            var high = (double)finviz.FiftyTwoWeekHigh.Value;
            var low = (double)finviz.FiftyTwoWeekLow.Value;
            if (high > low)
                range52w = ((double)finviz.Price.Value - low) / (high - low);
        }

        // Volume vs average
        double? relVol = finviz?.RelativeVolume.HasValue == true ? Sigmoid(finviz.RelativeVolume.Value, 1.0, 2) : null;

        return BuildSubpillar("TechnicalPosition", "Technical Position", "Price vs moving averages (SMA 20/50/200), RSI, 52-week range position, and relative volume.", 10, [
            ("PriceVsSma20", sma20, 0.15),
            ("PriceVsSma50", sma50, 0.18),
            ("PriceVsSma200", sma200, 0.18),
            ("RsiPosition", rsi, 0.18),
            ("FiftyTwoWeekRangePosition", range52w, 0.16),
            ("VolumeVsAverage", relVol, 0.15),
        ]);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // PILLAR 3 — SIGNAL MOMENTUM
    // ══════════════════════════════════════════════════════════════════════════

    private ScoreDimension? ComputeSignalMomentum(StockAnalysisData data)
    {
        var consensusMomentum = ComputeConsensusMomentum(data);
        var ptMomentum = ComputePriceTargetMomentum(data);
        var scoreMomentum = ComputeScoreMomentum(data);
        var insiderMomentum = ComputeInsiderMomentum(data);
        var institutionalMomentum = ComputeInstitutionalMomentum(data);
        var optionsMomentum = ComputeOptionsMomentum(data);
        var sentimentMomentum = ComputeSentimentMomentum(data);
        var shortMomentum = ComputeShortMomentum(data);
        var priceMomentum = ComputePriceMomentum(data);
        var earningsMomentum = ComputeEarningsMomentum(data);
        var valuationMomentum = ComputeValuationMomentum(data);
        var volumeAccumulation = ComputeVolumeAccumulation(data);
        var breakoutReadiness = ComputeBreakoutReadiness(data);
        var preEarningsVolume = ComputePreEarningsVolumeAnomaly(data);

        // Sub-pillar weights revised 2026-07-09:
        //   ConsensusMomentum: SellDeclineTrend 4.41–4.62× breakout lift across all weekly/streak variants.
        //   Raised 0.09→0.11.
        //   EarningsMomentum: BeatStreak 5.00× lift in every breakout scenario (max lift). Raised 0.15→0.17.
        //   PriceTargetMomentum: absorbs both increases; reduced 0.17→0.13. PTRaiseRatio remains the
        //   dominant leaf (0.40) so the subpillar retains its directional character.
        // Weights revised 2026-07-13:
        //   PreEarningsVolume 0.05→0.01: signal-alpha grade INSUFFICIENT DATA (2 weeks only).
        //   Re-checked 2026-08-20 (retroactive data-sufficiency audit, ADR-003): still only 40-81
        //   observations with erratic/flipping quintile results — cage at 0.01 remains correct.
        //   ValuationMomentum 0.04→0.02: signal-alpha grade INSUFFICIENT DATA (2 weeks only).
        //   Freed 0.06 → priceMomentum 0.12→0.16 (top SkipPeriod subpillar at #3-6 leaves).
        //   breakoutReadiness 0.07→0.09 (ConsolidationSqueeze 0.0027 median, decent BreakoutReadiness subpillar alpha).
        return AggregateSubpillars("SignalMomentum", "Signal Momentum", "Rate of change across all signals: are analysts, insiders, and the market getting more or less bullish?", 2, [
            (consensusMomentum, 0.11),
            (ptMomentum, 0.13),
            (scoreMomentum, 0.07),
            (insiderMomentum, 0.05),
            (institutionalMomentum, 0.04),
            (optionsMomentum, 0.03),
            (sentimentMomentum, 0.05),
            (shortMomentum, 0.05),
            (priceMomentum, 0.16),
            (earningsMomentum, 0.17),
            (valuationMomentum, 0.02),
            (volumeAccumulation, 0.02),
            (breakoutReadiness, 0.09),
            (preEarningsVolume, 0.01),
        ]);
    }

    // ── 3.1 Consensus Momentum ───────────────────────────────────────────────

    private static ScoreDimension? ComputeConsensusMomentum(StockAnalysisData data)
    {
        var allConsensus = data.ConsensusHistory
            .Where(c => !c.IsTopAnalysts)
            .OrderByDescending(c => c.Date)
            .Take(10)
            .ToList();
        var topConsensus = data.ConsensusHistory
            .Where(c => c.IsTopAnalysts)
            .OrderByDescending(c => c.Date)
            .Take(10)
            .ToList();

        if (allConsensus.Count < 2) return null;

        double? allBuyTrend = ComputeRatioTrend(allConsensus, c => (double)c.BuyCount / Math.Max(1, c.BuyCount + c.HoldCount + c.SellCount));
        double? topBuyTrend = topConsensus.Count >= 2 ? ComputeRatioTrend(topConsensus, c => (double)c.BuyCount / Math.Max(1, c.BuyCount + c.HoldCount + c.SellCount)) : null;
        double? sellDecline = ComputeRatioTrend(allConsensus, c => 1.0 - (double)c.SellCount / Math.Max(1, c.BuyCount + c.HoldCount + c.SellCount));

        // Upgrade/downgrade momentum from analyst ratings
        var recent90 = data.AnalystRatings.Where(a => a.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90))).ToList();
        int upgrades = recent90.Count(a => a.Action?.Contains("Upgrade", StringComparison.OrdinalIgnoreCase) == true);
        int downgrades = recent90.Count(a => a.Action?.Contains("Downgrade", StringComparison.OrdinalIgnoreCase) == true);
        double? upgradeRatio = upgrades + downgrades > 0 ? (double)upgrades / (upgrades + downgrades) : null;

        // ── Weekly buy-count delta leaves (latest vs immediate prior snapshot) ──
        // Weighted 0; pending dedicated backtest. Evidence: PTCoverage +2.55% Q1 spread.
        var trHistory = data.TipRanksRatingHistory;
        double? allBuyCountWeeklyDelta = null;
        double? bestBuyCountWeeklyDelta = null;
        if (trHistory.Count >= 2)
        {
            var trLatest = trHistory[0];
            var trPrior = trHistory[1];
            if (trLatest.AnalystBuyCount.HasValue && trPrior.AnalystBuyCount.HasValue)
            {
                var delta = trLatest.AnalystBuyCount.Value - trPrior.AnalystBuyCount.Value;
                var totalAnalysts = Math.Max(1, trLatest.AnalystBuyCount.Value + (trLatest.AnalystHoldCount ?? 0) + (trLatest.AnalystSellCount ?? 0));
                // Coverage multiplier: a 1/1 buy is far less convincing than 9/10 buys.
                // Below 5 analysts: step-down penalty per analyst missing.
                var coverageMultiplier = CoverageMultiplier(totalAnalysts, threshold: 5);
                allBuyCountWeeklyDelta = Sigmoid((double)delta / totalAnalysts, 0, 5) * coverageMultiplier;
            }
            if (trLatest.BestAnalystBuyCount.HasValue && trPrior.BestAnalystBuyCount.HasValue)
            {
                var delta = trLatest.BestAnalystBuyCount.Value - trPrior.BestAnalystBuyCount.Value;
                var totalBest = Math.Max(1, trLatest.BestAnalystBuyCount.Value + (trLatest.BestAnalystHoldCount ?? 0) + (trLatest.BestAnalystSellCount ?? 0));
                // Best analysts: threshold lower (3) as top analysts are fewer by nature.
                var coverageMultiplier = CoverageMultiplier(totalBest, threshold: 3);
                bestBuyCountWeeklyDelta = Sigmoid((double)delta / totalBest, 0, 5) * coverageMultiplier;
            }
        }

        // Weights revised 2026-07-13 (SkipPeriod post-recalculation):
        //   SellDeclineTrend: breakout affinity was 4.4-4.6× but SkipPeriod confirms inverse at EVERY
        //   horizon (spread: -0.009 to -0.027 @4-28w, monotonicity 0.25). Quality-stock characteristic, not causal.
        //   AllBuyTrend 0.20→0.35 and TopBuyTrend 0.20→0.30: positive in signal-alpha at all windows.
        // Weights revised 2026-08-11:
        //   SellDeclineTrend 0.10→0.00: still negative at -0.009@4w, -0.016@8w (mono=0.25). Zero it completely.
        //   AllBuyTrend 0.35→0.45: absorbs freed budget. Strongest ConsensusMomentum leaf.
        return BuildSubpillar("ConsensusMomentum", "Consensus Momentum", "Trend in all-analyst (dominant) and top-analyst buy ratios, upgrade-to-downgrade ratio. SellDeclineTrend fully zeroed: confirmed inverse in SkipPeriod at all horizons.", 0, [
            ("AllBuyTrend", allBuyTrend, 0.45),
            ("TopBuyTrend", topBuyTrend, 0.30),
            ("SellDeclineTrend", sellDecline, 0.00),
            ("UpgradeRatio90D", upgradeRatio, 0.25),
            ("AllBuyCountWeeklyDelta", allBuyCountWeeklyDelta, 0.00),
            ("BestBuyCountWeeklyDelta", bestBuyCountWeeklyDelta, 0.00),
        ]);
    }

    // ── 3.2 Price Target Momentum ────────────────────────────────────────────

    private static ScoreDimension? ComputePriceTargetMomentum(StockAnalysisData data)
    {
        var trHistory = data.TipRanksRatingHistory;
        if (trHistory.Count < 2) return null;

        var latest = trHistory[0];
        var prior = trHistory[^1];

        // PT delta
        double? ptDelta = null;
        if (latest.AnalystPriceTarget.HasValue && prior.AnalystPriceTarget.HasValue && prior.AnalystPriceTarget > 0)
        {
            var change = (double)(latest.AnalystPriceTarget.Value - prior.AnalystPriceTarget.Value) / (double)prior.AnalystPriceTarget.Value;
            ptDelta = Sigmoid(change, 0, 5);
        }

        // Best analyst PT delta
        double? bestPtDelta = null;
        if (latest.BestAnalystPriceTarget.HasValue && prior.BestAnalystPriceTarget.HasValue && prior.BestAnalystPriceTarget > 0)
        {
            var change = (double)(latest.BestAnalystPriceTarget.Value - prior.BestAnalystPriceTarget.Value) / (double)prior.BestAnalystPriceTarget.Value;
            bestPtDelta = Sigmoid(change, 0, 5);
        }

        // Upside improvement
        double? upsideDelta = null;
        if (latest.AnalystUpsidePercent.HasValue && prior.AnalystUpsidePercent.HasValue)
        {
            var change = latest.AnalystUpsidePercent.Value - prior.AnalystUpsidePercent.Value;
            upsideDelta = Sigmoid(change / 100.0, 0, 5);
        }

        // Recent PT raises count
        var recentRatings = data.AnalystRatings
            .Where(a => a.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)) && a.PriceTarget.HasValue && a.PreviousPriceTarget.HasValue)
            .ToList();
        int raises = recentRatings.Count(a => a.PriceTarget > a.PreviousPriceTarget);
        int cuts = recentRatings.Count(a => a.PriceTarget < a.PreviousPriceTarget);
        double? raiseRatio = raises + cuts > 0 ? (double)raises / (raises + cuts) : null;

        // Weights revised 2026-06-02:
        //   UpsideImprovement: AvgPriceTargetUpside Level is INVERSE (-2.6% Q1 spread). The *delta* of upside
        //   is marginally positive (+1.8%). Lowered 0.35→0.20 to prevent contamination.
        //   PTRaiseRatio30D: captures the proportion of recent PT actions that are raises — maps to PTCoverage
        //   (+2.54% Q1 spread, 75% mono). Raised 0.30→0.40 as the leading leaf.
        //   BestPTDelta: best-analyst PT change, clean directional signal. Raised 0.25→0.30.
        return BuildSubpillar("PriceTargetMomentum", "Price Target Momentum", "Change in consensus and best-analyst price targets, PT raise ratio (leading — PTCoverage proxy), and upside improvement (supporting).", 1, [
            ("PTDelta", ptDelta, 0.10),
            ("BestPTDelta", bestPtDelta, 0.30),
            ("UpsideImprovement", upsideDelta, 0.20),
            ("PTRaiseRatio30D", raiseRatio, 0.40),
        ]);
    }

    // ── 3.3 Score Momentum ───────────────────────────────────────────────────

    private static ScoreDimension? ComputeScoreMomentum(StockAnalysisData data)
    {
        var trHistory = data.TipRanksRatingHistory;
        if (trHistory.Count < 2) return null;

        var latest = trHistory[0];
        var prior = trHistory[^1];
        var immediatePrior = trHistory[1]; // one snapshot back — week-over-week baseline

        double? smartDelta = latest.SmartScore.HasValue && prior.SmartScore.HasValue
            ? Sigmoid((latest.SmartScore.Value - prior.SmartScore.Value) / 9.0, 0, 10) : null;
        double? aiDelta = latest.AiScore.HasValue && prior.AiScore.HasValue
            ? Sigmoid((latest.AiScore.Value - prior.AiScore.Value) / 9.0, 0, 10) : null;

        // Zacks rank shift
        var zHistory = data.ZacksRatingHistory;
        double? zacksDelta = null;
        if (zHistory.Count >= 2 && zHistory[0].ZacksRank.HasValue && zHistory[^1].ZacksRank.HasValue)
        {
            // Lower Zacks = better, so inversion: (old - new) / 4
            zacksDelta = Sigmoid((zHistory[^1].ZacksRank!.Value - zHistory[0].ZacksRank!.Value) / 4.0, 0, 5);
        }

        // Technical score delta
        double? techDelta = latest.TechnicalScore.HasValue && prior.TechnicalScore.HasValue
            ? Sigmoid((latest.TechnicalScore.Value - prior.TechnicalScore.Value) / 10.0, 0, 5) : null;

        // ── Weekly delta leaves (latest vs immediate prior — Monday-over-Monday baseline) ──
        // Weighted 0 for now; pending dedicated backtest run.
        // Evidence basis: SmartScore +7.78% Q1 8w spread, ZacksRank +4.70% Q1 8w spread.
        //
        // Formula: delta × level bonus so a 7→9 lift scores better than 8→9.
        // Peak-discount: if the score was recently higher (e.g. 10→7→9), the +2 delta is partially a
        // recovery, not a breakout. Discount proportionally to how far below the window peak we still are.
        // A score at its all-time-window high gets multiplier 1.0; 20% below peak → multiplier ~0.8.
        double? smartWeeklyDelta = null;
        if (latest.SmartScore.HasValue && immediatePrior.SmartScore.HasValue)
        {
            var delta = latest.SmartScore.Value - immediatePrior.SmartScore.Value;
            var levelBonus = latest.SmartScore.Value / 9.0;
            var windowPeak = trHistory.Where(t => t.SmartScore.HasValue).Max(t => t.SmartScore!.Value);
            // Recovery discount: 0 when fully recovered to peak, up to 0.5 when 5+ points below peak
            var recoveryDiscount = windowPeak > 0 ? Math.Min(0.5, (windowPeak - latest.SmartScore.Value) / (double)windowPeak) : 0;
            var peakMultiplier = 1.0 - recoveryDiscount;
            smartWeeklyDelta = delta > 0
                ? Sigmoid(delta * levelBonus / 9.0, 0, 3) * peakMultiplier
                : Sigmoid(delta / 9.0, 0, 5);
        }

        double? zacksWeeklyDelta = null;
        if (zHistory.Count >= 2 && zHistory[0].ZacksRank.HasValue && zHistory[1].ZacksRank.HasValue)
        {
            var delta = zHistory[1].ZacksRank!.Value - zHistory[0].ZacksRank!.Value; // positive = improved (lower rank)
            var levelBonus = (6 - zHistory[0].ZacksRank!.Value) / 4.0;
            // Zacks: lower = better; worst recent rank = peak of improvement potential
            var windowBestRank = zHistory.Where(z => z.ZacksRank.HasValue).Min(z => z.ZacksRank!.Value);
            // Discount if we're not yet back at the best recent rank
            var recoveryDiscount = windowBestRank < zHistory[0].ZacksRank!.Value
                ? Math.Min(0.5, (zHistory[0].ZacksRank!.Value - windowBestRank) / 4.0)
                : 0.0;
            var peakMultiplier = 1.0 - recoveryDiscount;
            zacksWeeklyDelta = delta > 0
                ? Sigmoid(delta * levelBonus / 4.0, 0, 3) * peakMultiplier
                : Sigmoid(delta / 4.0, 0, 5);
        }

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation):
        //   SmartScoreDelta 0.00→0.20: confirmed strong — mono=1.00 at 4w AND 8w (0.029@4w, 0.063@8w, 0.057@12w).
        //   ZacksRankDelta 0.00→0.10: positive at all horizons (0.013@4w mono=0.75, 0.028@8w, 0.045@12w).
        //   SmartScoreWeeklyDelta 0.50→0.30: quintile spread only 0.009@4w Level — breakout fingerprint
        //   (4.5–5.0× lift, N=32–230) confirms it's a characteristic, not a graded ranking signal.
        //   ZacksRankWeeklyDelta 0.20→0.10: negative quintile spread at 4w Level (-0.021); breakout affinity
        //   is real but small-N (26–42 events). Reduce but keep for rare weekly-rank-jump signal.
        //   TechnicalScoreDelta 0.30: unchanged — strong at 8w (0.065 mono=0.75), 5.00× breakout affinity.
        return BuildSubpillar("ScoreMomentum", "Score Momentum", "SmartScoreDelta (activated — mono=1.00 at 4w/8w), TechnicalScoreDelta (breakout 5.00×), weekly score deltas, and Zacks delta.", 2, [
            ("SmartScoreDelta", smartDelta, 0.20),
            ("AiScoreDelta", aiDelta, 0.00),
            ("ZacksRankDelta", zacksDelta, 0.10),
            ("TechnicalScoreDelta", techDelta, 0.30),
            ("SmartScoreWeeklyDelta", smartWeeklyDelta, 0.30),
            ("ZacksRankWeeklyDelta", zacksWeeklyDelta, 0.10),
        ]);
    }

    // ── 3.4 Insider Momentum ─────────────────────────────────────────────────

    private static ScoreDimension? ComputeInsiderMomentum(StockAnalysisData data)
    {
        var monthlies = data.InsiderMonthlySummaries.OrderByDescending(m => m.Date).Take(6).ToList();
        if (monthlies.Count < 2) return null;

        // Buy count acceleration
        var buyCounts = monthlies.Select(m => (double?)m.BuyCount).ToList();
        double? buyAccel = VelocityRaw(buyCounts) is double bv ? Sigmoid(bv, 0, 3) : null;

        // Sell count deceleration (fewer sells = positive)
        var sellCounts = monthlies.Select(m => (double?)m.SellCount).ToList();
        double? sellDecel = VelocityRaw(sellCounts) is double sv ? InverseSigmoid(sv, 0, 3) : null;

        // Dollar flow trend
        var netFlow = monthlies.Select(m => (double?)(m.BuyAmount - m.SellAmount)).ToList();
        double? flowTrend = VelocityRaw(netFlow) is double fv ? Sigmoid(fv, 0, 0.001) : null;

        return BuildSubpillar("InsiderMomentum", "Insider Momentum", "Acceleration of insider buy counts, deceleration of sells, and net dollar flow trend.", 3, [
            ("BuyCountAcceleration", buyAccel, 0.35),
            ("SellDeceleration", sellDecel, 0.30),
            ("DollarFlowTrend", flowTrend, 0.35),
            // ── TipRanks snapshot buy ratio leaf (weighted 0 — pending backtest) ──────
            // Source: TipRanksRating.InsiderBuyCount3M / InsiderSellCount3M — the aggregated 3M
            // counts TipRanks computes on their end. Distinct from:
            //   • NetBuySellRatio3M  (CurrentSignal/InsiderPosition) — from TipRanksInsiderMonthlySummary rows
            //   • InsiderConsensus90D (CurrentSignal/InsiderPosition) — distinct insiders from TipRanksInsiderTransaction
            // Same underlying concept but different source/granularity; worth testing independently.
            // Note: aggregate insider consensus tested inverse in leaf quintile analysis (−1.45% / −3.46%).
            ("TrSnapshotBuyRatio", ComputeInsiderNetBuyRatioLeaf(data), 0.00),
        ]);
    }

    // ── 3.5 Institutional Momentum ───────────────────────────────────────────

    private static ScoreDimension? ComputeInstitutionalMomentum(StockAnalysisData data)
    {
        var hf = data.HedgeFundTrend.OrderByDescending(h => h.Date).Take(4).ToList();
        if (hf.Count < 2) return null;

        var holderChanges = hf.Where(h => h.HoldersChange.HasValue).Select(h => (double?)h.HoldersChange!.Value).ToList();
        double? holderAccel = VelocityRaw(holderChanges) is double hv ? Sigmoid(hv, 0, 0.5) : null;

        var shareChanges = hf.Where(h => h.SharesChange.HasValue).Select(h => (double?)h.SharesChange!.Value).ToList();
        double? shareAccel = VelocityRaw(shareChanges) is double shv ? Sigmoid(shv, 0, 0.0001) : null;

        return BuildSubpillar("InstitutionalMomentum", "Institutional Momentum", "Acceleration in hedge fund holder and share accumulation over recent quarters.", 4, [
            ("HolderAccumAcceleration", holderAccel, 0.50),
            ("ShareAccumAcceleration", shareAccel, 0.50),
        ]);
    }

    // ── 3.6 Options Momentum ─────────────────────────────────────────────────

    private static ScoreDimension? ComputeOptionsMomentum(StockAnalysisData data)
    {
        var options = data.OptionsFlow.OrderByDescending(o => o.Date).Take(5).ToList();
        if (options.Count < 2) return null;

        // Put/Call ratio declining = bullish
        var pcrValues = options.Where(o => o.PutCallRatio.HasValue).Select(o => (double?)o.PutCallRatio!.Value).ToList();
        double? pcrDecline = VelocityRaw(pcrValues) is double pv ? InverseSigmoid(pv, 0, 5) : null;

        // IV declining (bullish calm)
        var ivValues = options.Where(o => o.ImpliedVolatility.HasValue).Select(o => (double?)o.ImpliedVolatility!.Value).ToList();
        double? ivDecline = VelocityRaw(ivValues) is double iv ? InverseSigmoid(iv, 0, 5) : null;

        return BuildSubpillar("OptionsMomentum", "Options Momentum", "Declining put/call ratio and implied volatility signal growing bullish conviction.", 5, [
            ("PutCallRatioDecline", pcrDecline, 0.55),
            ("IVDecline", ivDecline, 0.45),
        ]);
    }

    // ── 3.7 Sentiment Momentum ───────────────────────────────────────────────

    private static ScoreDimension? ComputeSentimentMomentum(StockAnalysisData data)
    {
        var trHistory = data.TipRanksRatingHistory;
        if (trHistory.Count < 2) return null;

        var latest = trHistory[0];
        var prior = trHistory[^1];

        // F27.1 — Sentiment Velocity 14D: compute delta using the oldest available snapshot
        // in the history window (typically 7–14 days back). Tetlock (2007) shows sentiment
        // acceleration predicts returns better than level.
        double? newsSentDelta = null;
        if (latest.NewsSentimentScore.HasValue)
        {
            // Find a snapshot ~14 days back (or the oldest available)
            var target14d = trHistory.LastOrDefault(t => t.NewsSentimentScore.HasValue && t != latest);
            if (target14d?.NewsSentimentScore.HasValue == true)
            {
                var delta = latest.NewsSentimentScore.Value - target14d.NewsSentimentScore.Value;
                newsSentDelta = Sigmoid(delta, 0, 4);
            }
        }

        double? buzzDelta = latest.NewsBuzzRatio.HasValue && prior.NewsBuzzRatio.HasValue
            ? Sigmoid(latest.NewsBuzzRatio.Value - prior.NewsBuzzRatio.Value, 0, 3) : null;

        double? investorDelta = latest.InvestorChange7Days.HasValue
            ? Sigmoid(latest.InvestorChange7Days.Value, 0, 2) : null;

        // ── Buzz ratio absolute level leaf (weighted 0 — pending backtest) ──────────
        // Distinct from BuzzDelta (which is snapshot-to-snapshot change): this captures sustained
        // above-average coverage regardless of direction of change. MediaBullishRatio +3.10% Q1 4w.
        double? buzzLevel = latest.NewsBuzzRatio.HasValue
            ? Sigmoid(latest.NewsBuzzRatio.Value - 1.0, 0, 2) : null;

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation):
        //   InvestorFlowDelta 0.40→0.00: confirmed inverse at ALL horizons (mono=0.25, spread=-0.004@4w,
        //   -0.005@8w, -0.037@12w). TipRanks 7-day investor-change is mean-reverting noise, not a forward signal.
        //   SentimentVelocity14D 0.30→0.55: dominant leaf (0.040@4w, 0.058@8w, Q1=+9.9%/+19.9%/+25.2% across horizons).
        //   BuzzDelta 0.30→0.45: weak but consistently positive (0.003@4w, 0.012@8w, 0.018@12w), absorbs freed budget.
        //   BuzzRatioLevel: remains 0.00 — confirmed strongly inverse (-0.007@4w, -0.017@8w, -0.088@12w).
        return BuildSubpillar("SentimentMomentum", "Sentiment Momentum", "Change in news sentiment (14D velocity — dominant), buzz ratio delta. InvestorFlowDelta zeroed: confirmed inverse all horizons.", 6, [
            ("SentimentVelocity14D", newsSentDelta, 0.55),
            ("BuzzDelta", buzzDelta, 0.45),
            ("InvestorFlowDelta", investorDelta, 0.00),
            ("BuzzRatioLevel", buzzLevel, 0.00),
        ]);
    }

    // ── 3.8 Short Interest Momentum ──────────────────────────────────────────

    private static ScoreDimension? ComputeShortMomentum(StockAnalysisData data)
    {
        var svd = data.ShortVolumeDaily.OrderByDescending(s => s.Date).Take(20).ToList();

        // Short volume declining (positive)
        double? svTrend = null;
        if (svd.Count >= 5)
        {
            var recent5 = svd.Take(5).Average(s => (double)s.ShortVolumeRatio);
            var prior5 = svd.Skip(5).Take(5).ToList();
            if (prior5.Count >= 5)
            {
                var priorAvg = prior5.Average(s => (double)s.ShortVolumeRatio);
                svTrend = priorAvg > 0 ? InverseSigmoid((recent5 - priorAvg) / priorAvg, 0, 8) : null;
            }
        }

        // FINRA change percent (negative change = short declining = bullish)
        double? finraChange = data.LatestFinraShortInterest?.ChangePercent is decimal cp
            ? InverseSigmoid((double)cp / 100.0, 0, 5) : null;

        // NEW (unvalidated, pending backtest): is the FINRA short-position change itself accelerating?
        // Compares the latest biweekly ChangePercent against the prior settlement's ChangePercent —
        // e.g. short covering that is itself speeding up, not just a single declining reading.
        double? finraChangeAccel = data.LatestFinraShortInterest?.ChangePercent is decimal latestCp
            && data.PreviousFinraShortInterest?.ChangePercent is decimal priorCp
            ? InverseSigmoid((double)(latestCp - priorCp) / 100.0, 0, 5) : null;

        // Weights revised 2026-08-20 (skip-period leaf quintile backtest, 153K obs): confirmed noise
        // at every horizon (4w spread -0.0003, 8w -0.0007, 12w -0.0008; mono drops to 0.25-0.50, worse
        // than random). Zeroed. FinraShortChange restored to its original weight.
        return BuildSubpillar("ShortMomentum", "Short Interest Momentum", "Short volume ratio trend and FINRA short interest change — declining shorts are bullish. Acceleration leaf zeroed: confirmed noise in leaf backtest.", 7, [
            ("ShortVolumeRatioTrend", svTrend, 0.30),
            ("FinraShortChange", finraChange, 0.70),
            ("FinraShortChangeAcceleration", finraChangeAccel, 0.00),
        ]);
    }

    // ── 3.9 Price Momentum ───────────────────────────────────────────────────

    private static ScoreDimension? ComputePriceMomentum(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        if (finviz is null) return null;

        double? perfWeek = finviz.PerfWeek.HasValue ? Sigmoid(finviz.PerfWeek.Value, 0, 10) : null;
        double? perfMonth = finviz.PerfMonth.HasValue ? Sigmoid(finviz.PerfMonth.Value, 0, 5) : null;
        double? perfQuarter = finviz.PerfQuarter.HasValue ? Sigmoid(finviz.PerfQuarter.Value, 0, 3) : null;
        double? perfHalfYear = finviz.PerfHalfYear.HasValue ? Sigmoid(finviz.PerfHalfYear.Value, 0, 2) : null;
        double? perfYear = finviz.PerfYear.HasValue ? Sigmoid(finviz.PerfYear.Value, 0, 1.5) : null;

        // Momentum acceleration: short-term > long-term
        double? momentumAccel = perfWeek.HasValue && perfQuarter.HasValue ? Sigmoid(perfWeek.Value - perfQuarter.Value, 0, 3) : null;

        // RS Rating (IBD-style relative strength vs universe)
        double? rsRating = data.RsRating.HasValue ? LinearCurve(data.RsRating.Value, 0, 100) : null;

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation — aligned to predictive power):
        //   PerfYear 0.12→0.22: #1 PriceMomentum leaf (0.084@4w, 0.173@8w, 0.262@12w, mono=1.00 all).
        //   PerfHalfYear 0.15→0.20: #2 (0.068@4w, 0.140@8w, 0.211@12w, mono=1.00).
        //   PerfQuarter 0.18→0.18: #3 — unchanged.
        //   PerfMonth 0.15→0.15: unchanged.
        //   PerfWeek 0.10→0.05: weakest leaf (0.011@4w, 0.024@8w). Freed budget to PerfYear.
        //   RsRating 0.15→0.20: cross-sectional percentile — mono=1.00 at all horizons, orthogonal to raw return.
        //   MomentumAcceleration 0.00: confirmed anti-signal (mono=0.00, fully inverted at all horizons).
        return BuildSubpillar("PriceMomentum", "Price Momentum", "Multi-timeframe price performance (1W to 1Y), momentum acceleration, and RS Rating.", 8, [
            ("PerfWeek", perfWeek, 0.05),
            ("PerfMonth", perfMonth, 0.15),
            ("PerfQuarter", perfQuarter, 0.18),
            ("PerfHalfYear", perfHalfYear, 0.20),
            ("PerfYear", perfYear, 0.22),
            ("MomentumAcceleration", momentumAccel, 0.00),
            ("RsRating", rsRating, 0.20),
        ]);
    }

    // ── 3.9b Volume Accumulation (F27.3) ─────────────────────────────────────

    /// <summary>
    /// On-Balance Volume slope, relative volume, and up-day volume dominance.
    /// Academic backing: Chordia &amp; Swaminathan (2000) — volume leads price by 1 week.
    /// Breakout research: 2.0–2.5× lift for pre-breakout volume anomalies.
    /// </summary>
    private static ScoreDimension? ComputeVolumeAccumulation(StockAnalysisData data)
    {
        var prices = data.PriceHistory;
        if (prices.Count < 10) return null;

        // OBV: cumulative sum of signed volume (up-day = +vol, down-day = -vol)
        // We compute the OBV slope over the last 20 days (normalised)
        var ordered = prices.OrderBy(p => p.Date).ToList();
        double obv = 0;
        var obvSeries = new List<double>(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            if (i > 0)
            {
                var change = ordered[i].Close - ordered[i - 1].Close;
                obv += change > 0 ? (double)ordered[i].Volume
                     : change < 0 ? -(double)ordered[i].Volume
                     : 0;
            }
            obvSeries.Add(obv);
        }

        // Normalise OBV slope: positive = accumulation, negative = distribution
        double? obvSlope = obvSeries.Count >= 5
            ? CalculationUtilities.OlsSlope(obvSeries)
            : null;
        // Normalise by average volume to make cross-stock comparable
        var avgVol = ordered.Average(p => (double)p.Volume);
        double? obvSlopeNorm = obvSlope.HasValue && avgVol > 0
            ? Sigmoid(obvSlope.Value / avgVol, 0, 3)
            : null;
        // ObvSlopeNorm: full-history OBV slope normalised by avg volume = sustained accumulation trend.
        // Backtest: strong for weekly/streak breakouts (1.25–1.52×), neutral for daily spikes (0.82–1.04×).
        // Slower, sustained moves ARE preceded by OBV accumulation. Fast daily breakouts are not. Weight 0.25.

        // Relative Volume: last 5 days avg vs last 20 days avg
        // High relative volume on up-days = institutional buying
        var last5 = ordered.TakeLast(5).ToList();
        var last20 = ordered.TakeLast(Math.Min(20, ordered.Count)).ToList();
        var avgVol5 = last5.Average(p => (double)p.Volume);
        var avgVol20 = last20.Average(p => (double)p.Volume);
        double? relativeVolume = avgVol20 > 0
            ? Sigmoid((avgVol5 / avgVol20) - 1.0, 0, 2) // >1 = rising volume
            : null;

        // Up-day volume dominance: fraction of volume on up-days (last 20 days)
        double totalUpVol = 0, totalDownVol = 0;
        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].Close > ordered[i - 1].Close)
                totalUpVol += (double)ordered[i].Volume;
            else if (ordered[i].Close < ordered[i - 1].Close)
                totalDownVol += (double)ordered[i].Volume;
        }
        double? upVolDominance = (totalUpVol + totalDownVol) > 0
            ? LinearCurve(totalUpVol / (totalUpVol + totalDownVol), 0.3, 0.7)
            : null;

        return BuildSubpillar("VolumeAccumulation", "Volume Accumulation",
            "Sustained institutional accumulation: OBV slope (strong before weekly/streak breakouts, neutral before daily spikes), up-day volume dominance, and relative volume (zeroed — concurrent with breakout, not predictive beforehand).", 9, [
            ("ObvSlopeNorm", obvSlopeNorm, 0.25),
            ("RelativeVolume5v20", relativeVolume, 0.00),
            ("UpVolumeDominance", upVolDominance, 0.30),
        ]);
    }

    // ── 3.13 Breakout Readiness ──────────────────────────────────────────────

    private static ScoreDimension? ComputeBreakoutReadiness(StockAnalysisData data)
    {
        var prices = data.PriceHistory;
        if (prices.Count < 20) return null;

        var ordered = prices.OrderBy(p => p.Date).ToList();

        // 1. ConsolidationSqueeze: ATR(5)/ATR(20) ratio. Low ratio = daily swings contracting vs the prior month.
        //    Backtest: positive quintile (+2.79% delta @12w) and fingerprint (1.0–1.75×, strongest at high thresholds).
        //    The coiling-spring pattern — both frameworks agree this is a genuine pre-breakout structural condition.
        double Atr(List<StockPrice> p, int start, int count)
        {
            double sum = 0;
            for (int i = start; i < start + count && i < p.Count; i++)
            {
                var high = (double)p[i].High;
                var low = (double)p[i].Low;
                var prevClose = i > 0 ? (double)p[i - 1].Close : (double)p[i].Open;
                var tr = Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
                sum += tr;
            }
            return sum / count;
        }

        var atr5 = Atr(ordered, ordered.Count - 5, 5);
        var atr20 = Atr(ordered, ordered.Count - 20, 20);
        double? squeezeScore = atr20 > 0
            ? 1.0 - Math.Clamp(atr5 / atr20, 0.3, 1.2)  // Lower ratio = more squeeze = higher score
            : null;
        // Normalize: ratio 0.5 → score 0.56, ratio 0.3 → score 0.75, ratio 1.0 → score 0
        squeezeScore = squeezeScore.HasValue ? Math.Clamp(squeezeScore.Value / 0.7, 0, 1) : null;

        // 2. NearBreakoutLevel: distance of close from 20d high. Intuition: knocking on resistance = about to break.
        //    Backtest: INVERSE. Sub-1× fingerprint in 6/8 scenarios (Daily 10% N=334: 0.85×). Stocks right at their
        //    high are already extended, not coiling. Quintile: -2.88% delta @12w. Weight = 0.00.
        var high20 = ordered.TakeLast(20).Max(p => p.High);
        var currentClose = ordered[^1].Close;
        double? nearHighScore = high20 > 0
            ? Math.Clamp(1.0 - (double)(high20 - currentClose) / (double)high20 * 10.0, 0, 1)
            : null;

        // 3. VolumeSurge3v20: 3d avg vol vs 20d avg. Intuition: rising volume = institutional loading before breakout.
        //    Backtest: CONCURRENT, not predictive. Neutral at low thresholds (surge IS the breakout), inverse at high
        //    thresholds (0.35× at Daily 25%). Big breakouts don't need a volume surge beforehand — they create one.
        //    Quintile: -1.78% delta @12w. Weight = 0.00.
        var avgVol3 = ordered.TakeLast(3).Average(p => (double)p.Volume);
        var avgVol20 = ordered.TakeLast(20).Average(p => (double)p.Volume);
        double? volumeSurge = avgVol20 > 0
            ? Sigmoid((avgVol3 / avgVol20) - 1.0, 0, 2.5)
            : null;

        // 4. HigherLowsPattern: OLS slope of last 10 daily lows normalised to price. Positive = ascending lows
        //    (textbook ascending triangle / accumulation structure over 2 weeks, not a single higher low).
        //    Backtest: 1.40–1.84× fingerprint lift in ALL large-N daily scenarios (N=57–334). One of the strongest
        //    structural pre-breakout signals found. Quintile shows -2.14% — misleading: 99%+ of quintile observations
        //    are non-breakout weeks where higher lows = normal uptrend, diluting the signal. Trust the fingerprint.
        var last10 = ordered.TakeLast(10).ToList();
        var lows = last10.Select(p => (double)p.Low).ToList();
        double? higherLows = lows.Count >= 5
            ? Sigmoid(CalculationUtilities.OlsSlope(lows) * 100.0 / (double)currentClose, 0, 4)
            : null;

        // 5. ObvRising: OBV slope over last 10 days normalised by avg volume. Measures whether more volume is
        //    flowing in on up-days than leaving on down-days — recent directional accumulation (10-day window).
        //    Backtest: 1.15–1.36× fingerprint for daily breakouts (consistent). Distinguishable from ObvSlopeNorm
        //    (full history slope) — this captures the recent acceleration, the other captures the sustained trend.
        double obv = 0;
        var obvSeries = new List<double>(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            if (i > 0)
            {
                var change = ordered[i].Close - ordered[i - 1].Close;
                obv += change > 0 ? (double)ordered[i].Volume
                     : change < 0 ? -(double)ordered[i].Volume
                     : 0;
            }
            obvSeries.Add(obv);
        }
        var obvRecent = obvSeries.TakeLast(10).ToList();
        double? obvRising = obvRecent.Count >= 5
            ? Sigmoid(CalculationUtilities.OlsSlope(obvRecent) / Math.Max(1, avgVol20), 0, 3)
            : null;

        // 6. RelativeStrengthBreakout: stock return vs sector ETF over last 5 days. Stock must be pulling away
        //    from its sector, not just rising with the tide.
        //    Backtest: STRONGEST signal in the BreakoutReadiness subpillar. 1.59–2.31× fingerprint lift across ALL
        //    scenarios, both lookbacks. Pre-breakout stocks consistently outperform their sector ETF in the days
        //    before the event. Currently underweighted at 0.12 relative to this evidence.
        double? rsBreakout = null;
        var etfPrices = data.SectorEtfPrices;
        if (etfPrices is not null && etfPrices.Count >= 5)
        {
            var etfOrdered = etfPrices.OrderBy(p => p.Date).ToList();
            var etfLast5 = etfOrdered.TakeLast(5).ToList();
            var stockLast5 = ordered.TakeLast(5).ToList();
            if (stockLast5.Count >= 5 && etfLast5.Count >= 5
                && stockLast5[0].Close > 0 && etfLast5[0].Close > 0)
            {
                var stockRet = (double)(stockLast5[^1].Close - stockLast5[0].Close) / (double)stockLast5[0].Close;
                var etfRet = (double)(etfLast5[^1].Close - etfLast5[0].Close) / (double)etfLast5[0].Close;
                rsBreakout = Sigmoid((stockRet - etfRet) * 100.0, 0, 5);
            }
        }

        // Weights revised 2026-06-02 (quintile analysis):
        //   ConsolidationSqueeze: +0.006 spread @4w (near zero), -0.017 Delta4w @4w (negative). Only
        //   meaningful at 12w (+0.026). Zeroed for Signal Surge (2–4w target). 0.22→0.00.
        //   RelativeStrengthBreakout: 1.59–2.31× fingerprint lift, ALL scenarios, both lookbacks.
        //   Strongest signal in this subpillar. Raised 0.12→0.40.
        //   HigherLowsPattern: 1.40–1.84× fingerprint lift in ALL large-N daily scenarios.
        //   Raised 0.15→0.35. ObvRising: 1.15–1.36× consistent. Raised 0.13→0.25.
        return BuildSubpillar("BreakoutReadiness", "Breakout Readiness",
            "Sequential higher lows (1.4–1.84× fingerprint lift), OBV accumulation (1.15–1.36×), and sector RS outperformance (2.0–2.3× lift — most consistent signal). " +
            "ConsolidationSqueeze zeroed: only signals at 12w horizon, not the 2–4w Signal Surge target. NearBreakoutLevel and VolumeSurge zeroed: extended stocks and volume surges are concurrent with breakouts, not predictive of them.", 12, [
            ("ConsolidationSqueeze", squeezeScore, 0.00),
            ("NearBreakoutLevel", nearHighScore, 0.00),
            ("VolumeSurge3v20", volumeSurge, 0.00),
            ("HigherLowsPattern", higherLows, 0.35),
            ("ObvRising", obvRising, 0.25),
            ("RelativeStrengthBreakout", rsBreakout, 0.40),
        ]);
    }

    // ── 3.14 Pre-Earnings Volume Anomaly (F27.10) ────────────────────────────

    /// <summary>
    /// Detects abnormal volume 3–7 days before earnings — a signal of informed trading
    /// (Easley et al. 1998, Pan &amp; Poteshman 2006). Returns high score when volume in the
    /// pre-earnings window exceeds the 20-day average by a significant margin.
    /// Only fires when earnings are imminent (≤10 days out).
    /// </summary>
    private ScoreDimension? ComputePreEarningsVolumeAnomaly(StockAnalysisData data)
    {
        var nextEarnings = data.LatestZacks?.NextEarningsDate
            ?? data.LatestFinviz?.NextEarningsDate;
        if (!nextEarnings.HasValue) return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var daysToEarnings = nextEarnings.Value.DayNumber - today.DayNumber;

        // Only relevant when earnings are 0–10 days away
        if (daysToEarnings < 0 || daysToEarnings > 10) return null;

        var prices = data.PriceHistory;
        if (prices.Count < 10) return null;

        var ordered = prices.OrderBy(p => p.Date).ToList();

        // Average volume over last 20 days (baseline)
        var baseline = ordered.TakeLast(Math.Min(20, ordered.Count)).Average(p => (double)p.Volume);
        if (baseline <= 0) return null;

        // Recent 5-day average volume (the pre-earnings window)
        var recent5 = ordered.TakeLast(5).ToList();
        var recentAvg = recent5.Average(p => (double)p.Volume);

        // Volume ratio: how much higher is recent volume vs baseline
        var volumeRatio = recentAvg / baseline;

        // Anomaly score: ratio of 1.5 = neutral, 2.0+ = strong signal
        // Sigmoid centered at 1.5 with steepness 3
        double? anomalyScore = Sigmoid(volumeRatio - 1.0, 0.5, 3);

        // Up-day bias in the high-volume window (bullish informed trading)
        var upDays = recent5.Count(p => p.Close > p.Open);
        double? upBias = upDays >= 3 ? Sigmoid((double)upDays / 5.0, 0.5, 4) : null;

        // Proximity boost: closer to earnings = more meaningful
        double? proximityBoost = Sigmoid((10.0 - daysToEarnings) / 10.0, 0.3, 4);

        return BuildSubpillar("PreEarningsVolume", "Pre-Earnings Volume",
            "Abnormal volume in the 3–7 day window before earnings — signals informed trading activity.", 13, [
            ("VolumeAnomaly", anomalyScore, 0.50),
            ("UpDayBias", upBias, 0.25),
            ("ProximityBoost", proximityBoost, 0.25),
        ]);
    }

    // ── 3.10 Earnings Momentum ───────────────────────────────────────────────

    private static ScoreDimension? ComputeEarningsMomentum(StockAnalysisData data)
    {
        var earnings = data.EarningsHistory;
        if (earnings.Count < 4) return null;

        var sorted = earnings.OrderByDescending(e => e.FiscalYear).ThenByDescending(e => e.FiscalQuarter).ToList();

        // EPS surprise trend (slope of last 4 surprises)
        var surprises = sorted.Take(6).Where(e => e.EpsSurprisePercent.HasValue).Select(e => e.EpsSurprisePercent!.Value).ToList();
        double? surpriseTrend = surprises.Count >= 3 ? (CalculationUtilities.OlsSlope(surprises) is double slope ? Sigmoid(slope, 0, 10) : null) : null;

        // Revenue acceleration
        var revGrowths = new List<double>();
        for (int i = 0; i + 4 < sorted.Count && revGrowths.Count < 4; i++)
        {
            if (sorted[i].RevenueActual is double curr && sorted[i + 4].RevenueActual is double prior && prior > 0)
                revGrowths.Add((curr - prior) / prior);
        }
        double? revAccel = revGrowths.Count >= 2 ? Sigmoid(revGrowths[0] - revGrowths[^1], 0, 5) : null;

        // Beat streak
        int streak = 0;
        foreach (var e in sorted)
        {
            if (e.EpsActual is double a && e.EpsEstimate is double est && a > est) streak++;
            else break;
        }
        double? beatStreak = LinearCurve(streak, 0, 8);

        // NEW (unvalidated, pending backtest): within the active beat streak, are the beat magnitudes
        // themselves growing? Distinct from EpsSurpriseTrend (unconditional slope over last 6 quarters,
        // which mixes in misses) — this isolates the trend conditional on the streak still being active.
        var streakSurprises = sorted.Take(streak).Where(e => e.EpsSurprisePercent.HasValue).Select(e => e.EpsSurprisePercent!.Value).ToList();
        double? beatMagnitudeTrend = streakSurprises.Count >= 3 && CalculationUtilities.OlsSlope(streakSurprises) is double bmSlope
            ? Sigmoid(bmSlope, 0, 10) : null;

        // EDGAR: Revenue growth acceleration over 6 quarters (catches inflection 2-3Q early)
        var em = data.EdgarMetrics;
        double? revenueGrowthAccel6Q = em?.RevenueGrowthAcceleration6Q is double rga ? Sigmoid(rga, 0, 15) : null;

        // Weights revised 2026-08-11 (SkipPeriod Aug11 confirmation):
        //   RevenueAcceleration 0.20→0.35: only EarningsMomentum leaf with mono=1.00 (0.018@4w, 0.037@8w, 0.053@12w).
        //   EpsSurpriseTrend 0.35→0.20: mono=0.50, spread barely positive or negative (-0.002@4w, -0.005@8w).
        //   Surprise trend is noisy quarter-to-quarter; revenue acceleration is more structural.
        //   BeatStreak 0.30: unchanged — 5.00× breakout fingerprint lift (N=1164-1826) across ALL scenarios.
        //   Confirms this as a causal breakout predictor even if quintile spread is weak (characteristic signal).
        //   RevenueGrowthAccel6Q 0.15: unchanged — positive but modest (0.012@4w, 0.022@8w).
        //   EpsBeatMagnitudeTrend added (2026-08-20): funded by trimming RevenueGrowthAccel6Q
        //   (0.15→0.10). NOT YET EVALUABLE — skip-period leaf backtest produced zero quintile rows
        //   for this leaf (too rare a condition: requires an active beat streak ≥3 quarters with a
        //   computable trend). Kept at low weight as a cheap bet pending more earnings history;
        //   re-run the leaf backtest in a future quarter once observation count is sufficient.
        return BuildSubpillar("EarningsMomentum", "Earnings Momentum", "Revenue acceleration (dominant — mono=1.00 all horizons), beat streak (5.00× breakout lift) and its magnitude trend (unevaluated — insufficient data), EDGAR growth inflection, and EPS surprise trend.", 9, [
            ("EpsSurpriseTrend", surpriseTrend, 0.20),
            ("RevenueAcceleration", revAccel, 0.35),
            ("BeatStreak", beatStreak, 0.30),
            ("EpsBeatMagnitudeTrend", beatMagnitudeTrend, 0.05),
            ("RevenueGrowthAccel6Q", revenueGrowthAccel6Q, 0.10),
        ]);
    }

    // ── 3.11 Valuation Momentum ──────────────────────────────────────────────

    private static ScoreDimension? ComputeValuationMomentum(StockAnalysisData data)
    {
        var finvizHistory = data.FinvizHistory.OrderByDescending(f => f.Date).ToList();
        if (finvizHistory.Count < 2) return null;

        var latest = finvizHistory[0];
        var prior = finvizHistory[^1];

        // P/E compression (declining = improving)
        double? peCompression = null;
        if (latest.PeRatio.HasValue && prior.PeRatio.HasValue && prior.PeRatio > 0)
        {
            var change = (double)(latest.PeRatio.Value - prior.PeRatio.Value) / (double)prior.PeRatio.Value;
            peCompression = InverseSigmoid(change, 0, 5);
        }

        // Forward P/E compression
        double? fwdPeComp = null;
        if (latest.ForwardPeRatio.HasValue && prior.ForwardPeRatio.HasValue && prior.ForwardPeRatio > 0)
        {
            var change = (double)(latest.ForwardPeRatio.Value - prior.ForwardPeRatio.Value) / (double)prior.ForwardPeRatio.Value;
            fwdPeComp = InverseSigmoid(change, 0, 5);
        }

        return BuildSubpillar("ValuationMomentum", "Valuation Momentum", "P/E and forward P/E compression — declining multiples indicate improving value.", 10, [
            ("PeCompression", peCompression, 0.50),
            ("ForwardPeCompression", fwdPeComp, 0.50),
        ]);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // PILLAR 4 — RELATIVE POSITIONING
    // ══════════════════════════════════════════════════════════════════════════

    private ScoreDimension? ComputeRelativePositioning(StockAnalysisData data)
    {
        var marketPosition = ComputeMarketPosition(data);
        var qualityRanking = ComputeQualityRanking(data);
        var momentumRanking = ComputeMomentumRanking(data);
        var riskPosition = ComputeRiskPosition(data);
        var sectorRelative = ComputeSectorRelativeStrength(data);
        var peerContagion = ComputePeerContagion(data);

        return AggregateSubpillars("RelativePositioning", "Relative Positioning", "How this stock ranks against the universe: market position, quality, momentum, and risk profile.", 3, [
            (marketPosition, 0.16),
            (qualityRanking, 0.12),
            (momentumRanking, 0.46),
            (riskPosition, 0.08),
            (sectorRelative, 0.10),
            (peerContagion, 0.08),
        ]);
    }

    // ── 4.5 Sector-Relative Strength ───────────────────────────────────────

    private static ScoreDimension? ComputeSectorRelativeStrength(StockAnalysisData data)
    {
        var etfPrices = data.SectorEtfPrices;
        var stockPrices = data.PriceHistory;
        if (etfPrices is null || etfPrices.Count < 5 || stockPrices.Count < 5) return null;

        var stockOrdered = stockPrices.OrderBy(p => p.Date).ToList();
        var etfOrdered = etfPrices.OrderBy(p => p.Date).ToList();

        // Compute returns over matching windows: 5d, 10d, 20d
        double? relStrength5 = ComputeRelativeReturn(stockOrdered, etfOrdered, 5);
        double? relStrength10 = ComputeRelativeReturn(stockOrdered, etfOrdered, 10);
        double? relStrength20 = ComputeRelativeReturn(stockOrdered, etfOrdered, 20);

        // Relative strength trend: is the stock accelerating vs sector?
        // Use ratio of stock/ETF over time and compute slope
        double? rsTrend = ComputeRelativeStrengthTrend(stockOrdered, etfOrdered);

        return BuildSubpillar("SectorRelativeStrength", "Sector-Relative Strength",
            "Stock performance relative to its sector ETF over 5/10/20-day windows. Outperformance = institutional rotation into this name.", 4, [
            ("RelStr5d", relStrength5.HasValue ? Sigmoid(relStrength5.Value, 0, 8) : null, 0.20),
            ("RelStr10d", relStrength10.HasValue ? Sigmoid(relStrength10.Value, 0, 8) : null, 0.25),
            ("RelStr20d", relStrength20.HasValue ? Sigmoid(relStrength20.Value, 0, 8) : null, 0.30),
            ("RsTrend", rsTrend, 0.25),
        ]);
    }

    private static double? ComputeRelativeReturn(
        List<StockPrice> stockPrices,
        List<StockPrice> etfPrices,
        int lookbackDays)
    {
        if (stockPrices.Count < lookbackDays + 1 || etfPrices.Count < lookbackDays + 1) return null;

        var stockNow = stockPrices[^1].Close;
        var stockPast = stockPrices[^(lookbackDays + 1)].Close;
        var etfNow = etfPrices[^1].Close;
        var etfPast = etfPrices[^(lookbackDays + 1)].Close;

        if (stockPast == 0 || etfPast == 0) return null;

        var stockReturn = (double)(stockNow - stockPast) / (double)stockPast;
        var etfReturn = (double)(etfNow - etfPast) / (double)etfPast;

        // Relative return in percentage points (positive = outperforming sector)
        return (stockReturn - etfReturn) * 100.0;
    }

    private static double? ComputeRelativeStrengthTrend(
        List<StockPrice> stockPrices,
        List<StockPrice> etfPrices)
    {
        // Build a ratio series (stock/ETF) over overlapping dates
        var etfByDate = etfPrices.ToDictionary(p => p.Date, p => p.Close);
        var ratioSeries = new List<double>();

        foreach (var sp in stockPrices)
        {
            if (etfByDate.TryGetValue(sp.Date, out var etfClose) && etfClose > 0)
                ratioSeries.Add((double)sp.Close / (double)etfClose);
        }

        if (ratioSeries.Count < 5) return null;

        // Take last 20 points max
        var recent = ratioSeries.TakeLast(20).ToList();
        var slope = CalculationUtilities.OlsSlope(recent);

        // Normalise: positive slope = stock gaining vs sector
        return Sigmoid(slope * 100.0, 0, 3);
    }

    // ── 4.6 Peer Contagion (F27.8) ──────────────────────────────────────────

    /// <summary>
    /// When sector peers are rising (positive 5-day momentum average), it spills over to
    /// the current stock with a ~5-day lag (Cohen &amp; Frazzini 2008). Uses pre-computed
    /// <see cref="StockAnalysisData.SectorPeerMomentum"/> injected by StockAnalysisService.
    /// </summary>
    private static ScoreDimension? ComputePeerContagion(StockAnalysisData data)
    {
        if (!data.SectorPeerMomentum.HasValue) return null;

        // SectorPeerMomentum is the average 5-day return of peers in percentage points
        // Positive = peers rising, negative = peers falling
        var peerReturn = data.SectorPeerMomentum.Value;

        // Score: sigmoid centered at 0 (neutral) — positive peer momentum = bullish contagion
        double? contagionScore = Sigmoid(peerReturn, 0, 4);

        return BuildSubpillar("PeerContagion", "Peer Contagion",
            "Average 5-day momentum of same-sector peers. Rising peers signal sector tailwind (Cohen & Frazzini 2008).", 14, [
            ("SectorPeerReturn5d", contagionScore, 1.0),
        ]);
    }

    // ── 4.1 Market Position ──────────────────────────────────────────────────

    private static ScoreDimension? ComputeMarketPosition(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var tr = data.LatestTipRanks;

        // Market cap (larger = more institutional coverage = generally safer)
        double? marketCapScore = null;
        // MarketCap: log10 scale prevents mega-cap compression.
        // log10($10B)=1, log10($30B)≈1.48, log10($100B)=2, log10($1T)=3.
        // Sigmoid(log10, midpoint=1.5, steepness=1.5): $1B→0.18, $10B→0.50, $30B→0.68, $100B→0.82, $1T→0.96.
        if (finviz?.MarketCap.HasValue == true)
            marketCapScore = Sigmoid(Math.Log10(Math.Max(1.0, (double)finviz.MarketCap.Value / 1_000_000_000)), 1.5, 1.5);
        else if (tr?.MarketCap.HasValue == true)
            marketCapScore = Sigmoid(Math.Log10(Math.Max(1.0, tr.MarketCap.Value / 1_000_000_000.0)), 1.5, 1.5);

        // Institutional ownership: LinearCurve(20,90) bucketed all IO>57% at 1.0.
        // Sigmoid centered at 65% (typical large-cap IO), steepness 0.08 spreads 30→100% IO evenly.
        // 30%→0.007, 50%→0.077, 65%→0.500, 75%→0.731, 85%→0.905, 95%→0.977.
        double? instOwnership = finviz?.InstitutionalOwnership.HasValue == true
            ? Sigmoid(finviz.InstitutionalOwnership.Value, 65, 0.08) : null;

        // Analyst coverage breadth
        int analystCount = data.AnalystRatings
            .Where(a => a.Date >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-180)))
            .Select(a => a.AnalystName)
            .Distinct()
            .Count();
        double? coverageBreadth = LinearCurve(analystCount, 3, 25);

        // Analyst coverage change (90d vs prior 90d). Skip-period leaf backtest (2026-08-20, 153K obs)
        // confirmed a real but INVERTED signal: Q1 (declining/flat coverage) outperformed Q5 (rising
        // coverage) at 12w (spread 0.0227, mono=0.75). Rising coverage likely chases momentum that's
        // already priced in; stable/mature coverage indicates an established, less crowded thesis.
        // Sign flipped (InverseSigmoid) accordingly — was originally Sigmoid on the assumption that
        // rising coverage was bullish; that assumption was wrong.
        var now180 = DateTime.UtcNow;
        int recentCoverage90 = data.AnalystRatings
            .Where(a => a.Date >= DateOnly.FromDateTime(now180.AddDays(-90)))
            .Select(a => a.AnalystName).Distinct().Count();
        int priorCoverage90 = data.AnalystRatings
            .Where(a => a.Date >= DateOnly.FromDateTime(now180.AddDays(-180)) && a.Date < DateOnly.FromDateTime(now180.AddDays(-90)))
            .Select(a => a.AnalystName).Distinct().Count();
        double? coverageBreadthDelta = InverseSigmoid(recentCoverage90 - priorCoverage90, 0, 3);

        // 52w range position relative to sector median (using absolute as proxy)
        double? range52w = null;
        if (finviz?.FiftyTwoWeekHighDistance.HasValue == true)
            range52w = Sigmoid(finviz.FiftyTwoWeekHighDistance.Value, -10, 0.15);

        // Weights revised 2026-07-09:
        //   CoverageBreadth enabled (0.00→0.15): analyst coverage count is a genuine discriminator.
        //   InstitutionalOwnership raised (0.25→0.30): 4.98× breakout lift across all weekly/streak variants.
        //   RangePosition52W reduced (0.55→0.35) to fund both. Still strong signal (+12.81% skip-period).
        // Weights revised 2026-08-20 (skip-period leaf backtest, 153K obs):
        //   CoverageBreadthDelta sign flipped and kept at 0.05 — confirmed real signal (12w spread
        //   0.0227, mono=0.75) once corrected for direction. RangePosition52W stays at 0.30 (unchanged
        //   from the flip; budget was already reserved for this leaf).
        return BuildSubpillar("MarketPosition", "Market Position", "Market cap, institutional ownership (4.98× breakout), coverage breadth (enabled) and its trend (sign-corrected 2026-08-20), and 52-week range position.", 0, [
            ("MarketCap", marketCapScore, 0.20),
            ("InstitutionalOwnership", instOwnership, 0.30),
            ("CoverageBreadth", coverageBreadth, 0.15),
            ("CoverageBreadthDelta", coverageBreadthDelta, 0.05),
            ("RangePosition52W", range52w, 0.30),
        ]);
    }

    // ── 4.2 Quality Ranking ──────────────────────────────────────────────────

    private static ScoreDimension? ComputeQualityRanking(StockAnalysisData data)
    {
        var qr = GetLatestQuarterlyRatio(data);

        // Fundamental score relative
        double? fundamentalRel = data.CoalescedFundamentalScore.HasValue
            ? LinearCurve(data.CoalescedFundamentalScore.Value, 0, 10) : null;

        // ROE relative quality
        double? roeQuality = qr?.ReturnOnEquity.HasValue == true
            ? Sigmoid(qr.ReturnOnEquity.Value, 15, 0.1) : null;

        // Margin ranking (operating margin as proxy)
        double? marginRanking = qr?.OperatingProfitMargin.HasValue == true
            ? Sigmoid(qr.OperatingProfitMargin.Value, 15, 0.08) : null;

        // Income quality
        double? incomeQuality = qr?.IncomeQuality.HasValue == true
            ? Sigmoid(qr.IncomeQuality.Value, 1.0, 3) : null;

        // Earnings consistency (beat rate over 8Q)
        var last8 = GetLastNQuarters(data.EarningsHistory, 8);
        double? earningsConsistency = last8.Count >= 4
            ? BeatRate(last8, e => e.EpsActual, e => e.EpsEstimate) : null;

        // EDGAR: Piotroski F-Score (0-9 fundamentals-based quality)
        var em = data.EdgarMetrics;
        double? piotroski = em?.PiotroskiScore is int ps ? LinearCurve(ps, 0, 9) : null;

        // EDGAR: Quarterly ROE trend (cyclical turn signal)
        double? roeTrend = em?.QuarterlyRoeTrend6Q is double qt ? Sigmoid(qt, 0, 20) : null;

        return BuildSubpillar("QualityRanking", "Quality Ranking", "Fundamental score, operating margin, income quality, earnings consistency, and EDGAR quality signals.", 1, [
            ("FundamentalScore", fundamentalRel, 0.14),
            ("RoeQuality", roeQuality, 0.00),
            ("MarginRanking", marginRanking, 0.37),
            ("IncomeQuality", incomeQuality, 0.19),
            ("EarningsConsistency", earningsConsistency, 0.23),
            ("PiotroskiScore", piotroski, 0.04),
            ("QuarterlyRoeTrend", roeTrend, 0.03),
        ]);
    }

    // ── 4.3 Momentum Ranking ─────────────────────────────────────────────────

    private static ScoreDimension? ComputeMomentumRanking(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var tr = data.LatestTipRanks;

        // 12-month momentum from TipRanks (fraction: 0.25 = +25%).
        // Steepness 1.5: -50%→0.321, 0%→0.500, +50%→0.679, +100%→0.818.
        double? momentum12m = tr?.TechnicalMomentum12M.HasValue == true
            ? Sigmoid(tr.TechnicalMomentum12M.Value, 0, 1.5) : null;

        // 6-month momentum (Finviz PerfHalfYear, fallback: TipRanks Momentum12M as directional proxy).
        // PerfHalfYear covers ~160K obs in PriceMomentum but only ~4.5K within the TipRanks universe
        // because Finviz PerfHalfYear is sparsely populated for TipRanks-covered tickers.
        // Fallback to Momentum12M (same directional trend, slightly flatter curve) lifts effective
        // coverage to match Momentum12M (~159K obs), preserving the staggered-horizon decomposition.
        // Steepness 2: -30%→0.002, 0%→0.500, +30%→0.998 (tighter than 12M, looser than 3M).
        double? perf6mRank = finviz?.PerfHalfYear.HasValue == true
            ? Sigmoid(finviz.PerfHalfYear.Value, 0, 2)
            : tr?.TechnicalMomentum12M.HasValue == true
                ? Sigmoid(tr.TechnicalMomentum12M.Value, 0, 1.75)
                : null;

        // 3-month performance — orthogonal short-term acceleration signal.
        double? perfQuarterRank = finviz?.PerfQuarter.HasValue == true
            ? Sigmoid(finviz.PerfQuarter.Value, 0, 3) : null;

        // EPS growth ranking — Sigmoid midpoint=20% (typical growth stock), steepness=0.04 keeps
        // the curve spread across 0→100% range, so 10%→0.40, 20%→0.50, 40%→0.69, 80%→0.88.
        double? epsGrowthRank = tr?.EpsGrowth.HasValue == true ? Sigmoid(tr.EpsGrowth.Value, 20, 0.04) : null;

        // Weights revised 2026-07-09:
        //   RsRating re-enabled (was 0.00). Cross-sectional percentile IS distinct from raw Momentum12M:
        //   a stock with +40% 12M may be RS=70 or RS=95 depending on the universe. The percentile
        //   provides relative discrimination that raw return does not. Skip-period spread: +23.28%.
        //   Redistributed from Momentum12M (0.35→0.25), PerfRanking (0.25→0.20), EpsGrowthRanking (0.25→0.20).
        return BuildSubpillar("MomentumRanking", "Momentum Ranking", "RS Rating (cross-sectional percentile, re-enabled), 12M/6M/3M price momentum (staggered horizons), and EPS growth rank (fundamental).", 2, [
            ("RsRating", data.RsRating.HasValue ? LinearCurve(data.RsRating.Value, 0, 100) : null, 0.20),
            ("Momentum12M", momentum12m, 0.25),
            ("Perf6MRanking", perf6mRank, 0.15),
            ("PerfRanking", perfQuarterRank, 0.20),
            ("EpsGrowthRanking", epsGrowthRank, 0.20),
        ]);
    }

    // ── 4.4 Risk Position ────────────────────────────────────────────────────

    private static ScoreDimension? ComputeRiskPosition(StockAnalysisData data)
    {
        var finviz = data.LatestFinviz;
        var tr = data.LatestTipRanks;

        // Beta — moderate beta preferred (lower risk)
        double? betaRisk = null;
        if (finviz?.Beta.HasValue == true)
            betaRisk = InverseSigmoid(Math.Abs(finviz.Beta.Value - 1.0), 0.3, 5);
        else if (tr?.Beta.HasValue == true)
            betaRisk = InverseSigmoid(Math.Abs(tr.Beta.Value - 1.0), 0.3, 5);

        // Debt/Equity (lower = less risk)
        double? debtRisk = null;
        var qr = GetLatestQuarterlyRatio(data);
        if (qr?.DebtToEquityRatio.HasValue == true)
            debtRisk = InverseSigmoid(qr.DebtToEquityRatio.Value, 1.0, 1.5);
        else if (finviz?.DebtToEquity.HasValue == true)
            debtRisk = InverseSigmoid((double)finviz.DebtToEquity.Value, 1.0, 1.5);

        // Short interest as risk
        double? shortRisk = null;
        if (finviz?.ShortFloat.HasValue == true)
            shortRisk = InverseSigmoid(finviz.ShortFloat.Value, 5, 0.4);
        else if (tr?.ShortInterestPercent is decimal sip)
            shortRisk = InverseSigmoid((double)sip, 5, 0.4);

        // Volatility (lower ATR/Price = less risky)
        double? volRisk = null;
        if (finviz?.Atr14.HasValue == true && finviz.Price.HasValue && finviz.Price > 0)
            volRisk = InverseSigmoid((double)(finviz.Atr14.Value / finviz.Price.Value), 0.02, 50);

        return BuildSubpillar("RiskPosition", "Risk Position", "Short interest exposure — beta and volatility zeroed per leaf backtest (inverse signals).", 3, [
            ("BetaRisk", betaRisk, 0.00),
            ("DebtRisk", debtRisk, 0.00),
            ("ShortRisk", shortRisk, 1.00),
            ("VolatilityRisk", volRisk, 0.00),
        ]);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // CONVICTION GATE
    // ══════════════════════════════════════════════════════════════════════════

    private (double? FinalScore, GateDetails Details) ApplyConvictionGate(
        double? rawScore,
        ScoreDimension? foundation,
        ScoreDimension? currentSignal,
        ScoreDimension? signalMomentum,
        ScoreDimension? relativePositioning,
        StockAnalysisData data)
    {
        if (!rawScore.HasValue) return (null, new GateDetails());

        // Gate 0 — Foundation Floor: if foundation < 30, cap final score at 60
        double foundationGate = 1.0;
        if (foundation?.Score is double fs && fs < 30)
            foundationGate = Math.Min(1.0, 60.0 / Math.Max(rawScore.Value, 1));

        // Gate 1 — Confluence: multiple pillars positive + breakout convergence bonus
        double confluence = 1.0;
        int positiveSignals = 0;
        if (foundation?.Score is double fsGate1 && fsGate1 > 55) positiveSignals++;
        if (currentSignal?.Score is double cs && cs > 55) positiveSignals++;
        if (signalMomentum?.Score is double sm && sm > 55) positiveSignals++;
        if (relativePositioning?.Score is double rp && rp > 55) positiveSignals++;

        // Multi-signal convergence: when foundation is solid AND momentum/volume/sector all confirm
        var breakoutLeaf = signalMomentum?.SubScores.FirstOrDefault(d => d.Name == "BreakoutReadiness");
        var volumeLeaf = signalMomentum?.SubScores.FirstOrDefault(d => d.Name == "VolumeAccumulation");
        var sectorLeaf = relativePositioning?.SubScores.FirstOrDefault(d => d.Name == "SectorRelativeStrength");
        int convergenceCount = 0;
        if (foundation?.Score is > 50) convergenceCount++;
        if (breakoutLeaf?.Score is > 60) convergenceCount++;
        if (volumeLeaf?.Score is > 60) convergenceCount++;
        if (sectorLeaf?.Score is > 60) convergenceCount++;
        if (signalMomentum?.Score is > 60) convergenceCount++;

        if (convergenceCount >= 4) confluence = 1.15;       // Strong convergence: everything aligning
        else if (positiveSignals >= 3) confluence = 1.05;   // Triple pillar convergence
        else if (positiveSignals == 0) confluence = 0.90;   // Zero convergence penalty

        // Gate 2 — Risk Dampening: if short interest high + insider selling + declining momentum
        double riskDampening = 1.0;
        var tr = data.LatestTipRanks;
        bool highShort = data.LatestFinviz?.ShortFloat > 15 || (tr?.ShortInterestPercent is decimal si && si > 15);
        bool insiderSelling = tr?.InsiderSellCount3M > tr?.InsiderBuyCount3M * 3;
        bool decliningMomentum = signalMomentum?.Score is double smScore && smScore < 35;
        int riskFlags = (highShort ? 1 : 0) + (insiderSelling ? 1 : 0) + (decliningMomentum ? 1 : 0);
        if (riskFlags >= 2) riskDampening = 0.85;
        else if (riskFlags == 3) riskDampening = 0.75;

        // Gate 3 — Coherence: flag if current signal and momentum disagree strongly
        double coherence = 1.0;
        bool conflictFlagged = false;
        if (currentSignal?.Score is double csScore && signalMomentum?.Score is double smVal)
        {
            double divergence = Math.Abs(csScore - smVal);
            if (divergence > 30)
            {
                coherence = 0.92;
                conflictFlagged = true;
            }
        }

        // Gate 4 — Earnings Proximity: if next earnings within 14 days, reduce certainty slightly
        double earningsProximity = 1.0;
        var nextEarnings = data.LatestZacks?.NextEarningsDate
            ?? data.LatestFinviz?.NextEarningsDate;
        if (nextEarnings.HasValue)
        {
            int daysToEarnings = nextEarnings.Value.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
            if (daysToEarnings is >= 0 and <= 14) earningsProximity = 0.95;
        }

        // Gate 5 — Price Target Purity: if PT upside is driven by price drop (not PT raise), dampen
        double ptPurity = 1.0;
        if (tr?.AnalystUpsidePercent > 30 && data.LatestFinviz?.PerfMonth < -10)
            ptPurity = 0.92; // High upside is just because price fell, not PT raised

        double totalMultiplier = foundationGate * confluence * riskDampening * coherence * earningsProximity * ptPurity;

        // Gate 6 — Momentum Exhaustion: penalize stocks that ran hard but are now rolling over.
        // This catches the post-peak trap where trailing momentum signals stay lit after the turn.
        double momentumExhaustion = 1.0;
        var finviz = data.LatestFinviz;
        if (finviz is not null)
        {
            bool quarterRunWeekDrop = finviz.PerfQuarter is > 0.20 && finviz.PerfWeek is < -0.05;
            bool halfRunMonthDrop = finviz.PerfHalfYear is > 0.30 && finviz.PerfMonth is < -0.08;
            bool yearRunQuarterDrop = finviz.PerfYear is > 0.40 && finviz.PerfQuarter is < -0.10;

            int exhaustionFlags = (quarterRunWeekDrop ? 1 : 0) + (halfRunMonthDrop ? 1 : 0) + (yearRunQuarterDrop ? 1 : 0);
            if (exhaustionFlags >= 2) momentumExhaustion = 0.82;       // strong post-peak pattern
            else if (exhaustionFlags == 1) momentumExhaustion = 0.90;  // early warning
        }

        totalMultiplier *= momentumExhaustion;

        // Gate 7 — Macro Regime (F27.4): adjust conviction based on market-wide conditions.
        // Yield curve inversion, VIX spikes, and rate hikes dampen conviction (0.85);
        // healthy yield curve, low VIX, and stable/declining rates boost conviction (1.15).
        // Pre-computed externally and attached to StockAnalysisData.
        double macroRegime = data.MacroRegimeMultiplier ?? 1.0;
        totalMultiplier *= macroRegime;

        double finalScore = Math.Clamp(rawScore.Value * totalMultiplier, 0, 100);

        var details = new GateDetails
        {
            FoundationGate = foundationGate,
            Confluence = confluence,
            RiskDampening = riskDampening,
            Coherence = coherence,
            EarningsProximity = earningsProximity,
            PtPurity = ptPurity,
            MomentumExhaustion = momentumExhaustion,
            MacroRegime = macroRegime,
            ConflictFlagged = conflictFlagged,
        };

        return (Math.Round(finalScore, 1), details);
    }

    internal record struct GateDetails
    {
        public double FoundationGate { get; init; } = 1.0;
        public double Confluence { get; init; } = 1.0;
        public double RiskDampening { get; init; } = 1.0;
        public double Coherence { get; init; } = 1.0;
        public double EarningsProximity { get; init; } = 1.0;
        public double PtPurity { get; init; } = 1.0;
        public double MomentumExhaustion { get; init; } = 1.0;
        public double MacroRegime { get; init; } = 1.0;
        public bool ConflictFlagged { get; init; } = false;

        public GateDetails() { }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // SHARED HELPERS
    // ══════════════════════════════════════════════════════════════════════════

    // ── Gem Boost Registry ───────────────────────────────────────────────────
    // Proven high-alpha leaves get a weight bonus proportional to their score.
    // This lets sub-pillar scores exceed what pure weighted averaging produces
    // when a stock truly excels on the signals that matter most.
    //
    // The boost uses a continuous quadratic function: boost = maxBoost × (score/100)²
    // This means: score 25 → 6% of max, score 50 → 25% of max, score 75 → 56% of max, score 100 → 100% of max.
    // Combined with the sub-pillar score stretch, gems scoring high get meaningfully amplified.
    //
    // Examples for Momentum12M (maxBoost=0.40):
    //   Score  25 → boost = 0.40 × 0.0625 = 0.025 →  2.5% weight increase
    //   Score  50 → boost = 0.40 × 0.25   = 0.10  → 10.0% weight increase
    //   Score  60 → boost = 0.40 × 0.36   = 0.144 → 14.4% weight increase
    //   Score  75 → boost = 0.40 × 0.5625 = 0.225 → 22.5% weight increase
    //   Score  90 → boost = 0.40 × 0.81   = 0.324 → 32.4% weight increase
    //   Score 100 → boost = 0.40 × 1.0    = 0.40  → 40.0% weight increase

    /// <summary>MaxBoost — the maximum weight multiplier bonus when the leaf scores 100/100.</summary>
    private static readonly Dictionary<string, double> GemBoostRegistry = new(StringComparer.Ordinal)
    {
        // Tier 1: strongest backtested alpha — max boost 40%
        ["Momentum12M"]                 = 0.40,
        ["RsRating"]                    = 0.40,   // fixed: was "RSRating" (key mismatch, boost never fired); skip-period +23.28%
        ["UpsideImprovement"]           = 0.38,
        ["RevenueSurpriseAcceleration"] = 0.36,
        ["BeatStreak"]                  = 0.36,   // raised from 0.28: 5.00× breakout lift in every scenario
        ["SmartScore"]                  = 0.35,

        // Tier 2: strong directional signals — max boost 28-34%
        ["EpsSurpriseTrend"]            = 0.34,
        ["PTRaiseRatio30D"]             = 0.32,
        ["QualityWeightedConsensus"]    = 0.32,
        ["ZacksRankWeeklyDelta"]        = 0.32,   // new: activated 2026-07-09; 4.85× breakout lift (streak 8d)
        ["PutCallRatio"]                = 0.30,
        ["EpsSurpriseAcceleration"]     = 0.30,
        ["MediaBullishRatio"]           = 0.30,
        ["SellDeclineTrend"]            = 0.30,   // raised from 0.20: 4.4–4.6× breakout lift
        ["SmartScoreWeeklyDelta"]       = 0.28,   // new: activated 2026-07-09

        // Tier 3: solid confirmation signals — max boost 18-27%
        ["FinraShortChange"]            = 0.24,
        ["EpsGrowthYoYLatest"]          = 0.24,
        ["CoverageBreadth"]             = 0.22,   // new: enabled 2026-07-09
        // "PegRatio" removed: leaf weight is 0.00 in ComputeValuation (confirmed inverse, sub-pillar
        // disabled) so ApplyGemBoost's baseWeight<=0 guard meant this entry never fired — dead registry entry.
        ["Momentum6M"]                  = 0.22,
        ["EpsCurveShape"]               = 0.22,

        // Tier 4: supporting context signals — max boost 14-20%
        ["GrossMarginTrend"]            = 0.20,
        ["NetMarginSlope8Q"]            = 0.20,
        ["AllSellAbsence"]              = 0.20,
        ["BestSellAbsence"]             = 0.20,
        ["DividendConsistency"]         = 0.18,
        ["SmartScoreDelta"]             = 0.18,
        ["EpsGrowthAcceleration"]       = 0.16,
        ["BuyRatioTrend"]               = 0.16,
        ["SellCountDecline"]            = 0.14,
        ["ShortVolumeRatioTrend"]       = 0.14,
    };

    /// <summary>
    /// Returns the effective weight for a leaf, boosted if it's a proven gem signal scoring well.
    /// Uses a quadratic curve: boost = maxBoost × (score01)². This gives near-zero boost for
    /// mediocre scores and accelerating boost for high scores — a score of 51 vs 74 now gets
    /// meaningfully different treatment (6.5% vs 27.4% of maxBoost for a Tier 1 gem).
    /// </summary>
    private static double ApplyGemBoost(string leafName, double? score01, double baseWeight)
    {
        if (baseWeight <= 0 || score01 is not double s || s <= 0)
            return baseWeight;

        if (!GemBoostRegistry.TryGetValue(leafName, out var maxBoost))
            return baseWeight;

        // Quadratic: boost fraction grows as score² — strong discrimination above 50
        double boostFraction = maxBoost * s * s;

        // Clamp to prevent runaway
        boostFraction = Math.Min(boostFraction, 0.45);

        return baseWeight * (1.0 + boostFraction);
    }

    /// <summary>
    /// Creates a subpillar <see cref="ScoreDimension"/> from a list of (name, value01, weight) leaves.
    /// Values are expected in [0, 1] and are scaled to [0, 100] for the ScoreDimension model.
    /// Proven gem leaves receive a weight boost proportional to their score.
    /// After averaging, the sub-pillar score is stretched via a power curve to expand
    /// the compressed 40–65 range into a discriminating 20–85 range.
    /// </summary>
    private static ScoreDimension? BuildSubpillar(
        string name, string label, string description, int order,
        IReadOnlyList<(string Name, double? Value, double Weight)> leaves)
    {
        // Display dimensions use base weights (so UI shows the declared weight)
        var leafDimensions = leaves
            .Select((l, i) => new ScoreDimension(
                l.Name, l.Name, "", i,
                l.Value.HasValue ? Math.Round(l.Value.Value * 100.0, 1) : null,
                l.Weight, []))
            .ToArray();

        // Scoring uses boosted weights for gem leaves
        var boostedItems = leaves
            .Select(l => (
                Value: l.Value.HasValue ? (double?)(l.Value.Value * 100.0) : null,
                Weight: ApplyGemBoost(l.Name, l.Value, l.Weight)))
            .ToList();

        var rawScore = WeightedAverage(boostedItems);

        // Apply non-linear stretch: expands the compressed 40-65 distribution
        var score = rawScore.HasValue ? (double?)StretchScore(rawScore.Value) : null;

        return score.HasValue
            ? new ScoreDimension(name, label, description, order, Math.Round(score.Value, 1), 0, leafDimensions)
            : null;
    }

    /// <summary>
    /// Aggregates subpillars into a pillar dimension.
    /// </summary>
    private static ScoreDimension? AggregateSubpillars(
        string name, string label, string description, int order,
        IReadOnlyList<(ScoreDimension? SubPillar, double Weight)> subpillars)
    {
        var items = subpillars
            .Select(sp => (sp.SubPillar?.Score, sp.Weight))
            .ToList();

        var score = WeightedAverage(items);
        var children = subpillars
            .Where(sp => sp.SubPillar is not null)
            .Select(sp => sp.SubPillar! with { Weight = sp.Weight })
            .ToArray();

        return score.HasValue
            ? new ScoreDimension(name, label, description, order, Math.Round(score.Value, 1), 0, children)
            : null;
    }

    // ── Null-safe sigmoid/inverse helpers ─────────────────────────────────────

    private static double? NullSigmoid(double? value, double midpoint, double steepness) =>
        value.HasValue ? Sigmoid(value.Value, midpoint, steepness) : null;

    private static double? NullInverseSigmoid(double? value, double midpoint, double steepness) =>
        value.HasValue ? InverseSigmoid(value.Value, midpoint, steepness) : null;

    // ── Earnings helpers ─────────────────────────────────────────────────────

    private static IReadOnlyList<TipRanksEarningsRecord> GetLastNQuarters(
        IReadOnlyList<TipRanksEarningsRecord> records, int n) =>
        records
            .Where(r => r.EpsActual.HasValue)
            .OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter)
            .Take(n)
            .ToList();

    private static double? BeatRate(
        IReadOnlyList<TipRanksEarningsRecord> records,
        Func<TipRanksEarningsRecord, double?> actual,
        Func<TipRanksEarningsRecord, double?> estimate)
    {
        int total = 0, beats = 0;
        foreach (var r in records)
        {
            if (actual(r) is double a && estimate(r) is double e)
            {
                total++;
                if (a > e) beats++;
            }
        }
        return total >= 2 ? (double)beats / total : null;
    }

    private static double? AvgSurprise(
        IReadOnlyList<TipRanksEarningsRecord> records,
        Func<TipRanksEarningsRecord, double?> surprisePct)
    {
        var values = records.Select(surprisePct).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return values.Count >= 2 ? values.Average() / 100.0 : null; // Convert from % to fraction
    }

    private static (double? EpsGrowthLatest, double? EpsGrowthPrior,
                     double? RevenueGrowthLatest,
                     double? EpsGrowthAcceleration, double? RevenueGrowthAcceleration)
        ComputeYoYGrowth(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var byKey = records.ToDictionary(r => (r.FiscalYear, r.FiscalQuarter), r => r);
        var sorted = records
            .Where(r => r.EpsActual.HasValue)
            .OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter)
            .Take(2)
            .ToList();

        double? epsLatest = null, epsPrior = null, revLatest = null;

        if (sorted.Count >= 1)
        {
            var latest = sorted[0];
            if (byKey.TryGetValue((latest.FiscalYear - 1, latest.FiscalQuarter), out var yoyPrev))
            {
                epsLatest = ScoringPrimitives.Growth(latest.EpsActual, yoyPrev.EpsActual);
                revLatest = ScoringPrimitives.Growth(latest.RevenueActual, yoyPrev.RevenueActual);
            }
        }

        if (sorted.Count >= 2)
        {
            var prior = sorted[1];
            if (byKey.TryGetValue((prior.FiscalYear - 1, prior.FiscalQuarter), out var yoyPrev))
                epsPrior = ScoringPrimitives.Growth(prior.EpsActual, yoyPrev.EpsActual);
        }

        double? epsAccel = epsLatest.HasValue && epsPrior.HasValue ? epsLatest.Value - epsPrior.Value : null;
        // Revenue acceleration requires 2 quarters of YoY comparison
        double? revAccel = null;
        if (sorted.Count >= 2 && revLatest.HasValue)
        {
            var prior = sorted[1];
            if (byKey.TryGetValue((prior.FiscalYear - 1, prior.FiscalQuarter), out var yoyPrev))
            {
                var revPrior = ScoringPrimitives.Growth(prior.RevenueActual, yoyPrev.RevenueActual);
                revAccel = revPrior.HasValue ? revLatest.Value - revPrior.Value : null;
            }
        }

        return (epsLatest, epsPrior, revLatest, epsAccel, revAccel);
    }

    private static double? ComputeEpsEstimateConfidence(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var last4 = GetLastNQuarters(records, 4);
        var estimates = last4.Where(r => r.EpsEstimate.HasValue).Select(r => r.EpsEstimate!.Value).ToList();
        if (estimates.Count < 3) return null;

        var avg = estimates.Average();
        if (Math.Abs(avg) < 0.001) return 0.5; // Can't compute CoV when estimate ≈ 0

        var stdDev = Math.Sqrt(estimates.Average(e => (e - avg) * (e - avg)));
        var cov = Math.Abs(stdDev / avg);
        return 1.0 - Math.Clamp(cov, 0, 0.4) / 0.4; // cov=0 → 1.0, cov≥0.4 → 0.0
    }

    private static double? ComputeSurpriseAcceleration(
        IReadOnlyList<TipRanksEarningsRecord> records,
        Func<TipRanksEarningsRecord, double?> surprisePct)
    {
        var values = records
            .Where(r => surprisePct(r).HasValue)
            .OrderBy(r => r.FiscalYear).ThenBy(r => r.FiscalQuarter)
            .TakeLast(6)
            .Select(r => surprisePct(r)!.Value)
            .ToList();

        return values.Count >= 3 ? CalculationUtilities.OlsSlope(values.ToList()) : null;
    }

    private static TipRanksQuarterlyRatio? GetLatestQuarterlyRatio(StockAnalysisData data) =>
        data.QuarterlyRatios
            .OrderByDescending(q => q.FiscalYear)
            .ThenByDescending(q => q.FiscalPeriod)
            .FirstOrDefault();

    private static (int? SegmentCount, double? Hhi, double? TopDependency, double? Consistency)
        ComputeSegmentMetrics(IReadOnlyList<TipRanksKpi> kpis)
    {
        if (kpis.Count == 0) return (null, null, null, null);

        // Get latest quarter's revenue KPIs grouped by segment
        var latestDate = kpis.Max(k => k.Date);
        var latestKpis = kpis
            .Where(k => k.Date == latestDate && k.Value > 0)
            .GroupBy(k => k.KpiGroup, StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Group = g.Key, Total = g.Sum(k => (double)k.Value) })
            .ToList();

        if (latestKpis.Count == 0) return (null, null, null, null);

        var totalRevenue = latestKpis.Sum(k => k.Total);
        if (totalRevenue <= 0) return (latestKpis.Count, null, null, null);

        var shares = latestKpis.Select(k => k.Total / totalRevenue).ToList();
        var hhi = 1.0 - shares.Sum(s => s * s); // 1 - HHI = diversification score
        var topDependency = 1.0 - shares.Max(); // 1 - largest share

        return (latestKpis.Count, hhi, topDependency, null);
    }

    // ── Consensus/Analyst helpers ─────────────────────────────────────────────

    /// <summary>
    /// Quality-weighted analyst consensus within a trailing window.
    /// Default parameters (90, 0) preserve the original "last 90 days" behaviour.
    /// Passing (180, 90) computes the prior 90-day window (91-180 days ago), used to derive
    /// <c>QualityWeightedConsensusDelta</c> — is the quality-weighted consensus itself improving?
    /// </summary>
    private static double? ComputeQualityWeightedConsensus(IReadOnlyList<TipRanksAnalystRating> ratings, int windowStartDaysAgo = 90, int windowEndDaysAgo = 0)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-windowStartDaysAgo));
        var end = windowEndDaysAgo > 0 ? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-windowEndDaysAgo)) : (DateOnly?)null;
        var recent = ratings
            .Where(a => a.Date >= start && (end is null || a.Date < end) && a.AnalystSuccessRate.HasValue)
            .ToList();
        if (recent.Count == 0) return null;

        double weightedSum = 0, totalWeight = 0;
        foreach (var a in recent)
        {
            double quality = a.AnalystSuccessRate!.Value;
            double ratingVal = a.NewRating.Contains("Buy", StringComparison.OrdinalIgnoreCase) ? 1.0
                : a.NewRating.Contains("Hold", StringComparison.OrdinalIgnoreCase) ? 0.5
                : a.NewRating.Contains("Sell", StringComparison.OrdinalIgnoreCase) ? 0.0
                : 0.5;
            weightedSum += ratingVal * quality;
            totalWeight += quality;
        }
        return totalWeight > 0 ? weightedSum / totalWeight : null;
    }

    private static double? MapConsensusRating(TipRanksConsensusSnapshot snapshot)
    {
        int total = snapshot.BuyCount + snapshot.HoldCount + snapshot.SellCount;
        if (total == 0) return null;
        // Weighted: Buy=1, Hold=0.5, Sell=0
        return ((double)snapshot.BuyCount + 0.5 * snapshot.HoldCount) / total;
    }

    // ── Blogger helpers ───────────────────────────────────────────────────────

    private static double? ComputeBloggerQualityWeighted(IReadOnlyList<TipRanksBloggerPost> bloggers)
    {
        if (bloggers.Count == 0) return null;
        var withRate = bloggers.Where(b => b.BloggerSuccessRate.HasValue).ToList();
        if (withRate.Count == 0) return null;

        double weightedSum = 0, totalWeight = 0;
        foreach (var b in withRate)
        {
            double quality = b.BloggerSuccessRate!.Value;
            double val = b.Position.Contains("Bullish", StringComparison.OrdinalIgnoreCase) ? 1.0
                : b.Position.Contains("Bearish", StringComparison.OrdinalIgnoreCase) ? 0.0
                : 0.5;
            weightedSum += val * quality;
            totalWeight += quality;
        }
        return totalWeight > 0 ? weightedSum / totalWeight : null;
    }

    private static double? ComputeBloggerConviction(IReadOnlyList<TipRanksBloggerPost> bloggers)
    {
        if (bloggers.Count == 0) return null;
        int bullish = bloggers.Count(b => b.Position.Contains("Bullish", StringComparison.OrdinalIgnoreCase));
        int bearish = bloggers.Count(b => b.Position.Contains("Bearish", StringComparison.OrdinalIgnoreCase));
        int total = bullish + bearish;
        return total > 0 ? (double)bullish / total : null;
    }

    // ── Technical helpers ─────────────────────────────────────────────────────

    /// <summary>
    /// RSI sweet-spot curve — continuous, no buckets.
    /// Rises linearly from 0→30 (oversold danger), peaks at 65 (momentum without overbought),
    /// then falls continuously above 70 (overbought risk).
    /// Every point between 30–100 gets a unique score, eliminating the step-bucket problem.
    /// </summary>
    private static double RsiCurve(double rsi)
    {
        const double peak = 65.0;
        const double riseStart = 20.0;
        const double fallEnd = 95.0;
        rsi = Math.Clamp(rsi, 0, 100);
        if (rsi <= riseStart) return 0.05;
        if (rsi <= peak)
            // Linear rise from riseStart→0.1 to peak→1.0
            return 0.10 + 0.90 * (rsi - riseStart) / (peak - riseStart);
        // Continuous fall from peak→1.0 to fallEnd→0.30
        return 1.0 - 0.70 * Math.Pow((rsi - peak) / (fallEnd - peak), 0.8);
    }

    /// <summary>
    /// Computes OLS slope of a nullable double series (filters nulls).
    /// Returns raw slope value (not sigmoid-transformed), or null if fewer than 2 non-null values.
    /// </summary>
    private static double? VelocityRaw(IReadOnlyList<double?> values)
    {
        var nonNull = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return nonNull.Count >= 2 ? CalculationUtilities.OlsSlope(nonNull) : null;
    }

    /// <summary>
    /// Returns a multiplier (0–1) that discounts signals when analyst or insider coverage is thin.
    /// At or above <paramref name="threshold"/> → 1.0 (full weight).
    /// Each step below threshold applies a progressive penalty.
    /// Minimum returned value is 0.1 to preserve signal direction.
    /// </summary>
    private static double CoverageMultiplier(int count, int threshold)
    {
        if (count >= threshold) return 1.0;
        var gap = threshold - count;
        var discount = gap switch
        {
            1 => 0.05,
            2 => 0.15,
            3 => 0.30,
            4 => 0.50,
            _ => 0.75,
        };
        return Math.Max(0.1, 1.0 - discount);
    }

    /// <summary>
    /// Continuous insider net buy ratio: buys / (buys + sells) from the latest TipRanks snapshot.
    /// Maps to 0–1 score via linear curve centred at 0.5 (balanced). 1.0 = all buys.
    /// </summary>
    private static double? ComputeInsiderNetBuyRatioLeaf(StockAnalysisData data)
    {
        var tr = data.LatestTipRanks;
        if (tr is null) return null;
        var buys = tr.InsiderBuyCount3M ?? 0;
        var sells = tr.InsiderSellCount3M ?? 0;
        var total = buys + sells;
        if (total == 0) return null;
        return LinearCurve((double)buys / total, 0, 1);
    }

    /// <summary>
    /// Computes the trend of a ratio extracted from a time-series (most-recent-first order).
    /// Returns [0,1] via sigmoid of slope.
    /// </summary>
    private static double? ComputeRatioTrend<T>(IReadOnlyList<T> items, Func<T, double> selector)
    {
        if (items.Count < 2) return null;
        // Reverse to chronological order for OLS
        var values = items.Select(selector).Reverse().ToList();
        var slope = CalculationUtilities.OlsSlope(values);
        return Sigmoid(slope, 0, 10);
    }
}
