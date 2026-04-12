using System.Text.Json;
using System.Text.Json.Serialization;

namespace BullMonitor.Mine.TipRanks.Dtos;

// ──────────────────────────────────────────────────────────────────────────────
// Root — shared by stock-forecast/payload.json and stock-news/payload.json
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksPayloadDto
{
    [JsonPropertyName("models")]
    public TipRanksPayloadModelsDto? Models { get; set; }
}

internal sealed class TipRanksPayloadModelsDto
{
    /// <summary>Individual analyst ratings for the requested stock (in forecast payload).</summary>
    [JsonPropertyName("ratings")]
    public List<TipRanksRatingDto>? Ratings { get; set; }

    /// <summary>Analyst profiles; join on TipRanksRatingDto.Expert.Uid == TipRanksExpertDto.Uid.</summary>
    [JsonPropertyName("experts")]
    public List<TipRanksExpertDto>? Experts { get; set; }

    /// <summary>Per-stock summary data (analystRatings consensus, quotes, earnings, AI report, newsSentiment).</summary>
    [JsonPropertyName("stocks")]
    public List<TipRanksStockPayloadDto>? Stocks { get; set; }

    /// <summary>Extended per-stock data including monthly historical consensus series.</summary>
    [JsonPropertyName("stocks_extra")]
    public List<TipRanksStockExtraDto>? StocksExtra { get; set; }

    /// <summary>Insider transactions from the stock-insider-trading tab (last 90 days).</summary>
    [JsonPropertyName("insiderTransactions")]
    public List<TipRanksInsiderTransactionDto>? InsiderTransactions { get; set; }

    // ── New endpoint data (model-level) ───────────────────────────────────────
    // ⚠ Field names are provisional — verify against each endpoint's payload.json

    /// <summary>Options activity from stock-options-activity/payload.json (may be at stock level instead).</summary>
    [JsonPropertyName("optionsActivity")]
    public TipRanksOptionsActivityDto? OptionsActivity { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Individual analyst rating
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksRatingDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; set; }

    /// <summary>ISO-8601 date string.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    /// <summary>"reiterated" | "upgraded" | "downgraded" | "initiated" | "resumed".</summary>
    [JsonPropertyName("action")]
    public string? Action { get; set; }

    /// <summary>"buy" | "hold" | "sell".</summary>
    [JsonPropertyName("position")]
    public string? Position { get; set; }

    [JsonPropertyName("priceTarget")]
    public TipRanksPriceValueDto? PriceTarget { get; set; }

    [JsonPropertyName("oldPriceTarget")]
    public TipRanksPriceValueDto? OldPriceTarget { get; set; }

    [JsonPropertyName("expert")]
    public TipRanksRatingExpertRefDto? Expert { get; set; }

    [JsonPropertyName("article")]
    public TipRanksArticleDto? Article { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }
}

/// <summary>
/// Handles both <c>{"value":54}</c> and bare numeric <c>54</c> forms of priceTarget/oldPriceTarget.
/// </summary>
internal sealed class TipRanksPriceValueDtoConverter : JsonConverter<TipRanksPriceValueDto?>
{
    public override TipRanksPriceValueDto? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        if (reader.TokenType == JsonTokenType.Number)
            return new TipRanksPriceValueDto { Value = reader.GetDecimal() };

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            decimal? value = null;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                if (reader.TokenType == JsonTokenType.PropertyName
                    && reader.GetString() == "value")
                {
                    reader.Read();
                    if (reader.TokenType != JsonTokenType.Null)
                        value = reader.GetDecimal();
                }
                else
                    reader.Skip();
            }
            return new TipRanksPriceValueDto { Value = value };
        }

        throw new JsonException($"Unexpected token {reader.TokenType} for TipRanksPriceValueDto");
    }

    public override void Write(Utf8JsonWriter writer, TipRanksPriceValueDto? value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}

[JsonConverter(typeof(TipRanksPriceValueDtoConverter))]
internal sealed class TipRanksPriceValueDto
{
    [JsonPropertyName("value")]
    public decimal? Value { get; set; }
}

