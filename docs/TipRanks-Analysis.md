# TipRanks - API & Scraping Analysis

## Incident and recovery (22 December 2026)

The legacy `stocks/{symbol}/{tab}/payload.json` endpoints returned HTTP 404 in checks for ATHM earnings and MSFT technical analysis, AI analyst, forecast, and historical prices. The exact cause and behavior in other sessions remain unconfirmed. The legacy provider is not the official API. Avoid TipRanks rating, price, and sector/industry syncs until access is verified and licensed.

A 400 or 404 from these routes is ambiguous: it no longer marks the stock unavailable. TipRanks bulk rating and sector syncs and bulk price sync stop on a failure; rating requests already in flight may finish. Failures are reported in sync progress. A missing stock in the primary rating or price payload is also treated as an error rather than proof of unavailability. Supplementary rating tabs remain optional: a failed tab is logged, but a successful primary snapshot may still be imported with incomplete supplementary data. Price sync does not automatically invoke Yahoo on a provider failure; the existing optional fallback still handles confirmed unavailable stocks and empty price histories. Polygon bulk price sync remains independent.

**Recovery:** inspect `StockProviderAvailabilities` for `ProviderName = 'TipRanks'`, `IsKnown = 0`, and `LastUnavailableAt` during the incident window. Correlate timestamps, symbols, and logs with failed syncs; the time the incident began is unknown, and some entries may be legitimately unavailable. Back up the database and restore only individually verified false positives after a working provider is available. Do not blanket-reset availability or delete historical data. Existing records and scores may become stale; monitor their dates.

### Supported alternatives to investigate

