using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Pure, stateless engine that generates a natural-language narrative about a stock.
/// Consumes <see cref="FourPillarResult"/>, <see cref="StockAnalysisData"/>, and
/// <see cref="SellAnalysis"/> to produce categorized <see cref="StockNarrativeItem"/>s.
///
/// Categories:
/// <list type="bullet">
///   <item><b>strength</b> — what makes this business/stock attractive</item>
///   <item><b>concern</b> — risks and structural weaknesses</item>
///   <item><b>catalyst</b> — fresh unpriced events driving near-term action</item>
///   <item><b>metric</b> — key quantitative facts worth highlighting</item>
///   <item><b>sell_signal</b> — active sell conditions from <see cref="SellAnalysis"/></item>
/// </list>
/// </summary>
internal static class StockNarrativeEngine
{
    internal static IReadOnlyList<StockNarrativeItem> Generate(
        FourPillarResult pillar,
        StockAnalysisData data,
        SellAnalysis? sellAnalysis)
    {
        var items = new List<StockNarrativeItem>(20);

        GenerateFoundationNarrative(items, pillar, data);
        GenerateCurrentSignalNarrative(items, pillar, data);
        GenerateSignalMomentumNarrative(items, pillar, data);
        GenerateRelativePositioningNarrative(items, pillar, data);
        GenerateBreakoutReadiness(items, pillar, data);
        GenerateLeafStandouts(items, pillar);
        GenerateConvictionSummary(items, pillar);
        GenerateMomentumExhaustionNarrative(items, pillar, data);
        GenerateSellSignals(items, sellAnalysis);

        return items;
    }

    /// <summary>Finds a pillar or sub-pillar score by name within the dimension tree.</summary>
    private static double? FindScore(FourPillarResult p, string pillarName, string? subPillarName = null)
    {
        var pillar = p.Pillars.FirstOrDefault(d => d.Name.Equals(pillarName, StringComparison.OrdinalIgnoreCase));
        if (subPillarName is null) return pillar?.Score;
        return pillar?.SubScores.FirstOrDefault(s => s.Name.Equals(subPillarName, StringComparison.OrdinalIgnoreCase))?.Score;
    }

    private static void GenerateFoundationNarrative(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        if (FindScore(p, "Foundation") is double f)
        {
            if (f >= 65)
                items.Add(new("strength", "positive",
                    $"Strong business foundation (score {f:F0}/100)",
                    "Profitability, balance sheet health, and competitive position all score well — this is a quality business.",
                    "foundation"));
            else if (f <= 25)
                items.Add(new("concern", "negative",
                    $"Weak business foundation (score {f:F0}/100)",
                    "Profitability or financial health is below minimum quality thresholds. Consider whether the business has a path to sustainable earnings.",
                    "foundation"));
        }

        // Profitability specifics
        if (FindScore(p, "Foundation", "Profitability") is > 75)
            items.Add(new("strength", "positive",
                "High profitability — margins and capital returns exceed peers",
                "Novy-Marx (2013): gross profitability is the single most reliable long-term return predictor.",
                "foundation"));
        else if (FindScore(p, "Foundation", "Profitability") is < 20)
            items.Add(new("concern", "negative",
                "Profitability is very low — the business is not yet earning its cost of capital",
                null, "foundation"));

        // Financial health
        if (FindScore(p, "Foundation", "FinancialHealth") is > 70)
            items.Add(new("strength", "positive",
                "Healthy balance sheet — low leverage and strong Piotroski indicators",
                null, "foundation"));
        else if (FindScore(p, "Foundation", "FinancialHealth") is < 25)
            items.Add(new("concern", "negative",
                "Balance sheet stress detected — review debt levels and interest coverage",
                null, "foundation"));

        // Quarterly momentum within foundation
        if (FindScore(p, "Foundation", "QuarterlyMomentum") is > 70)
            items.Add(new("strength", "positive",
                "Margins and revenue are accelerating quarter-over-quarter",
                "This is the operational momentum that drives re-rating cycles.",
                "foundation"));

        // EDGAR-based metrics
        var em = data.EdgarMetrics;
        if (em is not null)
        {
            if (em.RevenueCagr3Y is > 0.20 || em.RevenueCagr5Y is > 0.15)
            {
                var cagr = em.RevenueCagr5Y ?? em.RevenueCagr3Y;
                items.Add(new("metric", "positive",
                    $"Revenue CAGR is {cagr!.Value:P0}",
                    em.GrossMarginLatest is > 0 && em.GrossMarginTrend is > 0
                        ? "Revenue growth combined with expanding gross margins is a rare and powerful combination."
                        : null,
                    "foundation"));
            }

            if (em.PiotroskiScore is >= 7)
                items.Add(new("metric", "positive",
                    $"Piotroski F-Score: {em.PiotroskiScore}/9 — strong fundamental health",
                    null, "foundation"));
            else if (em.PiotroskiScore is <= 3)
                items.Add(new("metric", "negative",
                    $"Piotroski F-Score: {em.PiotroskiScore}/9 — weak fundamental signals",
                    null, "foundation"));
        }
    }