internal sealed class TipRanksRatingExpertRefDto
{
    /// <summary>Matches TipRanksExpertDto.Uid for analyst name/firm/rank lookup.</summary>
    [JsonPropertyName("uid")]
    public string? Uid { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

internal sealed class TipRanksArticleDto
{
    [JsonPropertyName("link")]
    public string? Link { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("date")]
    public string? Date { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Analyst expert profile
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksExpertDto
{
    /// <summary>Unique analyst identifier; matches TipRanksRatingDto.Expert.Uid.</summary>
    [JsonPropertyName("_id")]
    public string? Uid { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("firm")]
    public string? Firm { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>Analyst rank position (lower value = higher-ranked analyst).</summary>
    [JsonPropertyName("rank")]
    public TipRanksRankValueDto? Rank { get; set; }

    [JsonPropertyName("avgReturn")]
    public double? AvgReturn { get; set; }

    [JsonPropertyName("distribution")]
    public TipRanksDistributionDto? Distribution { get; set; }
}

internal sealed class TipRanksRankValueDto
{
    [JsonPropertyName("value")]
    public int? Value { get; set; }
}

internal sealed class TipRanksDistributionDto
{
    [JsonPropertyName("good")]
    public int? Good { get; set; }

    [JsonPropertyName("total")]
    public int? Total { get; set; }

    [JsonPropertyName("ratioGood")]
    public double? RatioGood { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Per-stock summary (models.stocks[])
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStockPayloadDto
{
    [JsonPropertyName("_id")]
    public string? Ticker { get; set; }

    [JsonPropertyName("analystRatings")]
    public TipRanksAnalystRatingsDto? AnalystRatings { get; set; }

    [JsonPropertyName("company")]
    public TipRanksCompanyDto? Company { get; set; }

    [JsonPropertyName("quotes")]
    public TipRanksQuotesDto? Quotes { get; set; }

    [JsonPropertyName("earning")]
    public TipRanksEarningDto? Earning { get; set; }

    [JsonPropertyName("report")]
    public TipRanksAiReportDto? Report { get; set; }

    [JsonPropertyName("newsSentiment")]
    public TipRanksNewsSentimentDto? NewsSentiment { get; set; }

    [JsonPropertyName("smartScore")]
    public TipRanksSmartScoreDto? SmartScore { get; set; }

    [JsonPropertyName("technical")]
    public TipRanksTechnicalDto? Technical { get; set; }

    [JsonPropertyName("fundamentals")]
    public TipRanksFundamentalsDto? Fundamentals { get; set; }

    [JsonPropertyName("bloggerOpinions")]
    public TipRanksBloggerOpinionsDto? BloggerOpinions { get; set; }

    [JsonPropertyName("investorActivity")]
    public TipRanksInvestorActivityDto? InvestorActivity { get; set; }

    /// <summary>
    /// Short interest and share statistics from the stock-statistics/payload.json endpoint.
    /// Null for all other tabs.
    /// </summary>
    [JsonPropertyName("statistics")]
    public TipRanksStatisticsDto? Statistics { get; set; }

    /// <summary>
    /// OHLCV price bars from the stock-historical-prices/payload.json endpoint.
    /// Null for tabs that do not include price history (e.g. stock-aianalyst).
    /// </summary>
    [JsonPropertyName("priceHistory")]
    public List<TipRanksPriceBarDto>? PriceHistory { get; set; }

    // ── New time-series collections — provisional field names ─────────────────
    // ⚠ Verify actual JSON keys by inspecting temp files from ProbeAllCandidatePayloadEndpoints test

    /// <summary>Quarterly EPS/revenue history from stock-earnings-calendar/payload.json.</summary>
    [JsonPropertyName("earningsCalendar")]
    public List<TipRanksEarningsCalendarEntryDto>? EarningsCalendar { get; set; }

    /// <summary>Hedge-fund holding history from stock-hedge-funds/payload.json.</summary>
    [JsonPropertyName("hedgeFunds")]
    public TipRanksHedgeFundDto? HedgeFunds { get; set; }

    /// <summary>Dividend history from stock-dividends/payload.json.</summary>
    [JsonPropertyName("dividendHistory")]
    public List<TipRanksDividendEntryDto>? DividendHistory { get; set; }

    /// <summary>Options activity from stock-options-activity/payload.json (if at stock level).</summary>
    [JsonPropertyName("optionsActivity")]
    public TipRanksOptionsActivityDto? OptionsActivity { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Analyst ratings consensus
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksAnalystRatingsDto
{
    /// <summary>Consensus across all covering analysts.</summary>
    [JsonPropertyName("all")]
    public TipRanksRatingBreakdownDto? All { get; set; }

    /// <summary>Consensus restricted to the top-rated (best) analysts.</summary>
    [JsonPropertyName("best")]
    public TipRanksRatingBreakdownDto? Best { get; set; }

    [JsonPropertyName("lastRating")]
    public TipRanksLastRatingRefDto? LastRating { get; set; }
}

internal sealed class TipRanksRatingBreakdownDto
{
    [JsonPropertyName("buy")]
    public int Buy { get; set; }

    [JsonPropertyName("hold")]
    public int Hold { get; set; }

    [JsonPropertyName("sell")]
    public int Sell { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    /// <summary>TipRanks consensus label e.g. "strongBuy", "moderateBuy", "hold", "sell".</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("priceTarget")]
    public TipRanksPriceTargetWithUpsideDto? PriceTarget { get; set; }

    [JsonPropertyName("highPriceTarget")]
    public decimal? HighPriceTarget { get; set; }

    [JsonPropertyName("lowPriceTarget")]
    public decimal? LowPriceTarget { get; set; }
}

internal sealed class TipRanksPriceTargetWithUpsideDto
{
    [JsonPropertyName("value")]
    public decimal? Value { get; set; }

    /// <summary>Upside as a fraction (0.063 = 6.3%).</summary>
    [JsonPropertyName("upside")]
    public double? Upside { get; set; }
}

internal sealed class TipRanksLastRatingRefDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Company info
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksCompanyDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("sector")]
    public string? Sector { get; set; }

    [JsonPropertyName("industry")]
    public string? Industry { get; set; }

    [JsonPropertyName("employees")]
    public int? Employees { get; set; }

    [JsonPropertyName("isin")]
    public string? Isin { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Price quotes
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksQuotesDto
{
    [JsonPropertyName("open")]
    public TipRanksQuoteSessionDto? Open { get; set; }

    [JsonPropertyName("pre")]
    public TipRanksQuoteSessionDto? Pre { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("realTime")]
    public bool? RealTime { get; set; }

    [JsonPropertyName("tradeTime")]
    public string? TradeTime { get; set; }
}

internal sealed class TipRanksQuoteSessionDto
{
    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("change")]
    public TipRanksQuoteChangeDto? Change { get; set; }

    [JsonPropertyName("volume")]
    public long? Volume { get; set; }
}

internal sealed class TipRanksQuoteChangeDto
{
    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [JsonPropertyName("percent")]
    public double? Percent { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Earnings / forward estimates
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksEarningDto
{
    [JsonPropertyName("reportedEPS")]
    public double? ReportedEps { get; set; }

    [JsonPropertyName("value")]
    public double? EpsEstimate { get; set; }

    [JsonPropertyName("highEstimateEps")]
    public double? HighEstimateEps { get; set; }

    [JsonPropertyName("lowEstimateEps")]
    public double? LowEstimateEps { get; set; }

    [JsonPropertyName("epsForecast")]
    public double? EpsForecast { get; set; }

    [JsonPropertyName("forwardPeRatio")]
    public double? ForwardPeRatio { get; set; }

    [JsonPropertyName("forwardPsRatio")]
    public double? ForwardPsRatio { get; set; }

    [JsonPropertyName("revenueForecast")]
    public double? RevenueForecast { get; set; }

    [JsonPropertyName("salesEstimate")]
    public double? SalesEstimate { get; set; }

    [JsonPropertyName("fiscalYear")]
    public int? FiscalYear { get; set; }

    [JsonPropertyName("fiscalPeriod")]
    public int? FiscalPeriod { get; set; }

    [JsonPropertyName("fiscalQuarterEnding")]
    public string? FiscalQuarterEnding { get; set; }

    [JsonPropertyName("reported")]
    public string? ReportedDate { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// AI analysis report
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksAiReportDto
{
    /// <summary>Overall AI score 0–100.</summary>
    [JsonPropertyName("score")]
    public double? Score { get; set; }

    /// <summary>TipRanks AI rating label e.g. "outperform", "underperform", "neutral".</summary>
    [JsonPropertyName("ratingId")]
    public string? RatingId { get; set; }

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    [JsonPropertyName("rating")]
    public TipRanksAiRatingDto? Rating { get; set; }

    [JsonPropertyName("scoreBreakdown")]
    public TipRanksAiScoreBreakdownDto? ScoreBreakdown { get; set; }
}

internal sealed class TipRanksAiRatingDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("position")]
    public string? Position { get; set; }

    [JsonPropertyName("priceTarget")]
    public TipRanksPriceValueDto? PriceTarget { get; set; }
}

internal sealed class TipRanksAiScoreBreakdownDto
{
    [JsonPropertyName("financialPerformance")]
    public TipRanksAiScoreComponentDto? FinancialPerformance { get; set; }

    [JsonPropertyName("technicalAnalysis")]
    public TipRanksAiScoreComponentDto? TechnicalAnalysis { get; set; }

    [JsonPropertyName("valuation")]
    public TipRanksAiScoreComponentDto? Valuation { get; set; }

    [JsonPropertyName("earningsCall")]
    public TipRanksAiScoreComponentDto? EarningsCall { get; set; }
}

internal sealed class TipRanksAiScoreComponentDto
{
    [JsonPropertyName("score")]
    public int? Score { get; set; }

    [JsonPropertyName("weight")]
    public double? Weight { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// News sentiment (stock-news payload)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksNewsSentimentDto
{
    [JsonPropertyName("buzz")]
    public TipRanksBuzzDto? Buzz { get; set; }

    /// <summary>Ratio of positive articles (0–1).</summary>
    [JsonPropertyName("positive")]
    public double? Positive { get; set; }

    /// <summary>Ratio of negative articles (0–1).</summary>
    [JsonPropertyName("negative")]
    public double? Negative { get; set; }

    /// <summary>Overall sentiment score (0–1).</summary>
    [JsonPropertyName("score")]
    public double? Score { get; set; }

    /// <summary>"positive" | "neutral" | "negative".</summary>
    [JsonPropertyName("sentiment")]
    public string? Sentiment { get; set; }
}

internal sealed class TipRanksBuzzDto
{
    /// <summary>Buzz ratio: last-week articles / weekly average.</summary>
    [JsonPropertyName("value")]
    public double? Value { get; set; }

    [JsonPropertyName("lastWeek")]
    public int? LastWeek { get; set; }

    [JsonPropertyName("positive")]
    public TipRanksBuzzPositiveDto? Positive { get; set; }

    [JsonPropertyName("weeklyAvg")]
    public double? WeeklyAvg { get; set; }
}

internal sealed class TipRanksBuzzPositiveDto
{
    [JsonPropertyName("articlesInLastWeek")]
    public int? ArticlesInLastWeek { get; set; }

    [JsonPropertyName("weeklyAverage")]
    public double? WeeklyAverage { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Extended stock data — historical consensus series (models.stocks_extra[])
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStockExtraDto
{
    [JsonPropertyName("_id")]
    public string? Ticker { get; set; }

    [JsonPropertyName("analysts")]
    public TipRanksStockExtraAnalystsDto? Analysts { get; set; }

    [JsonPropertyName("prices")]
    public TipRanksStockDailyDto? Prices { get; set; }
}

internal sealed class TipRanksStockDailyDto
{
    [JsonPropertyName("daily")]
    public List<TipRanksStockPriceDto>? Prices { get; set; }
}

internal sealed class TipRanksStockPriceDto
{
    [JsonPropertyName("volume")]
    public long? Volume { get; set; }

    [JsonPropertyName("high")]
    public double? High { get; set; }

    [JsonPropertyName("low")]
    public double? Low { get; set; }

    [JsonPropertyName("open")]
    public double? Open { get; set; }

    [JsonPropertyName("close")]
    public double? Close { get; set; }

    [JsonPropertyName("previousClose")]
    public double? PreviousClose { get; set; }

    [JsonPropertyName("price")]
    public double? Price { get; set; }

    [JsonPropertyName("gain")]
    public double? Gain { get; set; }

    [JsonPropertyName("date")]
    public string? Date { get; set; }
}

internal sealed class TipRanksStockExtraAnalystsDto
{
    [JsonPropertyName("consensus")]
    public TipRanksConsensusHistoryDto? Consensus { get; set; }
}

internal sealed class TipRanksConsensusHistoryDto
{
    /// <summary>Monthly consensus time series (weekly data points, labelled "month").</summary>
    [JsonPropertyName("month")]
    public TipRanksConsensusSeriesDto? Month { get; set; }
}

internal sealed class TipRanksConsensusSeriesDto
{
    /// <summary>All-analyst weekly consensus snapshots.</summary>
    [JsonPropertyName("all")]
    public List<TipRanksConsensusSnapshotDto>? All { get; set; }

    /// <summary>Best-analyst weekly consensus snapshots.</summary>
    [JsonPropertyName("best")]
    public List<TipRanksConsensusSnapshotDto>? Best { get; set; }
}

internal sealed class TipRanksConsensusSnapshotDto
{
    [JsonPropertyName("buy")]
    public int Buy { get; set; }

    [JsonPropertyName("hold")]
    public int Hold { get; set; }

    [JsonPropertyName("sell")]
    public int Sell { get; set; }

    /// <summary>TipRanks consensus label e.g. "strongBuy", "moderateBuy", "hold".</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("date")]
    public string? Date { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Smart Score (models.stocks[].smartScore)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksSmartScoreDto
{
    /// <summary>Composite score 1–10; 10 = highest conviction.</summary>
    [JsonPropertyName("value")]
    public int? Value { get; set; }

    /// <summary>ISO-8601 date the score was last updated.</summary>
    [JsonPropertyName("update")]
    public string? Update { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Technical analysis (models.stocks[].technical)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksTechnicalDto
{
    [JsonPropertyName("sma")]
    public TipRanksMovingAverageDto? Sma { get; set; }

    [JsonPropertyName("ema")]
    public TipRanksMovingAverageDto? Ema { get; set; }

    [JsonPropertyName("volume")]
    public TipRanksTechnicalVolumeDto? Volume { get; set; }

    [JsonPropertyName("momentum")]
    public TipRanksMomentumDto? Momentum { get; set; }

    [JsonPropertyName("signals")]
    public TipRanksTechnicalSignalsDto? Signals { get; set; }

    /// <summary>"positive" | "neutral" | "negative".</summary>
    [JsonPropertyName("ratingId")]
    public string? RatingId { get; set; }

    /// <summary>TipRanks technical score 0–100.</summary>
    [JsonPropertyName("score")]
    public int? Score { get; set; }

    /// <summary>AI-generated technical analysis narrative.</summary>
    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    // ── Extended from stock-technical-analysis endpoint ───────────────────────
    // ⚠ Field names are provisional; verify against stock-technical-analysis/payload.json

    [JsonPropertyName("rsi")]
    public TipRanksRsiDto? Rsi { get; set; }

    [JsonPropertyName("macd")]
    public TipRanksMacdDto? Macd { get; set; }

    [JsonPropertyName("bollingerBands")]
    public TipRanksBollingerBandsDto? BollingerBands { get; set; }
}

internal sealed class TipRanksMovingAverageDto
{
    [JsonPropertyName("21")]
    public double? Period21 { get; set; }

    [JsonPropertyName("50")]
    public double? Period50 { get; set; }

    [JsonPropertyName("200")]
    public double? Period200 { get; set; }
}

internal sealed class TipRanksTechnicalVolumeDto
{
    [JsonPropertyName("10")]
    public TipRanksVolumeAvgDto? Period10 { get; set; }

    [JsonPropertyName("30")]
    public TipRanksVolumeAvgDto? Period30 { get; set; }

    [JsonPropertyName("90")]
    public TipRanksVolumeAvgDto? Period90 { get; set; }
}

internal sealed class TipRanksVolumeAvgDto
{
    [JsonPropertyName("avg")]
    public long? Avg { get; set; }
}

internal sealed class TipRanksMomentumDto
{
    [JsonPropertyName("twelveMonths")]
    public double? TwelveMonths { get; set; }
}

internal sealed class TipRanksTechnicalSignalsDto
{
    [JsonPropertyName("sma")]
    public string? Sma { get; set; }
}

// ── Extended technical indicators — from stock-technical-analysis endpoint ────
// ⚠ JSON field names are provisional; verify against stock-technical-analysis/payload.json

internal sealed class TipRanksRsiDto
{
    [JsonPropertyName("value")]
    public double? Value { get; set; }
}

internal sealed class TipRanksMacdDto
{
    [JsonPropertyName("macdLine")]
    public double? MacdLine { get; set; }

    [JsonPropertyName("signalLine")]
    public double? SignalLine { get; set; }

    [JsonPropertyName("histogram")]
    public double? Histogram { get; set; }
}

internal sealed class TipRanksBollingerBandsDto
{
    [JsonPropertyName("upper")]
    public double? Upper { get; set; }

    [JsonPropertyName("middle")]
    public double? Middle { get; set; }

    [JsonPropertyName("lower")]
    public double? Lower { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Fundamentals (models.stocks[].fundamentals)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksFundamentalsDto
{
    [JsonPropertyName("pe")]
    public double? Pe { get; set; }

    [JsonPropertyName("pegRatio")]
    public double? PegRatio { get; set; }

    [JsonPropertyName("priceToBook")]
    public double? PriceToBook { get; set; }

    [JsonPropertyName("priceToSales")]
    public double? PriceToSales { get; set; }

    [JsonPropertyName("priceFreeCashFlowRatio")]
    public double? PriceFreeCashFlowRatio { get; set; }

    [JsonPropertyName("beta")]
    public double? Beta { get; set; }

    [JsonPropertyName("alpha")]
    public double? Alpha { get; set; }

    [JsonPropertyName("returnOnEquity")]
    public double? ReturnOnEquity { get; set; }

    [JsonPropertyName("revenueGrowth")]
    public double? RevenueGrowth { get; set; }

    [JsonPropertyName("epsGrowth")]
    public double? EpsGrowth { get; set; }

    [JsonPropertyName("epsTtm")]
    public double? EpsTtm { get; set; }

    [JsonPropertyName("yield")]
    public double? Yield { get; set; }

    [JsonPropertyName("yieldForward")]
    public double? YieldForward { get; set; }

    [JsonPropertyName("payoutRatio")]
    public double? PayoutRatio { get; set; }

    [JsonPropertyName("score")]
    public double? Score { get; set; }

    [JsonPropertyName("marketCap")]
    public long? MarketCap { get; set; }

    [JsonPropertyName("enterpriseValue")]
    public double? EnterpriseValue { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Blogger opinions (models.stocks[].bloggerOpinions)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksBloggerOpinionsDto
{
    [JsonPropertyName("consensus")]
    public TipRanksBloggerConsensusDto? Consensus { get; set; }

    [JsonPropertyName("articleDistribution")]
    public List<TipRanksBloggerArticleDistributionDto>? ArticleDistribution { get; set; }
}

internal sealed class TipRanksBloggerConsensusDto
{
    [JsonPropertyName("signal")]
    public string? Signal { get; set; }

    [JsonPropertyName("positive")]
    public int? Positive { get; set; }

    [JsonPropertyName("neutral")]
    public int? Neutral { get; set; }

    [JsonPropertyName("negative")]
    public int? Negative { get; set; }

    [JsonPropertyName("total")]
    public int? Total { get; set; }

    [JsonPropertyName("ratioPositive")]
    public double? RatioPositive { get; set; }
}

internal sealed class TipRanksBloggerArticleDistributionDto
{
    [JsonPropertyName("site")]
    public string? Site { get; set; }

    [JsonPropertyName("siteName")]
    public string? SiteName { get; set; }

    [JsonPropertyName("percentage")]
    public double? Percentage { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Investor activity (models.stocks[].investorActivity)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksInvestorActivityDto
{
    [JsonPropertyName("all")]
    public TipRanksInvestorCategoryDto? All { get; set; }

    [JsonPropertyName("best")]
    public TipRanksInvestorCategoryDto? Best { get; set; }
}

internal sealed class TipRanksInvestorCategoryDto
{
    [JsonPropertyName("score")]
    public double? Score { get; set; }

    [JsonPropertyName("sentiment")]
    public string? Sentiment { get; set; }

    [JsonPropertyName("holding")]
    public int? Holding { get; set; }

    [JsonPropertyName("avg")]
    public double? Avg { get; set; }

    [JsonPropertyName("change")]
    public TipRanksInvestorChangeDto? Change { get; set; }

    [JsonPropertyName("percentAllocated")]
    public double? PercentAllocated { get; set; }
}

internal sealed class TipRanksInvestorChangeDto
{
    [JsonPropertyName("days7")]
    public double? Days7 { get; set; }

    [JsonPropertyName("days30")]
    public double? Days30 { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Historical price bar (stock-historical-prices/payload.json)
// TipRanks may use abbreviated keys {"d","o","h","l","c","v"} or full keys
// {"date","open","high","low","close","volume"} depending on endpoint version.
// The converter accepts both so no DTO change is needed after the test confirms names.
// ──────────────────────────────────────────────────────────────────────────────

[JsonConverter(typeof(TipRanksPriceBarDtoConverter))]
internal sealed class TipRanksPriceBarDto
{
    public string? Date { get; set; }
    public decimal? Open { get; set; }
    public decimal? High { get; set; }
    public decimal? Low { get; set; }
    public decimal? Close { get; set; }
    public long? Volume { get; set; }
}

internal sealed class TipRanksPriceBarDtoConverter : JsonConverter<TipRanksPriceBarDto>
{
    public override TipRanksPriceBarDto Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var dto = new TipRanksPriceBarDto();

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            var key = reader.GetString();
            reader.Read();

            switch (key?.ToLowerInvariant())
            {
                case "d" or "date":
                    dto.Date = reader.TokenType == JsonTokenType.Null ? null : reader.GetString();
                    break;
                case "o" or "open":
                    dto.Open = reader.TokenType == JsonTokenType.Null ? null : reader.GetDecimal();
                    break;
                case "h" or "high":
                    dto.High = reader.TokenType == JsonTokenType.Null ? null : reader.GetDecimal();
                    break;
                case "l" or "low":
                    dto.Low = reader.TokenType == JsonTokenType.Null ? null : reader.GetDecimal();
                    break;
                case "c" or "close":
                    dto.Close = reader.TokenType == JsonTokenType.Null ? null : reader.GetDecimal();
                    break;
                case "v" or "volume":
                    dto.Volume = reader.TokenType == JsonTokenType.Null ? null : reader.GetInt64();
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        return dto;
    }

    public override void Write(Utf8JsonWriter writer, TipRanksPriceBarDto value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}

// ──────────────────────────────────────────────────────────────────────────────
// Insider trading (stock-insider-trading/payload.json → models.insiderTransactions[])
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksInsiderTransactionDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; set; }

    /// <summary>ISO-8601 transaction date.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    /// <summary>"Buy" | "Sell".</summary>
    [JsonPropertyName("transactionType")]
    public string? TransactionType { get; set; }

    [JsonPropertyName("sharesAmount")]
    public long? SharesAmount { get; set; }

    [JsonPropertyName("insider")]
    public TipRanksInsiderDto? Insider { get; set; }
}

internal sealed class TipRanksInsiderDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Role type e.g. "Director", "Officer".</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Statistics (stock-statistics/payload.json → models.stocks[].statistics)
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStatisticsDto
{
    [JsonPropertyName("shortInterest")]
    public TipRanksShortInterestDto? ShortInterest { get; set; }

    // ⚠ Field names are provisional; verify against stock-statistics/payload.json
    [JsonPropertyName("margins")]
    public TipRanksMarginsDto? Margins { get; set; }

    [JsonPropertyName("ratios")]
    public TipRanksFinancialRatiosDto? Ratios { get; set; }
}

internal sealed class TipRanksShortInterestDto
{
    /// <summary>Short interest as a fraction of the float (e.g. 0.085 = 8.5 %).</summary>
    [JsonPropertyName("short")]
    public decimal? Short { get; set; }

    /// <summary>Short-interest ratio — days to cover (shares short ÷ average daily volume).</summary>
    [JsonPropertyName("shortRatio")]
    public double? ShortRatio { get; set; }
}

// ── Extended statistics — from stock-statistics endpoint ──────────────────────
// ⚠ JSON field names are provisional; verify against stock-statistics/payload.json

internal sealed class TipRanksMarginsDto
{
    [JsonPropertyName("netMargin")]
    public double? NetMargin { get; set; }

    [JsonPropertyName("grossMargin")]
    public double? GrossMargin { get; set; }

    [JsonPropertyName("operatingMargin")]
    public double? OperatingMargin { get; set; }
}

internal sealed class TipRanksFinancialRatiosDto
{
    [JsonPropertyName("debtToEquity")]
    public double? DebtToEquity { get; set; }

    [JsonPropertyName("currentRatio")]
    public double? CurrentRatio { get; set; }

    [JsonPropertyName("returnOnAssets")]
    public double? ReturnOnAssets { get; set; }
}

// ── Earnings calendar — stock-earnings-calendar/payload.json ──────────────────
// ⚠ Structure mirrors TipRanksEarningDto (already validated); list key to verify.

internal sealed class TipRanksEarningsCalendarEntryDto
{
    [JsonPropertyName("fiscalYear")]
    public int? FiscalYear { get; set; }

    /// <summary>1 = Q1 … 4 = Q4.</summary>
    [JsonPropertyName("fiscalPeriod")]
    public int? FiscalPeriod { get; set; }

    [JsonPropertyName("fiscalQuarterEnding")]
    public string? FiscalQuarterEnding { get; set; }

    /// <summary>ISO-8601 date the quarter was reported.</summary>
    [JsonPropertyName("reported")]
    public string? ReportedDate { get; set; }

    /// <summary>Consensus EPS estimate for the quarter.</summary>
    [JsonPropertyName("value")]
    public double? EpsEstimate { get; set; }

    /// <summary>Actual reported EPS.</summary>
    [JsonPropertyName("reportedEPS")]
    public double? ReportedEps { get; set; }

    /// <summary>Consensus revenue estimate (USD).</summary>
    [JsonPropertyName("revenueForecast")]
    public double? RevenueEstimate { get; set; }

    /// <summary>Actual reported revenue (USD).</summary>
    [JsonPropertyName("salesActual")]
    public double? RevenueActual { get; set; }
}

// ── Hedge funds — stock-hedge-funds/payload.json ──────────────────────────────
// ⚠ Outer container and trend array key to verify from probe JSON.

internal sealed class TipRanksHedgeFundDto
{
    [JsonPropertyName("holding")]
    public int? Holding { get; set; }

    [JsonPropertyName("holdingChange")]
    public int? HoldingChange { get; set; }

    [JsonPropertyName("sharesHeld")]
    public long? SharesHeld { get; set; }

    [JsonPropertyName("sharesChange")]
    public long? SharesChange { get; set; }

    /// <summary>Quarterly trend entries — one per reporting period.</summary>
    [JsonPropertyName("trend")]
    public List<TipRanksHedgeFundTrendEntryDto>? Trend { get; set; }
}

internal sealed class TipRanksHedgeFundTrendEntryDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("holding")]
    public int? Holding { get; set; }

    [JsonPropertyName("holdingChange")]
    public int? HoldingChange { get; set; }

    [JsonPropertyName("sharesHeld")]
    public long? SharesHeld { get; set; }

    [JsonPropertyName("sharesChange")]
    public long? SharesChange { get; set; }
}

// ── Dividends — stock-dividends/payload.json ──────────────────────────────────
// ⚠ Array and field names to verify from probe JSON.

internal sealed class TipRanksDividendEntryDto
{
    [JsonPropertyName("exDividendDate")]
    public string? ExDividendDate { get; set; }

    [JsonPropertyName("paymentDate")]
    public string? PaymentDate { get; set; }

    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [JsonPropertyName("yield")]
    public double? Yield { get; set; }

    [JsonPropertyName("frequency")]
    public string? Frequency { get; set; }
}

// ── Options activity — stock-options-activity/payload.json ────────────────────
// ⚠ Exact container path (models.stocks[] vs models.optionsActivity) to verify.

internal sealed class TipRanksOptionsActivityDto
{
    [JsonPropertyName("putCallRatio")]
    public double? PutCallRatio { get; set; }

    [JsonPropertyName("callVolume")]
    public long? CallVolume { get; set; }

    [JsonPropertyName("putVolume")]
    public long? PutVolume { get; set; }

    [JsonPropertyName("impliedVolatility")]
    public double? ImpliedVolatility { get; set; }

    /// <summary>ISO-8601 date string for the snapshot.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }
}
