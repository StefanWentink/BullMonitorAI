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

    /// <summary>Earnings history per ticker from stock-earnings-calendar/payload.json.</summary>
    [JsonPropertyName("stocks_earnings")]
    public List<TipRanksStocksEarningsDto>? StocksEarnings { get; set; }

    /// <summary>Dividend history per ticker from stock-dividends/payload.json.</summary>
    [JsonPropertyName("stocks_dividends")]
    public List<TipRanksStocksDividendsDto>? StocksDividends { get; set; }

    /// <summary>Quarterly financial statements + ratios from stock-financials/payload.json.</summary>
    [JsonPropertyName("stocks_financials")]
    public List<TipRanksStocksFinancialsDto>? StocksFinancials { get; set; }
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

    /// <summary>Populated on the stock-insider-trading tab — describes the share transaction.</summary>
    [JsonPropertyName("holding")]
    public TipRanksRatingHoldingDto? Holding { get; set; }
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

    [JsonPropertyName("siteName")]
    public string? SiteName { get; set; }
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

    /// <summary>Role label used on the insider-trading tab (e.g. "Director", "Officer"). Analyst tab uses <see cref="Type"/> instead.</summary>
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("isDirector")]
    public bool? IsDirector { get; set; }

    [JsonPropertyName("isOfficer")]
    public bool? IsOfficer { get; set; }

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
    /// OHLCV price bars from the stock-historical-prices/payload.json endpoint.
    /// Null for tabs that do not include price history (e.g. stock-aianalyst).
    /// </summary>
    [JsonPropertyName("priceHistory")]
    public List<TipRanksPriceBarDto>? PriceHistory { get; set; }

    /// <summary>Financial ratios and margins from the stock-statistics/payload.json endpoint.</summary>
    [JsonPropertyName("financial")]
    public TipRanksStockFinancialDto? Financial { get; set; }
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

    /// <summary>Hedge-fund aggregate holding history from stock-hedge-funds/payload.json.</summary>
    [JsonPropertyName("hedgeFunds")]
    public TipRanksHedgeFundsContainerDto? HedgeFunds { get; set; }

    /// <summary>Options contract flow from stock-option-activity/payload.json.</summary>
    [JsonPropertyName("options")]
    public TipRanksStockExtraOptionsDto? Options { get; set; }

    /// <summary>Technical indicators from stock-technical-analysis/payload.json.</summary>
    [JsonPropertyName("technical")]
    public TipRanksStockExtraTechnicalDto? Technical { get; set; }

    /// <summary>Drug pipeline data from stock-drug-pipeline/payload.json.</summary>
    [JsonPropertyName("drugPipeline")]
    public TipRanksDrugPipelineContainerDto? DrugPipeline { get; set; }

    /// <summary>Insider trading aggregates from stock-insider-trading/payload.json.</summary>
    [JsonPropertyName("insiders")]
    public TipRanksInsidersContainerDto? Insiders { get; set; }

    /// <summary>Company-specific quarterly KPIs (segment metrics) from stock-aianalyst.</summary>
    [JsonPropertyName("kpis")]
    public TipRanksKpisContainerDto? Kpis { get; set; }

    /// <summary>Quarterly buyback amounts from stock-buybacks.</summary>
    [JsonPropertyName("buyback")]
    public List<TipRanksBuybackDto>? Buyback { get; set; }

    /// <summary>News data including weekly media coverage from stock-news.</summary>
    [JsonPropertyName("news")]
    public TipRanksNewsContainerDto? News { get; set; }
}

internal sealed class TipRanksStockDailyDto
{
    [JsonPropertyName("daily")]
    public List<TipRanksStockPriceDto>? Prices { get; set; }
}

internal sealed class TipRanksKpisContainerDto
{
    [JsonPropertyName("list")]
    public List<TipRanksKpiGroupDto>? List { get; set; }
}

internal sealed class TipRanksKpiGroupDto
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("dataType")]
    public string? DataType { get; set; }

    [JsonPropertyName("metrics")]
    public List<TipRanksKpiMetricDto>? Metrics { get; set; }
}

internal sealed class TipRanksKpiMetricDto
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("values")]
    public List<TipRanksKpiValueDto>? Values { get; set; }
}

internal sealed class TipRanksKpiValueDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("value")]
    public decimal? Value { get; set; }
}

internal sealed class TipRanksBuybackDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("value")]
    public decimal? Value { get; set; }
}