    private static void GenerateCurrentSignalNarrative(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        if (FindScore(p, "CurrentSignal") is double t)
        {
            if (t >= 70)
                items.Add(new("strength", "positive",
                    $"Strong current signals detected (score {t:F0}/100)",
                    "Analysts are revising estimates upward, institutions are accumulating, and earnings are beating expectations.",
                    "currentSignal"));
            else if (t <= 35)
                items.Add(new("concern", "negative",
                    $"Weak current signals (score {t:F0}/100)",
                    "Estimates are flat or declining, institutional flow is absent, and earnings momentum is weak.",
                    "currentSignal"));
        }

        // EPS beat streak
        var beatStreak = 0;
        foreach (var e in data.EarningsHistory)
        {
            if (e.EpsSurprisePercent is > 0) beatStreak++;
            else break;
        }
        if (beatStreak >= 4)
            items.Add(new("strength", "positive",
                $"EPS beat streak: {beatStreak} consecutive quarters of positive surprises",
                "Bernard & Thomas (1989): post-earnings drift is strongest when beats are consecutive.",
                "currentSignal"));
        else if (beatStreak == 0 && data.EarningsHistory.Count > 0 &&
                 data.EarningsHistory[0].EpsSurprisePercent is < 0)
            items.Add(new("concern", "negative",
                "Latest earnings missed estimates — broken beat streak is a negative signal",
                null, "currentSignal"));

        // Estimate revisions
        if (FindScore(p, "CurrentSignal", "EstimateRevisions") is > 75)
            items.Add(new("catalyst", "positive",
                "Analyst estimates are being revised sharply upward",
                "EPS revision momentum is the strongest short-term return predictor in the Zacks literature.",
                "currentSignal"));

        // Smart money
        if (FindScore(p, "CurrentSignal", "SmartMoney") is > 70)
            items.Add(new("strength", "positive",
                "Smart money is accumulating — insiders buying and top analysts bullish",
                "Lakonishok & Lee (2001): cluster insider buying is the strongest insider signal.",
                "currentSignal"));
    }

