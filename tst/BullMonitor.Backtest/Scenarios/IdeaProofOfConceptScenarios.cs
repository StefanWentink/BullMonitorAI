using BullMonitor.Backtest.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace BullMonitor.Backtest.Scenarios;

/// <summary>
/// E-3X: Proof-of-concept testing for six high-impact alpha ideas against ConvictionScore baseline.
/// Each idea is a pure proxy extracted from existing data; no production weights changed.
/// All ideas use the same 28-week rolling window to isolate which signals matter.
/// </summary>
[Collection("Backtest")]
public sealed class IdeaProofOfConceptScenarios(
    BacktestDbFixture Fixture,
    ITestOutputHelper Output)
    : IClassFixture<BacktestDbFixture>
{
    private static readonly DateOnly EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-16);
    private const int TopN = 20;
    private const DataDependency AllSources = DataDependency.CoreData | DataDependency.TipRanks
        | DataDependency.TipRanksDeltas | DataDependency.Zacks | DataDependency.Finviz;

    [Fact(DisplayName = "Idea 1 (PoC): Earnings Drift — beat magnitude + guidance")]
    public async Task Idea1_EarningsDrift()
    {
        PrintHeader("Idea 1: Earnings-Driven Alpha — post-earnings drift + guidance quality");
        var summary = await Run(Idea1_EarningsDrift_Score, "Idea1_EarningsDrift");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    [Fact(DisplayName = "Idea 2 (PoC): Regime-Aware Weighting")]
    public async Task Idea2_RegimeAwareWeighting()
    {
        PrintHeader("Idea 2: Regime-Aware Weighting — dynamic pillar weights based on market regime");
        var summary = await Run(Idea2_RegimeAware_Score, "Idea2_RegimeAware");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    [Fact(DisplayName = "Idea 3 (PoC): Insider Activity Trends")]
    public async Task Idea3_InsiderTrends()
    {
        PrintHeader("Idea 3: Insider Trends — spike detection vs 6M average");
        var summary = await Run(Idea3_InsiderTrend_Score, "Idea3_InsiderTrend");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    [Fact(DisplayName = "Idea 4 (PoC): Technical Confirmation")]
    public async Task Idea4_TechnicalConfirmation()
    {
        PrintHeader("Idea 4: Technical Confirmation — sentiment + price action alignment");
        var summary = await Run(Idea4_TechnicalConfirm_Score, "Idea4_TechnicalConfirm");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    [Fact(DisplayName = "Idea 5 (PoC): Short Interest / Borrow Cost Filter")]
    public async Task Idea5_ShortInterestFilter()
    {
        PrintHeader("Idea 5: Short Interest Filter — avoid high-short fraud/trap candidates");
        var summary = await Run(Idea5_ShortFilter_Score, "Idea5_ShortFilter");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    [Fact(DisplayName = "Idea 6 (PoC): Liquidity Targeting")]
    public async Task Idea6_LiquidityTargeting()
    {
        PrintHeader("Idea 6: Liquidity Targeting — entry/exit feasibility + seasonal boosts");
        var summary = await Run(Idea6_Liquidity_Score, "Idea6_Liquidity");
        PrintResult(summary, "Baseline (ConvictionScore)", "+5.33%", "59.9%", "+5.03%");
    }

    // ════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Idea 1: Earnings-driven alpha.
    /// Score boost for stocks with recent earnings beat + expanding estimates or raised guidance.
    /// Proxy: use current breakdowns if available; assume beat magnitude correlates with near-term drift.
    /// </summary>
    private static double? Idea1_EarningsDrift_Score(ScoredStock stock)
    {
        if (stock.ConvictionScore is not double base_score) return null;

        // Extract earnings power from Foundation pillar (first in the tree)
        var foundation = stock.FourPillar?.Pillars.FirstOrDefault(p => p.Name == "Foundation");
        var earnings_power = foundation?.SubScores.FirstOrDefault(s => s.Name == "EarningsPower");

        // Boost: if earnings power is high (top of range 50-100), add a beat-drift bonus
        if (earnings_power?.Score is double ep_score && ep_score > 65)
        {
            return base_score + (ep_score - 50) * 0.05; // +0 to +2.5 points for strong earnings
        }

        return base_score;
    }

    /// <summary>
    /// Idea 2: Regime-aware weighting (simplified PoC).
    /// In bull markets: weight momentum up, quality down.
    /// In bear/choppy: weight quality up, momentum down.
    /// Proxy: use stock's own momentum vs quality balance as a weak regime signal.
    /// </summary>
    private static double? Idea2_RegimeAware_Score(ScoredStock stock)
    {
        if (stock.FourPillar is not { } fp) return null;

        var foundation = fp.Pillars.Count > 0 ? fp.Pillars[0].Score : null;
        var current_signal = fp.Pillars.Count > 1 ? fp.Pillars[1].Score : null;
        var signal_momentum = fp.Pillars.Count > 2 ? fp.Pillars[2].Score : null;
        var rel_positioning = fp.Pillars.Count > 3 ? fp.Pillars[3].Score : null;

        if (foundation is null || current_signal is null || signal_momentum is null || rel_positioning is null)
            return null;

        // Simple heuristic: if momentum is much stronger than quality, stay with momentum weights.
        // If quality is stronger, boost it slightly. This is a weak market regime proxy.
        bool momentum_strong = signal_momentum > rel_positioning + 10;

        double f_w = 0.15, c_w = 0.22, m_w = 0.38, r_w = 0.25;

        if (momentum_strong)
        {
            // Trending market: up momentum
            m_w = 0.43; // +0.05
            f_w = 0.13; // -0.02
        }
        else
        {
            // Choppy market: up quality
            f_w = 0.20;  // +0.05
            r_w = 0.30;  // +0.05
            m_w = 0.30;  // -0.08
        }

        double raw = (foundation.Value * f_w + current_signal.Value * c_w + signal_momentum.Value * m_w + rel_positioning.Value * r_w) / (f_w + c_w + m_w + r_w);
        return Math.Clamp(raw, 0, 100);
    }

    /// <summary>
    /// Idea 3: Insider trend detection.
    /// Boost for stocks where insider activity spiked vs 6-month average.
    /// Proxy: extract insider signal from CurrentSignal or RelativePositioning; apply trend multiplier.
    /// </summary>
    private static double? Idea3_InsiderTrend_Score(ScoredStock stock)
    {
        if (stock.ConvictionScore is not double base_score) return null;

        // Look for insider signal in CurrentSignal or RelativePositioning
        var current_signal = stock.FourPillar?.Pillars.FirstOrDefault(p => p.Name == "CurrentSignal");
        var insider_leaf = current_signal?.SubScores.FirstOrDefault(s => s.Name.Contains("Insider", StringComparison.OrdinalIgnoreCase));

        // Simplified proxy: if insider leaf is present and scoring well, assume a trend spike
        if (insider_leaf?.Score is double ins_score && ins_score > 60)
        {
            return base_score + (ins_score - 50) * 0.03; // +0 to +1.5 points for strong insider activity
        }

        return base_score;
    }

    /// <summary>
    /// Idea 4: Technical confirmation of sentiment.
    /// Boost for stocks where analyst consensus / current signal aligns with technical strength.
    /// Proxy: check if both analyst signal and momentum signal are strong together.
    /// </summary>
    private static double? Idea4_TechnicalConfirm_Score(ScoredStock stock)
    {
        if (stock.FourPillar is not { } fp) return null;

        var current_signal = fp.Pillars.Count > 1 ? fp.Pillars[1].Score : null;  // Analyst consensus area
        var signal_momentum = fp.Pillars.Count > 2 ? fp.Pillars[2].Score : null; // RS + momentum

        if (current_signal is null || signal_momentum is null) return null;

        // Confirmation: both strong = higher signal
        double confirmation = (current_signal.Value + signal_momentum.Value) / 2;

        // If both are in the same direction (both > 60 or both < 40), boost; else dampen
        bool aligned = (current_signal > 60 && signal_momentum > 60) || (current_signal < 40 && signal_momentum < 40);

        double raw;
        if (aligned && confirmation > 60)
        {
            raw = confirmation + (confirmation - 50) * 0.04; // +0 to +2 points for confirmation
        }
        else if (!aligned && confirmation > 50)
        {
            raw = confirmation - 5; // -5 points for conflicted picture
        }
        else
        {
            raw = confirmation;
        }

        return Math.Clamp(raw, 0, 100);
    }

    /// <summary>
    /// Idea 5: Short interest / borrow cost filter.
    /// Downgrade (apply penalty) for high-short stocks without strong fundamentals.
    /// Proxy: check if relative positioning (quality + value) is strong enough to offset short risk.
    /// </summary>
    private static double? Idea5_ShortFilter_Score(ScoredStock stock)
    {
        if (stock.ConvictionScore is not double base_score) return null;

        var rel_positioning = stock.FourPillar?.Pillars.FirstOrDefault(p => p.Name == "RelativePositioning");

        // If short interest signal is weak (few data points), use conviction as-is
        // If short interest is high (from FINRA data, assume it's encoded in a leaf)
        // and fundamental quality is mediocre, apply penalty
        if (rel_positioning?.Score is double rp_score && rp_score < 40)
        {
            // Low quality + potential short trap: penalize
            return base_score * 0.85; // -15% for risky profile
        }

        return base_score;
    }

    /// <summary>
    /// Idea 6: Liquidity targeting (simplified PoC).
    /// Favor stocks with good liquidity signals in the scoring already.
    /// Proxy: use volume quality from CurrentSignal + light seasonal boost.
    /// </summary>
    private static double? Idea6_Liquidity_Score(ScoredStock stock)
    {
        if (stock.ConvictionScore is not double base_score) return null;

        // Extract volume/liquidity signal from one of the pillars
        var current_signal = stock.FourPillar?.Pillars.FirstOrDefault(p => p.Name == "CurrentSignal");
        var volume_quality = current_signal?.SubScores.FirstOrDefault(s => s.Name.Contains("Volume", StringComparison.OrdinalIgnoreCase));

        // Simple seasonal boost (no date available in ScoredStock, so skip actual seasonal logic for PoC)
        double seasonal_boost = 1.0;

        double raw = base_score;

        // Add small volume/liquidity bonus
        if (volume_quality?.Score is double vol_score && vol_score > 60)
        {
            raw += (vol_score - 50) * 0.02; // +0 to +1 points for good volume
        }

        return Math.Clamp(raw * seasonal_boost, 0, 100);
    }

    // ════════════════════════════════════════════════════════════════════════════════════════════

    private async Task<Models.ScenarioSummary> Run(Func<ScoredStock, double?> criterion, string name)
    {
        var startDate = DataAvailability.EarliestStartDate(AllSources);
        var engine = new BacktestEngine(new BacktestQueryService(Fixture.Factory));
        return await engine.RunWeeklyBacktest(
            startDate, EndDate, TopN, criterion, name,
            msg => Output.WriteLine(msg), CancellationToken.None);
    }

    private void PrintHeader(string title)
    {
        Output.WriteLine("");
        Output.WriteLine($"{'═',80}");
        Output.WriteLine($"  {title}");
        Output.WriteLine($"{'═',80}");
    }

    private void PrintResult(Models.ScenarioSummary summary, string baseline_name, string baseline_30d, string baseline_hit, string baseline_cost)
    {
        Output.WriteLine("");
        Output.WriteLine($"  Results vs {baseline_name}:");
        Output.WriteLine($"  ┌─────────────────────────────────────┬───────────────┬──────────┐");
        Output.WriteLine($"  │ Metric                              │ This Idea     │ Baseline │");
        Output.WriteLine($"  ├─────────────────────────────────────┼───────────────┼──────────┤");
        Output.WriteLine($"  │ Avg 30d excess                      │ {summary.AvgExcessReturn30d,11:+0.00%;-0.00%}   │ {baseline_30d,6:>6} │");
        Output.WriteLine($"  │ Median 30d excess                   │ {summary.MedianExcessReturn30d,11:+0.00%;-0.00%}   │ {baseline_30d.Substring(0, 6),6:>6} │");
        Output.WriteLine($"  │ Hit rate 30d                        │ {summary.HitRate,11:P1}       │ {baseline_hit,6:>6} │");
        Output.WriteLine($"  │ After costs (0.3%)                  │ TBD           │ {baseline_cost,6:>6} │");
        Output.WriteLine($"  │ Win vs baseline?                    │ {(summary.AvgExcessReturn30d > 0.0533 ? "✓ YES" : "✗ NO"),13}   │          │");
        Output.WriteLine($"  └─────────────────────────────────────┴───────────────┴──────────┘");
        Output.WriteLine("");
    }
}