internal sealed class TipRanksNewsContainerDto
{
    [JsonPropertyName("mediaCoverage")]
    public List<TipRanksMediaCoverageDto>? MediaCoverage { get; set; }
}

internal sealed class TipRanksMediaCoverageDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("buy")]
    public int Buy { get; set; }

    [JsonPropertyName("neutral")]
    public int Neutral { get; set; }

    [JsonPropertyName("sell")]
    public int Sell { get; set; }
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

    [JsonPropertyName("strongBuy")]
    public int StrongBuy { get; set; }

    [JsonPropertyName("strongSell")]
    public int StrongSell { get; set; }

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
// Insider trading — stock-insider-trading/payload.json
// Data is in models.ratings[] (action="informativeBuy"/"informativeSell").
// Insider name/role resolved from models.experts[] via expert.uid.
// Monthly aggregates at models.stocks_extra[n].insiders.transactions[].
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksRatingHoldingDto
{
    /// <summary>"buy" or "sell".</summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("shares")]
    public long? Shares { get; set; }

    [JsonPropertyName("estimatedSharesValue")]
    public decimal? EstimatedSharesValue { get; set; }
}

internal sealed class TipRanksInsidersContainerDto
{
    [JsonPropertyName("transactions")]
    public List<TipRanksInsiderMonthlyTransactionDto>? Transactions { get; set; }
}

/// <summary>Pre-computed monthly insider aggregate with informative breakdown.</summary>
internal sealed class TipRanksInsiderMonthlyTransactionDto
{
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    [JsonPropertyName("buy")]
    public int Buy { get; set; }

    [JsonPropertyName("sell")]
    public int Sell { get; set; }

    [JsonPropertyName("buyAmount")]
    public long BuyAmount { get; set; }

    [JsonPropertyName("sellAmount")]
    public long SellAmount { get; set; }

    [JsonPropertyName("informative")]
    public TipRanksInsiderMonthlyInformativeDto? Informative { get; set; }
}

internal sealed class TipRanksInsiderMonthlyInformativeDto
{
    [JsonPropertyName("buy")]
    public int Buy { get; set; }

    [JsonPropertyName("sell")]
    public int Sell { get; set; }

    [JsonPropertyName("buyAmount")]
    public long BuyAmount { get; set; }

    [JsonPropertyName("sellAmount")]
    public long SellAmount { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Quarterly financials — stock-financials/payload.json
// Data is at models.stocks_financials[n].quarter[].ratios.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStocksFinancialsDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; set; }

    [JsonPropertyName("quarter")]
    public List<TipRanksFinancialPeriodDto>? Quarter { get; set; }
}

internal sealed class TipRanksFinancialPeriodDto
{
    [JsonPropertyName("fiscalYear")]
    public int? FiscalYear { get; set; }

    [JsonPropertyName("fiscalPeriod")]
    public int? FiscalPeriod { get; set; }

    [JsonPropertyName("fiscalPeriodEndDate")]
    public string? FiscalPeriodEndDate { get; set; }

    [JsonPropertyName("ratios")]
    public TipRanksFinancialRatiosDto? Ratios { get; set; }
}

internal sealed class TipRanksFinancialRatiosDto
{
    [JsonPropertyName("grossProfitMargin")]
    public double? GrossProfitMargin { get; set; }

    [JsonPropertyName("operatingProfitMargin")]
    public double? OperatingProfitMargin { get; set; }

    [JsonPropertyName("netProfitMargin")]
    public double? NetProfitMargin { get; set; }

    [JsonPropertyName("ebitdaMargin")]
    public double? EbitdaMargin { get; set; }

    [JsonPropertyName("ebitMargin")]
    public double? EbitMargin { get; set; }

    [JsonPropertyName("returnOnEquity")]
    public double? ReturnOnEquity { get; set; }

    [JsonPropertyName("returnOnAssets")]
    public double? ReturnOnAssets { get; set; }

    [JsonPropertyName("returnOnInvestedCapital")]
    public double? ReturnOnInvestedCapital { get; set; }

    [JsonPropertyName("returnOnCapitalEmployed")]
    public double? ReturnOnCapitalEmployed { get; set; }

    [JsonPropertyName("returnOnTangibleAssets")]
    public double? ReturnOnTangibleAssets { get; set; }

    [JsonPropertyName("freeCashFlowPerShare")]
    public double? FreeCashFlowPerShare { get; set; }