    private static void GenerateSignalMomentumNarrative(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        if (FindScore(p, "SignalMomentum") is double tm)
        {
            if (tm >= 65)
                items.Add(new("catalyst", "positive",
                    $"Strong signal momentum (score {tm:F0}/100) — signals are accelerating",
                    "Multiple signals are improving simultaneously — convergence premium likely.",
                    "signalMomentum"));
            else if (tm <= 20)
                items.Add(new("concern", "neutral",
                    $"Signal momentum is weak (score {tm:F0}/100)",
                    "Signals are decelerating or stagnant. Consider waiting for re-acceleration.",
                    "signalMomentum"));
        }

        // Recent insider buys
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var recentBuys = data.InsiderTransactions
            .Where(t => t.Date >= cutoff &&
                        string.Equals(t.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (recentBuys.Count >= 2)
        {
            var distinctBuyers = recentBuys.Select(t => t.InsiderName).Distinct().Count();
            items.Add(new("catalyst", "positive",
                $"{distinctBuyers} insider(s) bought shares in the last 30 days",
                "Recent insider buying with multiple participants signals management confidence.",
                "signalMomentum"));
        }

        // Recent insider sells
        var recentSells = data.InsiderTransactions
            .Where(t => t.Date >= cutoff &&
                        string.Equals(t.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (recentSells.Select(t => t.InsiderName).Distinct().Count() >= 3)
            items.Add(new("concern", "negative",
                "Multiple insiders selling shares in the last 30 days — watch for follow-through",
                null, "signalMomentum"));

        // SmartScore change
        var tr = data.LatestTipRanks;
        var prev = data.PreviousTipRanks;
        if (tr?.SmartScore is int curr && prev?.SmartScore is int ps && curr - ps >= 2)
            items.Add(new("catalyst", "positive",
                $"TipRanks SmartScore jumped from {ps} to {curr} recently",
                "A multi-point SmartScore improvement signals broad-based improving fundamentals.",
                "signalMomentum"));
        else if (tr?.SmartScore is int c && prev?.SmartScore is int p2 && c - p2 <= -2)
            items.Add(new("concern", "negative",
                $"TipRanks SmartScore dropped from {p2} to {c}",
                null, "signalMomentum"));
    }

    private static void GenerateRelativePositioningNarrative(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        if (FindScore(p, "RelativePositioning") is double env)
        {
            if (env >= 70)
                items.Add(new("strength", "positive",
                    $"Strong relative positioning (score {env:F0}/100)",
                    "Stock ranks highly vs peers on multiple dimensions — sector leader.",
                    "relativePositioning"));
            else if (env <= 35)
                items.Add(new("concern", "negative",
                    $"Weak relative positioning (score {env:F0}/100)",
                    "Stock ranks below peers — sector laggard or unfavorable technical setup.",
                    "relativePositioning"));
        }

        // Finviz-based signals
        var fv = data.LatestFinviz;
        if (fv?.Rsi14 is > 75)
            items.Add(new("concern", "negative",
                $"RSI is at {fv.Rsi14:F0} — stock is technically overbought",
                "Overbought RSI often precedes a pullback. Consider whether the current price represents an entry or a risk.",
                "environment"));
        else if (fv?.Rsi14 is < 30)
            items.Add(new("concern", "negative",
                $"RSI is at {fv.Rsi14:F0} — stock is in oversold territory",
                "Deeply oversold can mean a bounce is near, but also signals possible structural breakdown.",
                "environment"));

        if (fv?.Sma200Distance is < -0.15)
            items.Add(new("concern", "negative",
                $"Price is {Math.Abs(fv.Sma200Distance.Value):P0} below the 200-day moving average",
                "Trading well below the primary trend anchor is a bear market signal.",
                "environment"));

        if (fv?.PerfQuarter is > 0.30 && fv.PerfWeek is < -0.08)
            items.Add(new("concern", "negative",
                "Post-run exhaustion detected — strong quarter followed by sharp weekly decline",
                "This pattern often signals profit-taking or distribution after an extended move.",
                "environment"));

        // Short interest
        var si = data.LatestFinraShortInterest;
        if (si?.CurrentShortPositionQuantity is > 0 && si.AverageDailyVolumeQuantity is > 0)
        {
            var daysToCovert = (double)si.CurrentShortPositionQuantity.Value / (double)si.AverageDailyVolumeQuantity.Value;
            if (daysToCovert > 5)
                items.Add(new("metric", "negative",
                    $"Short interest is elevated — {daysToCovert:F1} days to cover",
                    "High short interest signals strong bearish conviction, but also squeeze potential.",
                    "environment"));
        }
    }

    private static void GenerateConvictionSummary(
        List<StockNarrativeItem> items,
        FourPillarResult p)
    {
        if (p.ConvictionScore is double cv)
        {
            if (cv >= 80)
                items.Add(new("strength", "positive",
                    $"ConvictionScore is very high at {cv:F0} — strong across all four pillars",
                    "When Foundation, Trajectory, Timing, and Environment all align, the probability of sustained outperformance is highest.",
                    null));
            else if (cv <= 30)
                items.Add(new("concern", "negative",
                    $"ConvictionScore is weak at {cv:F0} — multiple pillars are flagging concerns",
                    "A low ConvictionScore means the thesis lacks broad support. Review each pillar to identify the weakest link.",
                    null));
        }
    }

    /// <summary>
    /// Highlights individual leaf-level standouts — signals where this stock scores exceptionally
    /// on proven high-alpha indicators. These are the "what makes this stock special" items.
    /// </summary>
    private static void GenerateLeafStandouts(
        List<StockNarrativeItem> items,
        FourPillarResult p)
    {
        // Map of leaf names → human-readable significance when scoring >85
        var standoutDescriptions = new Dictionary<string, (string Headline, string? Detail, string Pillar)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Momentum12M"] = ("Exceptional 12-month price momentum — top of the universe",
                "Jegadeesh & Titman (1993): 12-month momentum is the strongest cross-sectional predictor of future returns.",
                "relativePositioning"),
            ["EpsSurpriseTrend"] = ("EPS surprises are accelerating — each quarter beats estimates by more",
                "Consistently increasing surprise magnitudes signal an underestimated compounder.",
                "signalMomentum"),
            ["RevenueSurpriseAcceleration"] = ("Revenue surprise magnitude is accelerating",
                "When revenue beats are growing, the business is expanding faster than the market expects.",
                "currentSignal"),
            ["UpsideImprovement"] = ("Analyst upside is expanding — price targets rising faster than the stock",
                "Rising upside despite stock gains means analysts are chasing the stock higher.",
                "signalMomentum"),
            ["PTRaiseRatio30D"] = ("Overwhelmingly more PT raises than cuts in the last 30 days",
                null, "signalMomentum"),
            ["PutCallRatio"] = ("Very low put/call ratio — options market is strongly bullish",
                "Options traders are betting on continued upside with minimal hedging.",
                "currentSignal"),
            ["SmartScore"] = ("TipRanks SmartScore is exceptional — consensus across analysts, insiders, and fundamentals",
                "Leaf backtest: SmartScore has 100% quintile monotonicity across all horizons — the most reliable composite signal.",
                "currentSignal"),
            ["MediaBullishRatio"] = ("Strong bullish media coverage — historically a powerful 4-8 week return predictor",
                "Leaf backtest: +19% spread at 4w, +33% at 8w with 100% monotonicity. Caution: this signal tends to mean-revert after 12 weeks — treat as a short-to-medium term strength, not a permanent advantage.",
                "currentSignal"),
            ["PegRatio"] = ("PEG ratio is very attractive — growth is cheap relative to the market",
                "Peter Lynch's favorite metric: PEG < 1 suggests growth is undervalued.",
                "currentSignal"),
            ["EpsCurveShape"] = ("Smooth, upward EPS trajectory from filed EDGAR data — consistent compounder",
                "High R² on the EPS curve means predictable growth, not lumpy or cyclical earnings.",
                "foundation"),
            ["GrossMarginTrend"] = ("Gross margins are expanding — moat widening signal from EDGAR filings",
                null, "foundation"),
            ["NetMarginSlope8Q"] = ("Net margins expanding quarter-over-quarter — operating leverage building",
                "Leaf backtest: +13.7% 12-week delta spread with 75% monotonicity.",
                "foundation"),
            ["SgaToRevenueTrend"] = ("SGA-to-revenue declining — operating leverage improving from EDGAR filings",
                "Leaf backtest: #1 delta signal in the engine — +18.1% 12-week spread with 100% monotonicity.",
                "foundation"),
            ["PiotroskiScore"] = ("High Piotroski F-Score — strong fundamental health checklist from EDGAR",
                "Piotroski (2000): high F-Score stocks outperform low F-Score by ~7.5% annually.",
                "relativePositioning"),
            ["BeatStreak"] = ("Long EPS beat streak — consistently exceeding analyst expectations",
                "Bernard & Thomas (1989): consecutive beats create the strongest post-earnings drift.",
                "signalMomentum"),
            ["FinraShortChange"] = ("Short interest declining rapidly — bearish bets are unwinding",
                "Falling shorts signal bears are capitulating — potential for short squeeze dynamics.",
                "signalMomentum"),
            ["AllSellAbsence"] = ("Zero analyst sell ratings — unanimous non-bearish consensus",
                "Breakout backtest: 4.5× lift — the single strongest pre-breakout signal identified empirically.",
                "currentSignal"),
            ["SellDeclineTrend"] = ("Sell ratings declining — analyst bears are capitulating",
                "Breakout backtest: 4.5× lift — declining sells combined with zero sells is the strongest breakout precursor.",
                "signalMomentum"),
            ["DividendConsistency"] = ("Consistent dividend payments — financial health and management confidence",
                "Breakout backtest: 4.0× lift — consistent dividends signal stable cash generation and low bankruptcy risk.",
                "foundation"),
            ["InsiderConsensus90D"] = ("Insider buying consensus — multiple insiders purchasing shares",
                "Breakout backtest: 2.3× lift — cluster insider buying is the strongest insider signal.",
                "currentSignal"),
        };

        foreach (var pillar in p.Pillars)
        {
            if (pillar.SubScores is null) continue;
            foreach (var sub in pillar.SubScores)
            {
                if (sub.SubScores is null) continue;
                foreach (var leaf in sub.SubScores)
                {
                    if (leaf.Weight > 0 && leaf.Score is > 85 &&
                        standoutDescriptions.TryGetValue(leaf.Name, out var desc))
                    {
                        items.Add(new("strength", "positive",
                            $"⭐ {desc.Headline} (score {leaf.Score:F0}/100)",
                            desc.Detail,
                            desc.Pillar));
                    }
                }
            }
        }

        // Also flag exceptionally weak leaves on important signals (< 15)
        var weakDescriptions = new Dictionary<string, (string Headline, string Pillar)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Momentum12M"] = ("12-month price momentum is very weak — stock is lagging the market", "relativePositioning"),
            ["EpsSurpriseTrend"] = ("EPS surprises are deteriorating — each quarter is a smaller beat or a miss", "signalMomentum"),
            ["SmartScore"] = ("TipRanks SmartScore is very low — composite analyst/insider/fundamental signal is negative", "currentSignal"),
            ["AllSellAbsence"] = ("Analyst sell ratings present — breakout backtest shows this is the strongest anti-breakout signal (4.5× negative lift)", "currentSignal"),
            ["BeatStreak"] = ("No earnings beat streak — next report is a risk event, not a catalyst", "signalMomentum"),
        };

        foreach (var pillar in p.Pillars)
        {
            if (pillar.SubScores is null) continue;
            foreach (var sub in pillar.SubScores)
            {
                if (sub.SubScores is null) continue;
                foreach (var leaf in sub.SubScores)
                {
                    if (leaf.Weight > 0 && leaf.Score is < 15 &&
                        weakDescriptions.TryGetValue(leaf.Name, out var desc))
                    {
                        items.Add(new("concern", "negative",
                            $"⚠ {desc.Headline} (score {leaf.Score:F0}/100)",
                            null, desc.Pillar));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Detects breakout-readiness signal combinations based on empirical backtest findings.
    /// High-lift signals that converge create a "breakout-ready" setup — surfaces this in plain English.
    /// Empirical lifts: AllSellAbsence (4.5×), SellDeclineTrend (4.5×), ZacksRank (3.4×),
    /// DividendConsistency (4.0×), InsiderBuyers (2.3×), EpsBeatStreak (2.2×), RSI sweet spot (2.2×).
    /// </summary>
    private static void GenerateBreakoutReadiness(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        // Collect breakout-readiness signals with their empirical lift weights
        var readinessSignals = new List<(string Description, double Lift, bool Active)>();

        // 1. AllSellAbsence (4.5× lift) — zero sell ratings
        var tr = data.LatestTipRanks;
        bool zeroSells = tr is not null && (tr.AnalystSellCount ?? 0) == 0 &&
                         (tr.AnalystBuyCount ?? 0) + (tr.AnalystHoldCount ?? 0) > 0;
        readinessSignals.Add(("No analyst sells — all covering analysts rate Buy or Hold", 4.5, zeroSells));

        // 2. SellDeclineTrend (4.5× lift) — sell count declining vs prior snapshot
        bool sellDeclining = tr is not null && data.PreviousTipRanks is not null &&
                             (tr.AnalystSellCount ?? 0) < (data.PreviousTipRanks.AnalystSellCount ?? 1);
        readinessSignals.Add(("Analyst sell ratings declining — bears are capitulating", 4.5, sellDeclining));

        // 3. ZacksRank 1-2 (3.4× lift)
        bool strongZacks = data.LatestZacks?.ZacksRank is 1 or 2;
        string zacksLabel = data.LatestZacks?.ZacksRank == 1 ? "Strong Buy" : "Buy";
        readinessSignals.Add(($"Zacks Rank is {zacksLabel} — estimate revisions are strongly positive", 3.4, strongZacks));

        // 4. DividendConsistency (4.0× lift) — paying dividends consistently
        var dividends = data.Dividends;
        bool consistentDividends = dividends.Count >= 4 &&
            dividends.OrderByDescending(d => d.Date).Take(4).All(d => d.Amount > 0);
        readinessSignals.Add(("Consistent dividend payer — financial health and management confidence", 4.0, consistentDividends));

        // 5. InsiderBuyers (2.3× lift) — multiple insiders buying in 90 days
        var cutoff90 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90));
        int insiderBuyers = data.InsiderTransactions
            .Where(t => t.Date >= cutoff90 && t.TransactionType.Contains("Buy", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.InsiderName)
            .Distinct()
            .Count();
        readinessSignals.Add(($"{insiderBuyers} insider(s) buying in last 90 days — skin in the game", 2.3, insiderBuyers >= 2));

        // 6. EPS Beat Streak (2.2× lift)
        int beatStreak = 0;
        foreach (var e in data.EarningsHistory.OrderByDescending(e => e.FiscalYear).ThenByDescending(e => e.FiscalQuarter))
        {
            if (e.EpsSurprisePercent is > 0) beatStreak++;
            else break;
        }
        readinessSignals.Add(($"{beatStreak} consecutive EPS beats — proven execution", 2.2, beatStreak >= 4));

        // 7. RSI sweet spot 40-65 (2.2× lift)
        double? rsi = data.LatestFinviz?.Rsi14;
        bool rsiSweet = rsi is >= 40 and <= 65;
        readinessSignals.Add(($"RSI at {rsi:F0} — in momentum sweet spot without overextension", 2.2, rsiSweet));

        // 8. Low news buzz (2.5× inverted lift) — under the radar
        bool lowBuzz = tr?.NewsBuzzRatio is < 0.3;
        readinessSignals.Add(("Low news buzz — stock is under the radar, discovery upside", 2.5, lowBuzz));

        // Count active signals
        var activeSignals = readinessSignals.Where(s => s.Active).ToList();
        int activeCount = activeSignals.Count;

        // Only report if significant convergence (3+ high-lift signals active)
        if (activeCount >= 3)
        {
            double weightedReadiness = activeSignals.Sum(s => s.Lift) / readinessSignals.Sum(s => s.Lift);
            int readinessPercent = (int)(weightedReadiness * 100);

            items.Add(new("catalyst", "positive",
                $"🎯 Breakout Readiness: {activeCount}/{readinessSignals.Count} signals active ({readinessPercent}% weighted)",
                "Multiple empirically-validated breakout precursors are firing simultaneously — historically this combination precedes 10-25% moves within 4-12 weeks.",
                null));

            // Add top 3 active signals as individual strengths (sorted by lift)
            foreach (var signal in activeSignals.OrderByDescending(s => s.Lift).Take(3))
            {
                items.Add(new("strength", "positive",
                    $"🎯 {signal.Description}",
                    $"Empirical lift: {signal.Lift:F1}× — breakout stocks are {signal.Lift:F1}× more likely to score in the top quintile on this signal.",
                    null));
            }
        }

        // Also flag anti-breakout conditions (high-lift signals scoring poorly)
        bool hasSells = tr is not null && (tr.AnalystSellCount ?? 0) >= 2;
        bool rsiOverbought = rsi is > 75;
        bool highBuzz = tr?.NewsBuzzRatio is > 1.5;

        var antiSignals = new List<string>();
        if (hasSells) antiSignals.Add($"{tr!.AnalystSellCount} analyst sell rating(s) — contrarian headwind (4.5× negative lift)");
        if (rsiOverbought) antiSignals.Add($"RSI overbought at {rsi:F0} — momentum stretched, pullback risk (2.2× negative lift)");
        if (highBuzz) antiSignals.Add("High news buzz — already well-known, limited discovery upside (2.5× negative lift)");

        foreach (var anti in antiSignals)
        {
            items.Add(new("concern", "negative",
                $"⚠ {anti}",
                "Breakout backtest: this condition is rare in stocks that break out — it's a statistical headwind.",
                null));
        }
    }

    /// <summary>
    /// Warns about momentum exhaustion gate when active.
    /// </summary>
    private static void GenerateMomentumExhaustionNarrative(
        List<StockNarrativeItem> items,
        FourPillarResult p,
        StockAnalysisData data)
    {
        if (p.MomentumExhaustionMultiplier < 1.0)
        {
            var penalty = (1.0 - p.MomentumExhaustionMultiplier) * 100;
            var fv = data.LatestFinviz;
            var detail = fv is not null
                ? $"Week: {fv.PerfWeek:+0.0%;-0.0%}, Month: {fv.PerfMonth:+0.0%;-0.0%}, Quarter: {fv.PerfQuarter:+0.0%;-0.0%}, Year: {fv.PerfYear:+0.0%;-0.0%}"
                : null;

            items.Add(new("concern", "negative",
                $"⚡ Momentum Exhaustion: -{penalty:F0}% ConvictionScore penalty — stock appears to be rolling over after a strong run",
                detail,
                null));
        }
    }

    private static void GenerateSellSignals(
        List<StockNarrativeItem> items,
        SellAnalysis? sellAnalysis)
    {
        if (sellAnalysis is null) return;

        foreach (var c in sellAnalysis.Conditions.Where(c => c.IsMet))
        {
            items.Add(new("sell_signal", "negative",
                c.Description,
                c.Detail,
                null));
        }
    }
}
