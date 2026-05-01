using System.Text.Json;
using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Zacks.Dtos;

// ──────────────────────────────────────────────────────────────────────────────
// Quote feed — https://quote-feed.zacks.com/index.php?t={TICKER}
// Top-level JSON key is the ticker symbol: { "BMY": { ... } }
// Deserialise as Dictionary<string, ZacksQuoteEntryDto>.
// ──────────────────────────────────────────────────────────────────────────────

internal sealed class ZacksQuoteEntryDto
{
    [JsonPropertyName("ticker")]
    public string? Ticker { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Proprietary Zacks Rank: "1"=Strong Buy … "5"=Strong Sell.</summary>
    [JsonPropertyName("zacks_rank")]
    public string? ZacksRank { get; set; }

    [JsonPropertyName("zacks_rank_text")]
    public string? ZacksRankText { get; set; }

    /// <summary>Last trade price.</summary>
    [JsonPropertyName("last")]
    public string? Last { get; set; }

    [JsonPropertyName("previous_close")]
    public string? PreviousClose { get; set; }

    [JsonPropertyName("net_change")]
    public string? NetChange { get; set; }

    [JsonPropertyName("percent_net_change")]
    public string? PercentNetChange { get; set; }

    [JsonPropertyName("volume")]
    public string? Volume { get; set; }

    /// <summary>Forward (NTM) P/E ratio.</summary>
    [JsonPropertyName("pe_f1")]
    public string? ForwardPeRatio { get; set; }

    /// <summary>Market capitalisation in USD (may be numeric or string).</summary>
    [JsonPropertyName("market_cap")]
    public JsonElement MarketCap { get; set; }

    /// <summary>Annual dividend yield as a percentage string (e.g. "4.24" = 4.24%). Divide by 100 before storing.</summary>
    [JsonPropertyName("dividend_yield")]
    public string? DividendYield { get; set; }

    /// <summary>Trailing twelve-month EPS.</summary>
    [JsonPropertyName("earnings")]
    public string? TrailingEps { get; set; }

    /// <summary>Confirmed next earnings reporting date (MM/dd/yyyy).</summary>
    [JsonPropertyName("confirmed_reporting_date")]
    public string? ConfirmedReportingDate { get; set; }

    /// <summary>Expected (unconfirmed) next earnings date as a Unix timestamp string.</summary>
    [JsonPropertyName("expected_reporting_date")]
    public string? ExpectedReportingDate { get; set; }

    [JsonPropertyName("exchange")]
    public string? Exchange { get; set; }

    [JsonPropertyName("company_logo_url")]
    public string? CompanyLogoUrl { get; set; }

    [JsonPropertyName("pre_after_net_change")]
    public string? AfterHoursNetChange { get; set; }

    [JsonPropertyName("pre_after_percent_net_change")]
    public string? AfterHoursPercentNetChange { get; set; }

    [JsonPropertyName("updated")]
    public string? Updated { get; set; }

    [JsonPropertyName("source")]
    public ZacksQuoteSourceDto? Source { get; set; }
}

internal sealed class ZacksQuoteSourceDto
{
    [JsonPropertyName("sungard")]
    public ZacksSungardQuoteDto? Sungard { get; set; }

    [JsonPropertyName("bats")]
    public ZacksBatsQuoteDto? Bats { get; set; }
}

internal sealed class ZacksSungardQuoteDto
{
    [JsonPropertyName("open")]
    public string? Open { get; set; }

    /// <summary>Previous session close.</summary>
    [JsonPropertyName("close")]
    public string? Close { get; set; }

    [JsonPropertyName("day_high")]
    public string? DayHigh { get; set; }

    [JsonPropertyName("day_low")]
    public string? DayLow { get; set; }

    [JsonPropertyName("volume")]
    public string? Volume { get; set; }

    [JsonPropertyName("yrhigh")]
    public string? YearHigh { get; set; }

    [JsonPropertyName("yrlow")]
    public string? YearLow { get; set; }

    /// <summary>Volatility as a decimal fraction (e.g. ".26" = 26%).</summary>
    [JsonPropertyName("volatility")]
    public string? Volatility { get; set; }

    [JsonPropertyName("bid")]
    public string? Bid { get; set; }

    [JsonPropertyName("ask")]
    public string? Ask { get; set; }

    [JsonPropertyName("market_cap")]
    public string? MarketCap { get; set; }

    [JsonPropertyName("exchange")]
    public string? Exchange { get; set; }

    [JsonPropertyName("last_trade_datetime")]
    public string? LastTradeDateTime { get; set; }

    [JsonPropertyName("dividend")]
    public string? Dividend { get; set; }

    [JsonPropertyName("yield")]
    public string? Yield { get; set; }

    [JsonPropertyName("dividend_date")]
    public string? DividendDate { get; set; }

    [JsonPropertyName("dividend_freq")]
    public string? DividendFrequency { get; set; }

    [JsonPropertyName("pe_ratio")]
    public string? PeRatio { get; set; }

    [JsonPropertyName("earnings")]
    public string? Earnings { get; set; }

    [JsonPropertyName("updated")]
    public string? Updated { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

internal sealed class ZacksBatsQuoteDto
{
    [JsonPropertyName("last")]
    public string? Last { get; set; }

    /// <summary>After-hours / pre-market price.</summary>
    [JsonPropertyName("pre_after_price")]
    public string? AfterHoursPrice { get; set; }

    [JsonPropertyName("pre_after_updated")]
    public string? AfterHoursUpdated { get; set; }

    [JsonPropertyName("ask_price")]
    public string? AskPrice { get; set; }

    [JsonPropertyName("bid_price")]
    public string? BidPrice { get; set; }
}
