namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Technical analysis snapshot for a single stock from TipRanks.
/// Includes moving averages, volume trends, momentum and an AI-written narrative.
/// </summary>
public sealed class TechnicalData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }

    // ── Moving averages ───────────────────────────────────────────────────────

    public double? Sma21 { get; init; }
    public double? Sma50 { get; init; }
    public double? Sma200 { get; init; }
    public double? Ema21 { get; init; }
    public double? Ema50 { get; init; }

    // ── Volume ────────────────────────────────────────────────────────────────

    public long? Volume10DayAvg { get; init; }
    public long? Volume30DayAvg { get; init; }
    public long? Volume90DayAvg { get; init; }

    // ── Momentum & score ──────────────────────────────────────────────────────

    /// <summary>12-month price momentum as a fraction (0.045 = 4.5%).</summary>
    public double? MomentumTwelveMonths { get; init; }
    /// <summary>TipRanks technical score 0–100.</summary>
    public int? Score { get; init; }
    /// <summary>"positive" | "neutral" | "negative".</summary>
    public string? RatingId { get; init; }
    /// <summary>AI-generated technical analysis narrative.</summary>
    public string? Summary { get; init; }

    // ── Extended indicators — from stock-technical-analysis endpoint ──────────
    // ⚠ Field names below need verification against stock-technical-analysis/payload.json

    /// <summary>RSI 14-period (0–100; &gt; 70 = overbought, &lt; 30 = oversold).</summary>
    public double? Rsi14 { get; init; }
    public double? MacdLine { get; init; }
    public double? MacdSignal { get; init; }
    public double? MacdHistogram { get; init; }
    public double? BollingerUpper { get; init; }
    public double? BollingerMiddle { get; init; }
    public double? BollingerLower { get; init; }

    // ── Indicator vote counts — from stock-technical-analysis day.scores.summary ─

    /// <summary>Number of technical indicators voting Buy.</summary>
    public int? TechnicalBuyCount { get; init; }
    /// <summary>Number of technical indicators voting Neutral.</summary>
    public int? TechnicalNeutralCount { get; init; }
    /// <summary>Number of technical indicators voting Sell.</summary>
    public int? TechnicalSellCount { get; init; }
}