    [JsonPropertyName("operatingCashFlowPerShare")]
    public double? OperatingCashFlowPerShare { get; set; }

    [JsonPropertyName("freeCashFlowYield")]
    public double? FreeCashFlowYield { get; set; }

    [JsonPropertyName("incomeQuality")]
    public double? IncomeQuality { get; set; }

    [JsonPropertyName("freeCashFlowOperatingCashFlowRatio")]
    public double? FreeCashFlowOperatingCashFlowRatio { get; set; }

    [JsonPropertyName("debtToEquityRatio")]
    public double? DebtToEquityRatio { get; set; }

    [JsonPropertyName("debtToAssetsRatio")]
    public double? DebtToAssetsRatio { get; set; }

    [JsonPropertyName("currentRatio")]
    public double? CurrentRatio { get; set; }

    [JsonPropertyName("quickRatio")]
    public double? QuickRatio { get; set; }

    [JsonPropertyName("interestCoverageRatio")]
    public double? InterestCoverageRatio { get; set; }

    [JsonPropertyName("netDebtToEBITDA")]
    public double? NetDebtToEbitda { get; set; }

    [JsonPropertyName("assetTurnover")]
    public double? AssetTurnover { get; set; }

    [JsonPropertyName("receivablesTurnover")]
    public double? ReceivablesTurnover { get; set; }

    [JsonPropertyName("inventoryTurnover")]
    public double? InventoryTurnover { get; set; }

    [JsonPropertyName("cashConversionCycle")]
    public double? CashConversionCycle { get; set; }

    [JsonPropertyName("priceToEarningsRatio")]
    public double? PriceToEarningsRatio { get; set; }

    [JsonPropertyName("priceToSalesRatio")]
    public double? PriceToSalesRatio { get; set; }

    [JsonPropertyName("priceToBookRatio")]
    public double? PriceToBookRatio { get; set; }

    [JsonPropertyName("priceToFreeCashFlowRatio")]
    public double? PriceToFreeCashFlowRatio { get; set; }

    [JsonPropertyName("evToEBITDA")]
    public double? EvToEbitda { get; set; }

    [JsonPropertyName("evToSales")]
    public double? EvToSales { get; set; }

    [JsonPropertyName("earningsYield")]
    public double? EarningsYield { get; set; }

    [JsonPropertyName("revenuePerShare")]
    public double? RevenuePerShare { get; set; }

    [JsonPropertyName("netIncomePerShare")]
    public double? NetIncomePerShare { get; set; }

    [JsonPropertyName("shareholdersEquityPerShare")]
    public double? ShareholdersEquityPerShare { get; set; }

    [JsonPropertyName("tangibleBookValuePerShare")]
    public double? TangibleBookValuePerShare { get; set; }

    [JsonPropertyName("researchAndDevelopementToRevenue")]
    public double? ResearchAndDevelopmentToRevenue { get; set; }

    [JsonPropertyName("stockBasedCompensationToRevenue")]
    public double? StockBasedCompensationToRevenue { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Earnings calendar — stock-earnings-calendar/payload.json
// Data is at models.stocks_earnings[n] where _id == ticker.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStocksEarningsDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; set; }

    [JsonPropertyName("list")]
    public List<TipRanksEarningsCalendarEntryDto>? List { get; set; }
}

internal sealed class TipRanksEarningsCalendarEntryDto
{
    [JsonPropertyName("fiscalYear")]
    public int? FiscalYear { get; set; }

    /// <summary>1 = Q1 … 4 = Q4.</summary>
    [JsonPropertyName("fiscalPeriod")]
    public int? FiscalPeriod { get; set; }

    /// <summary>ISO-8601 report/announcement date.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    /// <summary>ISO-8601 date the quarter was reported (alias for <see cref="Date"/>).</summary>
    [JsonPropertyName("reported")]
    public string? ReportedDate { get; set; }

    /// <summary>Consensus EPS estimate for the quarter.</summary>
    [JsonPropertyName("value")]
    public double? EpsEstimate { get; set; }

    /// <summary>Actual reported EPS.</summary>
    [JsonPropertyName("reportedEPS")]
    public double? ReportedEps { get; set; }

    /// <summary>Consensus revenue estimate (USD); often null for past quarters.</summary>
    [JsonPropertyName("salesEstimate")]
    public double? RevenueEstimate { get; set; }

