using BullMonitor.Mine.Abstractions.Finviz;

namespace BullMonitor.Mine.Finviz.Extensions;

/// <summary>
/// Maps a parsed list of (label, value) pairs from the Finviz snapshot table
/// into a typed <see cref="FinvizSnapshotData"/> object.
/// The label-to-field mapping is positional / name-based to handle the two
/// "EPS next Y" entries (one dollar estimate, one growth percentage).
/// </summary>
internal static class FinvizSnapshotExtensions
{
    public static FinvizSnapshotData ToSnapshotData(
        this IReadOnlyList<(string Label, string Value)> fields,
        string symbol)
    {
        // Build a dictionary for name-based lookups.
        // For duplicate labels, the index-keyed logic below takes precedence.
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var epsNextYValues = new List<string>();

        foreach (var (lbl, val) in fields)
        {
            if (lbl.Equals("EPS next Y", StringComparison.OrdinalIgnoreCase))
                epsNextYValues.Add(val);
            else
                dict.TryAdd(lbl, val);
        }

        // "EPS next Y" appears twice:
        //   [0] = dollar estimate (e.g. "11.13")
        //   [1] = YoY growth rate (e.g. "34.51%")
        var epsNextYEstimate = epsNextYValues.Count > 0 ? epsNextYValues[0] : null;
        var epsNextYGrowth   = epsNextYValues.Count > 1 ? epsNextYValues[1] : null;

        static string? Get(Dictionary<string, string> d, string key)
            => d.TryGetValue(key, out var v) ? v : null;

        // ── 52W High/Low include the distance as a second token ───────────────
        var (highPrice, highDist) = FinvizParsingExtensions.ParsePriceWithDistance(Get(dict, "52W High"));
        var (lowPrice,  lowDist)  = FinvizParsingExtensions.ParsePriceWithDistance(Get(dict, "52W Low"));

        // ── Dual-value fields ─────────────────────────────────────────────────
        var (epsPast3y, epsPast5y)     = FinvizParsingExtensions.ParseDualPercent(Get(dict, "EPS past 3/5Y"));
        var (salesPast3y, salesPast5y) = FinvizParsingExtensions.ParseDualPercent(Get(dict, "Sales past 3/5Y"));
        var (divGr3y, divGr5y)         = FinvizParsingExtensions.ParseDualPercent(Get(dict, "Dividend Gr. 3/5Y"));
        var (epsSurpr, salesSurpr)     = FinvizParsingExtensions.ParseDualPercent(Get(dict, "EPS/Sales Surpr."));

        // ── Dividend Est. includes yield in parentheses: "0.05 (0.02%)" ──────
        var divEstRaw = Get(dict, "Dividend Est.");
        decimal? divEst     = null;
        double?  divYldEst  = null;
        if (!string.IsNullOrWhiteSpace(divEstRaw) && divEstRaw != "-")
        {
            var parenIdx = divEstRaw.IndexOf('(');
            divEst    = FinvizParsingExtensions.ParseDecimal(parenIdx > 0 ? divEstRaw[..parenIdx].Trim() : divEstRaw);
            divYldEst = parenIdx > 0
                ? FinvizParsingExtensions.ParsePercent(divEstRaw[(parenIdx + 1)..].TrimEnd(')').Trim())
                : null;
        }

        // ── Dividend TTM same format: "0.04 (0.02%)" ─────────────────────────
        var divTtmRaw = Get(dict, "Dividend TTM");
        decimal? divTtm    = null;
        double?  divYldTtm = null;
        if (!string.IsNullOrWhiteSpace(divTtmRaw) && divTtmRaw != "-")
        {
            var parenIdx = divTtmRaw.IndexOf('(');
            divTtm    = FinvizParsingExtensions.ParseDecimal(parenIdx > 0 ? divTtmRaw[..parenIdx].Trim() : divTtmRaw);
            divYldTtm = parenIdx > 0
                ? FinvizParsingExtensions.ParsePercent(divTtmRaw[(parenIdx + 1)..].TrimEnd(')').Trim())
                : null;
        }

        var (earningsDateParsed, earningsTiming) = FinvizParsingExtensions.ParseEarningsDate(Get(dict, "Earnings"));

        return new FinvizSnapshotData
        {
            Symbol = symbol,
            IpoDate         = FinvizParsingExtensions.ParseDate(Get(dict, "IPO")),
            Employees       = (int?)FinvizParsingExtensions.ParseLong(Get(dict, "Employees")),

            // Valuation
            PeRatio            = FinvizParsingExtensions.ParseDecimal(Get(dict, "P/E")),
            ForwardPeRatio     = FinvizParsingExtensions.ParseDecimal(Get(dict, "Forward P/E")),
            PegRatio           = FinvizParsingExtensions.ParseDecimal(Get(dict, "PEG")),
            PriceToSales       = FinvizParsingExtensions.ParseDecimal(Get(dict, "P/S")),
            PriceToBook        = FinvizParsingExtensions.ParseDecimal(Get(dict, "P/B")),
            PriceToCashFlow    = FinvizParsingExtensions.ParseDecimal(Get(dict, "P/C")),
            PriceToFreeCashFlow= FinvizParsingExtensions.ParseDecimal(Get(dict, "P/FCF")),
            EvToEbitda         = FinvizParsingExtensions.ParseDecimal(Get(dict, "EV/EBITDA")),
            EvToSales          = FinvizParsingExtensions.ParseDecimal(Get(dict, "EV/Sales")),
            MarketCap          = FinvizParsingExtensions.ParseDecimal(Get(dict, "Market Cap")),
            EnterpriseValue    = FinvizParsingExtensions.ParseDecimal(Get(dict, "Enterprise Value")),

            // Per-share
            BookPerShare           = FinvizParsingExtensions.ParseDecimal(Get(dict, "Book/sh")),
            CashPerShare           = FinvizParsingExtensions.ParseDecimal(Get(dict, "Cash/sh")),
            EpsTtm                 = FinvizParsingExtensions.ParseDecimal(Get(dict, "EPS (ttm)")),
            EpsNextYearEstimate    = FinvizParsingExtensions.ParseDecimal(epsNextYEstimate),
            EpsNextQuarterEstimate = FinvizParsingExtensions.ParseDecimal(Get(dict, "EPS next Q")),

            // EPS growth
            EpsThisYearGrowth  = FinvizParsingExtensions.ParsePercent(Get(dict, "EPS this Y")),
            EpsNextYearGrowth  = FinvizParsingExtensions.ParsePercent(epsNextYGrowth),
            EpsNext5YearGrowth = FinvizParsingExtensions.ParsePercent(Get(dict, "EPS next 5Y")),
            EpsPast3YearGrowth = epsPast3y,
            EpsPast5YearGrowth = epsPast5y,
            EpsYoyTtmGrowth    = FinvizParsingExtensions.ParsePercent(Get(dict, "EPS Y/Y TTM")),
            EpsQoqGrowth       = FinvizParsingExtensions.ParsePercent(Get(dict, "EPS Q/Q")),
            EpsSurprisePercent = epsSurpr,

            // Revenue / income
            Revenue = FinvizParsingExtensions.ParseDecimal(Get(dict, "Sales")),
            Income  = FinvizParsingExtensions.ParseDecimal(Get(dict, "Income")),

            // Revenue growth
            SalesPast3YearGrowth = salesPast3y,
            SalesPast5YearGrowth = salesPast5y,
            SalesYoyTtmGrowth    = FinvizParsingExtensions.ParsePercent(Get(dict, "Sales Y/Y TTM")),
            SalesQoqGrowth       = FinvizParsingExtensions.ParsePercent(Get(dict, "Sales Q/Q")),
            SalesSurprisePercent = salesSurpr,

            // Margins
            GrossMargin     = FinvizParsingExtensions.ParsePercent(Get(dict, "Gross Margin")),
            OperatingMargin = FinvizParsingExtensions.ParsePercent(Get(dict, "Oper. Margin")),
            ProfitMargin    = FinvizParsingExtensions.ParsePercent(Get(dict, "Profit Margin")),

            // Returns
            ReturnOnAssets          = FinvizParsingExtensions.ParsePercent(Get(dict, "ROA")),
            ReturnOnEquity          = FinvizParsingExtensions.ParsePercent(Get(dict, "ROE")),
            ReturnOnInvestedCapital = FinvizParsingExtensions.ParsePercent(Get(dict, "ROIC")),

            // Balance sheet
            QuickRatio    = FinvizParsingExtensions.ParseDecimal(Get(dict, "Quick Ratio")),
            CurrentRatio  = FinvizParsingExtensions.ParseDecimal(Get(dict, "Current Ratio")),
            DebtToEquity  = FinvizParsingExtensions.ParseDecimal(Get(dict, "Debt/Eq")),
            LtDebtToEquity= FinvizParsingExtensions.ParseDecimal(Get(dict, "LT Debt/Eq")),

            // Dividends
            DividendEstimate   = divEst,
            DividendYieldEstimate = divYldEst,
            DividendTtm        = divTtm,
            DividendYieldTtm   = divYldTtm,
            DividendExDate     = FinvizParsingExtensions.ParseDate(Get(dict, "Dividend Ex-Date")),
            DividendGrowth3Year= divGr3y,
            DividendGrowth5Year= divGr5y,
            PayoutRatio        = FinvizParsingExtensions.ParsePercent(Get(dict, "Payout")),

            // Analyst
            AnalystRecommendation = FinvizParsingExtensions.ParseDouble(Get(dict, "Recom")),
            AnalystTargetPrice    = FinvizParsingExtensions.ParseDecimal(Get(dict, "Target Price")),

            // Ownership
            InsiderOwnership      = FinvizParsingExtensions.ParsePercent(Get(dict, "Insider Own")),
            InsiderTransaction    = FinvizParsingExtensions.ParsePercent(Get(dict, "Insider Trans")),
            InstitutionalOwnership= FinvizParsingExtensions.ParsePercent(Get(dict, "Inst Own")),
            InstitutionalTransaction = FinvizParsingExtensions.ParsePercent(Get(dict, "Inst Trans")),

            // Short interest
            ShortFloat    = FinvizParsingExtensions.ParsePercent(Get(dict, "Short Float")),
            ShortRatio    = FinvizParsingExtensions.ParseDouble(Get(dict, "Short Ratio")),
            ShortInterest = FinvizParsingExtensions.ParseLong(Get(dict, "Short Interest")),

            // Shares
            SharesOutstanding = FinvizParsingExtensions.ParseLong(Get(dict, "Shs Outstand")),
            SharesFloat       = FinvizParsingExtensions.ParseLong(Get(dict, "Shs Float")),

            // Price / technicals
            Price          = FinvizParsingExtensions.ParseDecimal(Get(dict, "Price")),
            PreviousClose  = FinvizParsingExtensions.ParseDecimal(Get(dict, "Prev Close")),
            ChangePercent  = FinvizParsingExtensions.ParsePercent(Get(dict, "Change")),
            Volume         = FinvizParsingExtensions.ParseLong(Get(dict, "Volume")),
            AverageVolume  = FinvizParsingExtensions.ParseLong(Get(dict, "Avg Volume")),
            RelativeVolume = FinvizParsingExtensions.ParseDouble(Get(dict, "Rel Volume")),

            FiftyTwoWeekHigh         = highPrice,
            FiftyTwoWeekHighDistance = highDist,
            FiftyTwoWeekLow          = lowPrice,
            FiftyTwoWeekLowDistance  = lowDist,

            Sma20Distance  = FinvizParsingExtensions.ParsePercent(Get(dict, "SMA20")),
            Sma50Distance  = FinvizParsingExtensions.ParsePercent(Get(dict, "SMA50")),
            Sma200Distance = FinvizParsingExtensions.ParsePercent(Get(dict, "SMA200")),

            Beta   = FinvizParsingExtensions.ParseDouble(Get(dict, "Beta")),
            Atr14  = FinvizParsingExtensions.ParseDecimal(Get(dict, "ATR (14)")),
            Rsi14  = FinvizParsingExtensions.ParseDouble(Get(dict, "RSI (14)")),

            // Performance
            PerfWeek    = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf Week")),
            PerfMonth   = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf Month")),
            PerfQuarter = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf Quarter")),
            PerfHalfYear= FinvizParsingExtensions.ParsePercent(Get(dict, "Perf Half Y")),
            PerfYtd     = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf YTD")),
            PerfYear    = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf Year")),
            Perf3Year   = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf 3Y")),
            Perf5Year   = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf 5Y")),
            Perf10Year  = FinvizParsingExtensions.ParsePercent(Get(dict, "Perf 10Y")),

            // Earnings event
            EarningsDate       = Get(dict, "Earnings"),
            NextEarningsDate   = earningsDateParsed,
            EarningsDateTiming = earningsTiming,
        };
    }
}