- [SEC EDGAR](https://www.sec.gov/search-filings/edgar-application-programming-interfaces): free company facts and filings, including Form 4 and 13F filings; filing data is not analyst forecasts. BullMonitor already uses EDGAR for fundamentals. Respect the [SEC fair-access limit](https://www.sec.gov/search-filings/edgar-search-assistance/accessing-edgar-data).
- [Massive/Polygon](https://massive.com/pricing): free US end-of-day prices and technical indicators, currently 5 calls/minute and two years of history. BullMonitor already has Polygon price sync. Verify endpoint and license coverage.
- [Finnhub](https://finnhub.io/pricing): a free personal-use tier advertises 60 calls/minute. Verify entitlement, history, coverage, and terms for each analyst, earnings and insider endpoint before planning an integration; EPS estimates are not shown in the free plan.
- [Alpha Vantage](https://www.alphavantage.co/support/#api-key): 25 free calls/day; it also advertises unlimited calls for **verified** open-source or educational projects. Eligibility and specific endpoint access require confirmation.
- [FMP](https://site.financialmodelingprep.com/developer/docs): an existing BullMonitor option to evaluate for targeted datasets. Free-tier symbols and endpoints vary; do not assume advertised paid datasets are free.

None is an established drop-in replacement for TipRanks Smart Score or its analyst and sentiment history. Compare fields, quotas, licenses and scoring behavior before migration. TipRanks' [official MCP API](https://mcp.tipranks.com/docs) advertises a free tier, but its [terms](https://mcp.tipranks.com/terms) restrict data accumulation and ML/AI use; assess these before use.

### Offline recovery and data-quality probes

- **Polygon:** Synthetic tests exposed that old gaps and stocks without price history were skipped. Recovery now starts at the oldest latest price; a stock with no history starts with the seven calendar days ending at the last trading day. Fetch errors and 403s stop the run, report failure and retain the count already inserted. Explicit zero-result successful responses are treated as closed-market days; malformed responses are not. These are offline tests, not confirmation of current grouped-endpoint entitlement, response shape, history limits, or licensing. Confirm those before running. Long gaps may require many requests or exceed plan history. The algorithm uses each stock's latest date and cannot repair older interior gaps: missing symbols on a nonempty day are logged, and a later bar may still advance the latest date. No existing records are repaired automatically.
- **TipRanks freshness:** An isolated scoring-engine probe with synthetic data produced a final score of 11 for both a 2020 snapshot and an otherwise identical 2026 snapshot; without TipRanks it produced 9.5, and analyst consensus was unavailable. These numbers illustrate one fixture, not expected market performance. The engine does not itself enforce snapshot freshness. The ranked scoring pipeline can insert earliest-known provider baselines without checking their dates against the requested reference date; this can retain stale data and risks look-ahead for historical dates. Other ranking, stats, and portfolio paths have different filters, so absence does not have one universal effect. Evaluate date-aware fallback and visible coverage before changing scores or recommendations; no scoring behavior was changed here.
- **SEC insider transactions:** The [SEC quarterly datasets](https://www.sec.gov/data-research/sec-markets-data/insider-transactions-data-sets) offer as-filed Form 3/4/5 data, not analyst consensus. The current TipRanks-specific model lacks filing/publication dates and source-specific identifiers, so direct insertion would risk duplicates, lost provenance and historical look-ahead. A production integration needs accession/row identity, issuer mapping, transaction-code semantics, amendments, and an availability date reflecting the actual release (quarterly bulk publication may be later than filing). Live SEC fetches from the investigation environment returned 403; no download or SEC ingestion was validated. Follow SEC fair-access rules and use an identifying User-Agent; do not bypass access restrictions.

The remainder of this document is historical research; older cost, availability, and implementation claims may be outdated.

## 🔍 **TipRanks Overview**

TipRanks (https://www.tipranks.com) is a popular stock analysis platform that provides:
- **Smart Score** (1-10 proprietary rating)
- Analyst consensus ratings
- Price targets
- Hedge fund activity
- Insider trading signals
- Blogger sentiment
- Technical analysis

---

## 📡 **API Availability**

### **Official API Status**

TipRanks offers an [MCP connector and API](https://mcp.tipranks.com/docs) with free and paid quotas, and [enterprise data access](https://enterprise.tipranks.com/). Both require an assessment of dataset coverage, quotas and licensing before integration. The legacy website payload routes used by BullMonitor are separate and undocumented.

---

## 🕷️ **Web Scraping Analysis**

### **Is Scraping Possible?**

**✅ Technically: YES**  
**⚠️ Legally: GRAY AREA**  
**❌ Terms of Service: PROHIBITED**

---

### **Technical Feasibility**

#### **Page Structure:**
TipRanks uses a modern React-based SPA (Single Page Application):
- **JavaScript-heavy**: Data loaded via AJAX calls
- **Dynamic content**: Requires browser automation (Selenium/Playwright)
- **API endpoints**: Internal GraphQL API endpoints
- **Rate limiting**: Aggressive rate limiting in place
- **Authentication**: Free tier has limits, requires login for more data

#### **Example Stock Page:**
```
https://www.tipranks.com/stocks/aapl/forecast
```

**Data visible without login:**
- Smart Score (1-10)
- Analyst consensus
- Price target
- Recent analyst actions
- Basic hedge fund data

**Data requiring login:**
- Full analyst details
- Complete hedge fund activity
- Historical score changes
- Detailed insider trades

---

### **Scraping Implementation Options**

#### **Option A: Selenium/Playwright (Browser Automation) ⭐⭐⭐**

```csharp
// Pseudo-code example
public class TipRanksScraper
{
    private IWebDriver _driver;
    
    public async Task<TipRanksData> GetStockDataAsync(string symbol)
    {
        // 1. Navigate to stock page
        _driver.Navigate().GoToUrl($"https://www.tipranks.com/stocks/{symbol}/forecast");
        
        // 2. Wait for JavaScript to load data
        await Task.Delay(3000);
        
        // 3. Extract Smart Score
        var smartScore = _driver.FindElement(By.CssSelector(".smart-score-value")).Text;
        
        // 4. Extract analyst ratings
        var analystBuy = _driver.FindElement(By.CssSelector(".analyst-buy-count")).Text;
        
        // 5. Return data
        return new TipRanksData { ... };
    }
}
```

**Pros:**
- ✅ Can scrape visible data
- ✅ Handles JavaScript rendering
- ✅ Can simulate user behavior

**Cons:**
- ❌ Slow (3-5 seconds per stock)
- ❌ Resource intensive (Chrome/Firefox instance)
- ❌ Fragile (breaks when HTML changes)
- ❌ Easily detected
- ❌ Against ToS

---

#### **Option B: Intercept API Calls (Advanced) ⭐⭐⭐⭐**

TipRanks makes GraphQL API calls that you could reverse-engineer:

**Example internal API endpoint:**
```
POST https://www.tipranks.com/api/stocks/getData/
```

**Request payload (example):**
```json
{
  "query": "query GetStockData($ticker: String!) { 
    stock(ticker: $ticker) { 
      smartScore 
      analystConsensus { buy hold sell }
      priceTarget { average high low }
    }
  }",
  "variables": { "ticker": "AAPL" }
}
```

**Implementation:**
```csharp
public class TipRanksApiClient
{
    private readonly HttpClient _httpClient;
    
    public async Task<TipRanksData> GetStockDataAsync(string symbol)
    {
        // 1. Setup headers to mimic browser
        var request = new HttpRequestMessage(HttpMethod.Post, 
            "https://www.tipranks.com/api/stocks/getData/");
        
        request.Headers.Add("User-Agent", "Mozilla/5.0...");
        request.Headers.Add("Referer", $"https://www.tipranks.com/stocks/{symbol}");
        request.Headers.Add("Origin", "https://www.tipranks.com");
        
        // 2. Build GraphQL query
        var payload = new {
            query = "...",
            variables = new { ticker = symbol }
        };
        
        // 3. Send request
        var response = await _httpClient.PostAsJsonAsync(request.RequestUri, payload);
        
        // 4. Parse response
        var data = await response.Content.ReadFromJsonAsync<TipRanksResponse>();
        
        return data;
    }
}
```

**Pros:**
- ✅ Much faster (< 1 second per stock)
- ✅ No browser needed
- ✅ Easier to scale
- ✅ JSON responses (easy to parse)

**Cons:**
- ❌ Requires reverse engineering API
- ❌ API structure can change anytime
- ❌ May require authentication tokens
- ❌ Rate limiting more aggressive
- ❌ Still against ToS

---

## ⚖️ **Legal & Ethical Considerations**

### **Terms of Service:**
TipRanks ToS explicitly prohibits:
- Automated access
- Scraping/crawling
- API reverse engineering
- Data extraction for commercial use

**Excerpt from ToS:**
> "You may not use any robot, spider, scraper, or other automated means to access the Site for any purpose without our express written permission."

### **Legal Risks:**

#### **🔴 High Risk (Don't Do):**
- Scraping at scale (1000+ stocks/day)
- Commercial use of scraped data
- Selling scraped TipRanks data
- Bypassing authentication
- Distributed scraping (botnet)

#### **🟡 Medium Risk (Proceed with Caution):**
- Small-scale scraping (< 100 stocks/day)
- Personal use only
- Respecting rate limits
- Using publicly visible data

#### **🟢 Lower Risk:**
- Manual data collection
- Using official premium subscription
- Negotiating API access

---

## 💡 **Recommended Alternatives**

### **1. Don't Use TipRanks at All ⭐⭐⭐⭐⭐**

**Instead, use combination of free sources to build similar metrics:**

| TipRanks Feature | Alternative Source |
|------------------|-------------------|
| Smart Score (1-10) | Build your own composite score |
| Analyst Ratings | Yahoo Finance (free) |
| Price Targets | Financial Modeling Prep (free) |
| Hedge Fund Activity | SEC 13F filings (free, public) |
| Insider Trading | SEC Form 4 filings (free, public) |
| Technical Analysis | Calculate yourself (TA-Lib library) |

**Benefits:**
- ✅ 100% legal
- ✅ No ToS violations
- ✅ Sustainable long-term
- ✅ Learn to build your own rating system
- ✅ Better for ML (you understand the features)

---

### **2. Use Seeking Alpha Instead ⭐⭐⭐⭐**

**Seeking Alpha Premium (~$239/year):**
- Quant ratings (similar to TipRanks Smart Score)
- Factor grades (Value, Growth, Momentum, etc.)
- Analyst ratings
- More transparent methodology
- Better data export

**Pros:**
- ✅ Official API may be available
- ✅ Legal and ethical
- ✅ Good support
- ✅ Reasonable price

---

### **3. Contact TipRanks for API Access ⭐⭐**

**Reach out to TipRanks sales:**
- Email: info@tipranks.com
- Ask about API access for research
- Mention it's for personal project (not commercial)
- May offer special pricing

**Realistic outcome:**
- Likely expensive ($500+/month)
- May not be available for individuals
- Worth asking though!

---

## 🎯 **Our Recommendation for BullMonitor**

### **Phase 1: Start Without TipRanks**

Use free sources to build your own composite rating:

```csharp
public class CompositeRatingCalculator
{
    public decimal CalculateSmartScore(Stock stock)
    {
        // Analyst consensus (from Yahoo Finance or FMP)
        var analystScore = CalculateAnalystScore(stock);
        
        // Insider trading score (from SEC filings)
        var insiderScore = CalculateInsiderScore(stock);
        
        // Hedge fund activity (from 13F filings)
        var hedgeFundScore = CalculateHedgeFundScore(stock);
        
        // Technical indicators
        var technicalScore = CalculateTechnicalScore(stock);
        
        // Fundamental metrics
        var fundamentalScore = CalculateFundamentalScore(stock);
        
        // Weighted average (normalize to 1-10)
        var compositeScore = (
            analystScore * 0.3 +
            insiderScore * 0.15 +
            hedgeFundScore * 0.15 +
            technicalScore * 0.2 +
            fundamentalScore * 0.2
        );
        
        return Math.Round(compositeScore, 2);
    }
}
```

**Benefits:**
- ✅ You control the methodology
- ✅ Can improve over time
- ✅ Great for ML (transparent features)
- ✅ No legal/ethical issues
- ✅ 100% free

---

### **Phase 2: If You Must Scrape TipRanks**

**Ethical Scraping Guidelines:**

1. **Small scale only**: < 50 stocks/day max
2. **Slow rate**: 1 request per 10-15 seconds
3. **Personal use**: Don't sell or redistribute
4. **Respect robots.txt**: Check allowed paths
5. **User-Agent**: Identify yourself honestly
6. **Cache aggressively**: Don't re-scrape same data
7. **Be ready to stop**: If they send cease & desist

**Implementation:**
```csharp
public class TipRanksScraper
{
    private const int MIN_DELAY_SECONDS = 15;
    private DateTime _lastRequest = DateTime.MinValue;
    
    public async Task<TipRanksData> GetStockDataAsync(string symbol)
    {
        // Rate limiting
        var timeSinceLastRequest = DateTime.UtcNow - _lastRequest;
        if (timeSinceLastRequest < TimeSpan.FromSeconds(MIN_DELAY_SECONDS))
        {
            await Task.Delay(TimeSpan.FromSeconds(MIN_DELAY_SECONDS) - timeSinceLastRequest);
        }
        
        // Scrape here...
        
        _lastRequest = DateTime.UtcNow;
        
        // Store raw HTML for audit trail
        await StoreRawDataAsync(symbol, html);
        
        return parsedData;
    }
}
```

---

### **Phase 3: Official Access (Future)**

When project matures and you have funding:
1. Contact TipRanks for API partnership
2. Budget $500-1000/month
3. Or pivot to Seeking Alpha Premium

---

## 📊 **Data Model for TipRanks Alternative**

Instead of storing TipRanks data, store the components to build your own score:

```csharp
public class CompositeRating
{
    public long Id { get; set; }
    public int StockId { get; set; }
    public DateTime RatingDate { get; set; }
    
    // Composite score (like TipRanks Smart Score)
    public decimal CompositeScore { get; set; }  // 1-10
    
    // Component scores
    public decimal? AnalystScore { get; set; }
    public decimal? InsiderScore { get; set; }
    public decimal? HedgeFundScore { get; set; }
    public decimal? TechnicalScore { get; set; }
    public decimal? FundamentalScore { get; set; }
    
    // Weights used (for ML feature importance)
    public string WeightsJson { get; set; } = null!;
    
    // Version of calculation algorithm
    public string AlgorithmVersion { get; set; } = "1.0";
    
    public Stock Stock { get; set; } = null!;
}
```

---

## ✅ **Final Verdict**

### **DON'T scrape TipRanks unless:**
1. ✅ Very small scale (< 50 stocks/day)
2. ✅ Personal use only
3. ✅ Willing to stop if asked
4. ✅ Have consulted with lawyer

### **DO instead:**
1. ✅ Use Yahoo Finance + FMP for analyst data
2. ✅ Parse SEC filings for insider/hedge fund data
3. ✅ Build your own composite rating
4. ✅ Consider Seeking Alpha Premium as alternative
5. ✅ Contact TipRanks about official API access

---

## 🚀 **Implementation Recommendation**

For BullMonitor, I recommend:

### **Short-term (Next 3 months):**
- ❌ Skip TipRanks entirely
- ✅ Use Yahoo Finance for analyst consensus
- ✅ Use FMP for upgrade/downgrade events
- ✅ Build your own composite score
- ✅ Focus on data collection that's legal/sustainable

### **Medium-term (6-12 months):**
- ✅ Refine your composite rating algorithm
- ✅ Add SEC filing parsing (insider/hedge fund data)
- ✅ Train ML model on collected data
- ✅ Validate your scores against TipRanks (manual spot-checks)

### **Long-term (12+ months):**
- ✅ If project generates revenue, pay for TipRanks Professional
- ✅ Or partner with Seeking Alpha
- ✅ Or build strong enough track record to prove your own rating system

---

## 💬 **My Professional Opinion**

As someone who wants to build a legitimate, scalable product:

**Don't scrape TipRanks.** Here's why:

1. **Legal Risk**: Not worth potential lawsuit
2. **Unsustainable**: They will block you eventually
3. **Fragile**: Breaks when they change HTML/API
4. **Opportunity Cost**: Time better spent building your own models
5. **Better Alternatives**: Yahoo Finance + FMP + SEC filings = 90% of TipRanks' value

**Build your own rating system instead:**
- More impressive to potential investors/employers
- You'll learn more about stock analysis
- Better for ML (you understand the features)
- No legal headaches
- Sustainable long-term

**Want to proceed with this approach?** I can help you:
1. Design a composite rating algorithm
2. Implement SEC filing parsers
3. Build your own "Smart Score" equivalent
4. All 100% legal and ethical! 🎯