    /// <summary>Actual revenue — use <see cref="TipRanksEarningsRevenueDto.TotalRevenue"/> for the value.</summary>
    [JsonPropertyName("revenue")]
    public TipRanksEarningsRevenueDto? Revenue { get; set; }
}

internal sealed class TipRanksEarningsRevenueDto
{
    [JsonPropertyName("totalRevenue")]
    public double? TotalRevenue { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Dividends — stock-dividends/payload.json
// Data is at models.stocks_dividends[n] where _id == ticker.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStocksDividendsDto
{
    [JsonPropertyName("_id")]
    public string? Id { get; set; }

    [JsonPropertyName("list")]
    public List<TipRanksDividendEntryDto>? List { get; set; }
}

internal sealed class TipRanksDividendEntryDto
{
    /// <summary>Ex-dividend date.</summary>
    [JsonPropertyName("executionDate")]
    public string? ExecutionDate { get; set; }

    [JsonPropertyName("payDate")]
    public string? PayDate { get; set; }

    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [JsonPropertyName("yield")]
    public double? Yield { get; set; }

    [JsonPropertyName("payoutInterval")]
    public string? PayoutInterval { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Hedge funds — stock-hedge-funds/payload.json
// Data is at models.stocks_extra[n].hedgeFunds.holding[] where _id == ticker.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksHedgeFundsContainerDto
{
    /// <summary>Fund ID strings for the most-recent quarter; Count gives TotalHolders.</summary>
    [JsonPropertyName("ratings")]
    public List<string>? Ratings { get; set; }

    /// <summary>Quarterly share-holding snapshots ordered oldest-first.</summary>
    [JsonPropertyName("holding")]
    public List<TipRanksHedgeFundHoldingEntryDto>? Holding { get; set; }
}

internal sealed class TipRanksHedgeFundHoldingEntryDto
{
    /// <summary>ISO-8601 quarter-end date.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }

    /// <summary>Total shares held by all tracked hedge funds at this date.</summary>
    [JsonPropertyName("amount")]
    public long? Amount { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Options activity — stock-options-activity/payload.json
// Individual contracts at models.stocks_extra[n].options.activities.data[] where _id == ticker.
// Aggregate type=="call"/"put" + volume to derive PutCallRatio.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStockExtraOptionsDto
{
    [JsonPropertyName("activities")]
    public TipRanksOptionsActivitiesDto? Activities { get; set; }
}

internal sealed class TipRanksOptionsActivitiesDto
{
    [JsonPropertyName("data")]
    public List<TipRanksOptionContractDto>? Data { get; set; }
}

internal sealed class TipRanksOptionContractDto
{
    /// <summary>"call" or "put".</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("volume")]
    public long? Volume { get; set; }

    [JsonPropertyName("closePrice")]
    public decimal? ClosePrice { get; set; }

    /// <summary>ISO-8601 date of last trade — used as the activity snapshot date.</summary>
    [JsonPropertyName("lastTrade")]
    public string? LastTrade { get; set; }

    [JsonPropertyName("strike")]
    public decimal? Strike { get; set; }

    [JsonPropertyName("sentiment")]
    public string? Sentiment { get; set; }

    [JsonPropertyName("interest")]
    public TipRanksOptionContractInterestDto? Interest { get; set; }
}

internal sealed class TipRanksOptionContractInterestDto
{
    [JsonPropertyName("volumeRatio")]
    public double? VolumeRatio { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Financial ratios — stock-statistics/payload.json
// Data is at models.stocks[n].financial.ttm.ratios where _id == ticker.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStockFinancialDto
{
    [JsonPropertyName("ttm")]
    public TipRanksStockFinancialTtmDto? Ttm { get; set; }
}

internal sealed class TipRanksStockFinancialTtmDto
{
    [JsonPropertyName("ratios")]
    public TipRanksTtmRatiosDto? Ratios { get; set; }
}

internal sealed class TipRanksTtmRatiosDto
{
    [JsonPropertyName("grossProfitMargin")]
    public double? GrossMargin { get; set; }

    [JsonPropertyName("operatingProfitMargin")]
    public double? OperatingMargin { get; set; }

    [JsonPropertyName("netProfitMargin")]
    public double? NetMargin { get; set; }

    [JsonPropertyName("debtToEquityRatio")]
    public double? DebtToEquity { get; set; }

    [JsonPropertyName("currentRatio")]
    public double? CurrentRatio { get; set; }

    [JsonPropertyName("returnOnAssets")]
    public double? ReturnOnAssets { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Technical analysis — stock-technical-analysis/payload.json
// Data is at models.stocks_extra[n].technical.day where _id == ticker.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksStockExtraTechnicalDto
{
    [JsonPropertyName("day")]
    public TipRanksStockExtraTechnicalDayDto? Day { get; set; }
}

internal sealed class TipRanksStockExtraTechnicalDayDto
{
    [JsonPropertyName("indicators")]
    public TipRanksIndicatorsDto? Indicators { get; set; }

    [JsonPropertyName("movingAverages")]
    public TipRanksMovingAveragesExtDto? MovingAverages { get; set; }

    [JsonPropertyName("scores")]
    public TipRanksIndicatorSummaryScoresDto? Scores { get; set; }
}

internal sealed class TipRanksIndicatorsDto
{
    [JsonPropertyName("rsI_14")]
    public TipRanksIndicatorScoreDto? Rsi14 { get; set; }

    [JsonPropertyName("macD_12_26")]
    public TipRanksIndicatorScoreDto? Macd1226 { get; set; }
}

internal sealed class TipRanksIndicatorScoreDto
{
    [JsonPropertyName("score")]
    public double? Score { get; set; }
}

internal sealed class TipRanksMovingAveragesExtDto
{
    [JsonPropertyName("mA10")]
    public TipRanksMovingAverageValueDto? Ma10 { get; set; }

    [JsonPropertyName("mA20")]
    public TipRanksMovingAverageValueDto? Ma20 { get; set; }

    [JsonPropertyName("mA50")]
    public TipRanksMovingAverageValueDto? Ma50 { get; set; }

    [JsonPropertyName("mA100")]
    public TipRanksMovingAverageValueDto? Ma100 { get; set; }

    [JsonPropertyName("mA200")]
    public TipRanksMovingAverageValueDto? Ma200 { get; set; }
}

internal sealed class TipRanksMovingAverageValueDto
{
    [JsonPropertyName("simple")]
    public TipRanksMaValueDto? Simple { get; set; }

    [JsonPropertyName("exponential")]
    public TipRanksMaValueDto? Exponential { get; set; }
}

internal sealed class TipRanksMaValueDto
{
    /// <summary>The SMA/EMA value; JSON key is "score" (not "value").</summary>
    [JsonPropertyName("score")]
    public double? Value { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Technical indicator vote-count scores — stock-technical-analysis/payload.json
// Data is at models.stocks_extra[n].technical.day.scores.{summary,movingAverages,oscillators}
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksIndicatorSummaryScoresDto
{
    [JsonPropertyName("summary")]
    public TipRanksIndicatorVoteCountDto? Summary { get; set; }

    [JsonPropertyName("movingAverages")]
    public TipRanksIndicatorVoteCountDto? MovingAverages { get; set; }

    [JsonPropertyName("oscillators")]
    public TipRanksIndicatorVoteCountDto? Oscillators { get; set; }
}

internal sealed class TipRanksIndicatorVoteCountDto
{
    [JsonPropertyName("buy")]
    public int? Buy { get; set; }

    [JsonPropertyName("neutral")]
    public int? Neutral { get; set; }

    [JsonPropertyName("sell")]
    public int? Sell { get; set; }

    [JsonPropertyName("scoreScale")]
    public int? ScoreScale { get; set; }
}

// ──────────────────────────────────────────────────────────────────────────────
// Drug pipeline — stock-drug-pipeline/payload.json
// Data is at models.stocks_extra[n].drugPipeline.{list[], count}
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class TipRanksDrugPipelineContainerDto
{
    [JsonPropertyName("list")]
    public List<TipRanksDrugPipelineEntryDto>? List { get; set; }

    [JsonPropertyName("count")]
    public int? Count { get; set; }
}

internal sealed class TipRanksDrugPipelineEntryDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("condition")]
    public string? Condition { get; set; }

    /// <summary>"phase1" | "phase2" | "phase3" | "approved" | "discontinued" etc.</summary>
    [JsonPropertyName("stage")]
    public string? Stage { get; set; }

    /// <summary>"notYetRecruiting" | "recruiting" | "active" | "completed" | "terminated" etc.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("studyName")]
    public string? StudyName { get; set; }

    /// <summary>ISO-8601 date string.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; set; }
}
