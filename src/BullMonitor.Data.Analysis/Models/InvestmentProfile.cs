namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Investment horizon classification derived from the scoring engine.
/// Each flag is independently evaluated; a stock may qualify for multiple horizons.
/// </summary>
public record InvestmentProfile
{
    /// <summary>
    /// Buy and hold indefinitely.
    /// Requires strong fundamentals, consistent earnings execution, analyst conviction
    /// and low short interest. The "Buffett buy" — no rush, but do not miss it.
    /// </summary>
    public bool IsLongTermBuy { get; init; }

    /// <summary>
    /// Expect profitability within 6 months to 3 years.
    /// Requires a solid overall score, a catalyst in motion (analysts raising targets,
    /// smart money entering) and meaningful analyst upside potential.
    /// </summary>
    public bool IsMediumTermBuy { get; init; }

    /// <summary>
    /// Expect to beat the market within the next 3 months.
    /// Requires confirmed price momentum, top-quartile RS rating, analyst backing,
    /// positive crowd sentiment and no imminent binary earnings event.
    /// </summary>
    public bool IsQuickWin { get; init; }

    /// <summary>
    /// True when hedge-fund 13F filings show net accumulation over the most recent quarters.
    /// Used as an OR-gate alternative to <see cref="InsiderActivityScore"/> in the
    /// medium-term buy classification — "smart money" entering counts as insider conviction.
    /// </summary>
    public bool HedgeFundAccumulating { get; init; }

    /// <summary>
    /// Diamond: the decisive "buy now" signal.
    /// A stock is a diamond when it qualifies as a <see cref="IsQuickWin"/> with
    /// simultaneous <see cref="IsLongTermBuy"/> or <see cref="IsMediumTermBuy"/> backing —
    /// the short-term catalyst is confirmed by independent long-horizon quality signals.
    /// </summary>
    public bool IsDiamond => IsQuickWin && (IsLongTermBuy || IsMediumTermBuy);

    /// <summary>
    /// True when the stock is on the FINRA Reg SHO threshold list (flag = "R"),
    /// meaning brokers are under a mandatory T+13-day close-out obligation for this security.
    /// This is the regulatory trigger for <see cref="IsSqueezeSetup"/> independent of SI %.
    /// </summary>
    public bool IsOnRegShoThreshold { get; init; }

    /// <summary>
    /// Squeeze Setup: either high short interest (≥ configured threshold) OR the stock is on
    /// the FINRA Reg SHO threshold list (mandatory broker close-out), against a fundamentally
    /// strong, high-momentum stock.  Short sellers are structurally wrong; any catalyst can
    /// trigger a short squeeze that amplifies gains.  Requires Overall and Momentum scores
    /// above their respective thresholds.
    /// </summary>
    public bool IsSqueezeSetup { get; init; }

    /// <summary>
    /// Exit signal: momentum has broken down and/or analyst conviction has collapsed.
    /// When true while you hold a position, consider trimming or exiting.
    /// Not raised when the stock simultaneously qualifies as a QuickWin, MediumTermBuy,
    /// or LongTermBuy — conflicting positive signals take precedence.
    /// </summary>
    public bool IsExitSignal { get; init; }

    /// <summary>
    /// Plain-language reason for the exit signal.  Null when <see cref="IsExitSignal"/> is false.
    /// </summary>
    public string? ExitReason { get; init; }
}
