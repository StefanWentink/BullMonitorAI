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
        GenerateConvictionSummary(items, pillar);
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
