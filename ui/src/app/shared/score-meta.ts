import { StockScores } from '../core/models/stock-summary.model';

export type ScoreKey = keyof StockScores;

export interface ScoreMeta {
  label: string;
  tooltip: string;
  /** Weight in OverallScore (0–1). Absent for sub-scores and non-score fields. */
  weight?: number;
  /** Sub-components that feed this dimension, for the detail breakdown panel. */
  components?: ComponentMeta[];
}

export interface ComponentMeta {
  label: string;
  tooltip: string;
  /** Declared weight within the parent score. */
  weight: number;
  /** Key on the raw provider snapshot — used to look up the live value. */
  sourceKey?: string;
  sourceProvider?: 'zacks' | 'tipranks' | 'fmp' | 'yahoo';
}

export const SCORE_META: Partial<Record<ScoreKey, ScoreMeta>> = {
  overallScore: {
    label: 'Overall',
    tooltip:
      'Weighted composite of Conviction, Momentum, Fundamental, Growth, Sentiment and AI scores. ' +
      'Missing data sources incur a convex coverage penalty so a single-source reading cannot reach "Strong Buy".',
  },

  analystConvictionScore: {
    label: 'Conviction',
    tooltip:
      'Analyst buy / hold / sell conviction from TipRanks calibrated consensus label (35 %) and ' +
      'asymmetric ratio (45 %), with Wall Street as reinforcement (20 %). ' +
      'Zacks Rank moved to Growth — it encodes earnings revision momentum, not analyst sentiment. ' +
      'Sells penalised 2×; coverage below 12 discounted via √(count / 12).',
    weight: 0.20,
    components: [
      {
        label: 'TipRanks Label',
        tooltip:
          'Calibrated consensus label (Strong Buy / Buy / Hold / Sell / Strong Sell) from TipRanks. ' +
          'More stable than the raw buy/hold/sell ratio because TipRanks normalises for analyst coverage.',
        weight: 0.35,
        sourceKey: 'analystConsensusLabel',
        sourceProvider: 'tipranks',
      },
      {
        label: 'TipRanks Ratio',
        tooltip:
          'Asymmetric buy-ratio: (buys + 0.5 × holds) / (buys + holds + 2 × sells). ' +
          'Holds are weakly bullish; sells expand the denominator. Discounted for thin coverage.',
        weight: 0.45,
        sourceKey: 'analystBuyCount',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Wall Street',
        tooltip:
          'Average of FMP and Yahoo analyst ratios using the same asymmetric formula. ' +
          'Provides independent reinforcement when TipRanks data is sparse.',
        weight: 0.20,
        sourceProvider: 'fmp',
      },
    ],
  },

  momentumScore: {
    label: 'Momentum',
    tooltip:
      'Price trend strength: RS Rating percentile (market-adjusted, dominant signal), ' +
      'trend alignment (SMA-21/50/200 position + golden-cross + 52W high breakout), ' +
      'TipRanks Technical Score, 12-month momentum signal, and smart-money investor flow (7d + 30d).',
    weight: 0.20,
    components: [
      {
        label: 'RS Rating',
        tooltip:
          'Relative Strength percentile rank (1–100) vs all tracked stocks over 12 months. ' +
          '80+ = top-quintile outperformer. Market-adjusted: a +10% return in a flat market scores higher than +10% when peers are up 30%.',
        weight: 0.40,
      },
      {
        label: 'Trend Alignment',
        tooltip:
          'SMA-200 position (double-weight — the primary trend anchor), SMA-50 and SMA-21 position, ' +
          'plus golden-cross bonuses (SMA-21 > SMA-50 and SMA-50 > SMA-200). ' +
          'Topped by 52-week high proximity (+1 pt within 3 %) and confirmed breakout (+1 pt at/above 52W high). ' +
          'Proportional: covered_pts / possible_pts. Full bull alignment at a 52W high = 1.0.',
        weight: 0.45,
        sourceProvider: 'tipranks',
      },
      {
        label: 'Technical Score',
        tooltip: 'TipRanks proprietary Technical Score 0–100, incorporating breadth, trend and momentum indicators.',
        weight: 0.30,
        sourceKey: 'technicalScore',
        sourceProvider: 'tipranks',
      },
      {
        label: '12M Momentum',
        tooltip:
          'TipRanks 12-month technical momentum signal: sustained price return trend independent of the RS Rating universe rank. ' +
          'Rewards stocks with strong absolute returns over the past year; penalises negative-returning stocks.',
        weight: 0.25,
        sourceKey: 'technicalMomentum12M',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Smart Money Flow',
        tooltip:
          'Weighted investor portfolio allocation changes: 7-day near-term (60 %) + 30-day sustained flow (40 %). ' +
          'Maps ±5 % range to 0–100; positive when money is rotating into the stock.',
        weight: 0.20,
        sourceKey: 'investorChange7Days',
        sourceProvider: 'tipranks',
      },
    ],
  },

  fundamentalScore: {
    label: 'Fundamental',
    tooltip:
      'Valuation quality from six ratios. P/S fills the gap when P/E is negative. ' +
      'Favours moderate P/E (5–25), PEG < 1, low P/B and P/S, ROE 20–30 %, and a high TipRanks fundamental score.',
    weight: 0.18,
    components: [
      {
        label: 'P/E Ratio',
        tooltip:
          'Price / Earnings. Scores peak at P/E 5–15 (deep value). ' +
          'Negative earnings → 0 pts. P/E < 5 penalised as a potential value trap.',
        weight: 0.25,
        sourceKey: 'pe',
        sourceProvider: 'tipranks',
      },
      {
        label: 'PEG Ratio',
        tooltip:
          'Price / Earnings / Growth. Peter Lynch sweet spot is PEG < 1. ' +
          'PEG < 0 (negative growth or earnings) → 0 pts.',
        weight: 0.20,
        sourceKey: 'pegRatio',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Price / Book',
        tooltip:
          'Price-to-book value. Below 1× = trading below asset value (high score). ' +
          'Above 5× = significant premium (low score).',
        weight: 0.10,
        sourceKey: 'priceToBook',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Price / Sales',
        tooltip:
          'Price-to-sales ratio. Useful when P/E is negative (loss-making companies still get a valuation signal). ' +
          'Sweet spot 1–2× for most industries. P/S > 10 typical for SaaS but signals risk without strong revenue growth.',
        weight: 0.10,
        sourceKey: 'priceToSales',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Return on Equity',
        tooltip:
          'ROE measures how efficiently management generates profit from equity. ' +
          '20–30 % → peak score. Very high ROE may signal leverage or one-off items.',
        weight: 0.20,
        sourceKey: 'returnOnEquity',
        sourceProvider: 'tipranks',
      },
      {
        label: 'TipRanks Fundamental',
        tooltip:
          'TipRanks proprietary fundamental score (0–100) rescaled to 0–1. ' +
          'Combines multiple balance-sheet and income metrics.',
        weight: 0.20,
        sourceKey: 'fundamentalScore',
        sourceProvider: 'tipranks',
      },
    ],
  },

  growthScore: {
    label: 'Growth',
    tooltip:
      'Forward earnings and revenue trajectory anchored by Zacks Rank. ' +
      'Prevents a stock from scoring 100 on growth when Zacks\' revision momentum is neutral or negative.',
    weight: 0.20,
    components: [
      {
        label: 'Zacks Rank (Revision)',
        tooltip:
          'Zacks Rank 1 (analysts actively raising estimates) → 100 pts, 5 → 0 pts. ' +
          'Anchors the growth score to the holistic earnings revision trend.',
        weight: 0.20,
        sourceKey: 'zacksRank',
        sourceProvider: 'zacks',
      },
      {
        label: 'EPS Growth',
        tooltip:
          'Year-over-year forward EPS growth rate from Zacks estimates. ' +
          '≥ 30 % → 100 pts; negative → low score.',
        weight: 0.25,
        sourceProvider: 'zacks',
      },
      {
        label: 'Revenue Growth',
        tooltip:
          'TipRanks revenue growth rate. ≥ 20 % → 100 pts; negative → penalty.',
        weight: 0.15,
        sourceKey: 'revenueGrowth',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Analyst Upside',
        tooltip:
          'TipRanks consensus 12-month price target vs current price. ' +
          '≥ 20 % upside → 100 pts.',
        weight: 0.20,
        sourceKey: 'analystUpsidePercent',
        sourceProvider: 'tipranks',
      },
      {
        label: 'EPS Surprise',
        tooltip:
          'Latest quarterly EPS beat / miss vs Zacks estimates. ' +
          'Positive surprise → momentum; negative → warning.',
        weight: 0.15,
        sourceKey: 'epsLatestSurprise',
        sourceProvider: 'zacks',
      },
    ],
  },

  incomeScore: {
    label: 'Income',
    tooltip:
      'Dividend attractiveness and sustainability. Excluded from OverallScore so ' +
      'non-dividend growth stocks are not penalised. Sweet spot: yield 4–6 %. Very high yields ' +
      'are penalised as likely yield traps.',
    components: [
      {
        label: 'Dividend Yield',
        tooltip:
          'Annual yield curve: 0 % → 0 pts, 2–4 % → 90 pts, 4–6 % → 100 pts, > 8 % → 35 pts (trap risk).',
        weight: 0.50,
        sourceKey: 'dividendYield',
        sourceProvider: 'zacks',
      },
      {
        label: 'Stability',
        tooltip:
          'Average of Zacks Rank stability (lower rank = lower revision volatility) and ' +
          'inverse price volatility. Lower volatility → higher stability score.',
        weight: 0.30,
        sourceProvider: 'zacks',
      },
      {
        label: 'Sustainability',
        tooltip:
          'Positive trailing EPS → 80 pts (dividend likely funded from earnings). ' +
          'Negative EPS → 10 pts (payout may be at risk).',
        weight: 0.20,
        sourceKey: 'trailingEps',
        sourceProvider: 'zacks',
      },
    ],
  },

  sentimentScore: {
    label: 'Sentiment',
    tooltip:
      'Crowd intelligence and social signals from TipRanks. High SmartScore, positive ' +
      'news sentiment with buzz, bullish bloggers and net investor buying all contribute.',
    weight: 0.12,
    components: [
      {
        label: 'SmartScore',
        tooltip:
          'TipRanks SmartScore 1–10 mapped to 0–1. Aggregates analyst quality, ' +
          'insider transactions, hedge fund activity, news and blogger sentiment.',
        weight: 0.35,
        sourceKey: 'smartScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'News Sentiment',
        tooltip:
          'News sentiment score adjusted for buzz (10 % bonus when positive and buzzy) and ' +
          'scaled by blogger opinion count confidence: count ≥ 15 → full value, count ≤ 3 → capped at 60 %.',
        weight: 0.25,
        sourceKey: 'newsSentimentScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Blogger Signal',
        tooltip:
          'Fraction of bullish bloggers scaled by opinion count confidence. ' +
          'count ≥ 15 → full ratio; count ≤ 3 → capped at 60 % of the ratio. ' +
          'Concave curve: each early opinion matters more than a later one.',
        weight: 0.20,
        sourceKey: 'bloggerRatioPositive',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Investor Activity',
        tooltip:
          'TipRanks retail investor sentiment score 0–1. ' +
          'Investor change momentum (7-day and 30-day flows) is captured separately in the Momentum score.',
        weight: 0.20,
        sourceKey: 'investorScore',
        sourceProvider: 'tipranks',
      },
    ],
  },

  aiInsightScore: {
    label: 'AI Insight',
    tooltip:
      'TipRanks AI-powered composite combining an overall AI score with ' +
      'dedicated financial, technical, valuation, and earnings call sentiment sub-scores (all 0–100 → rescaled).',
    weight: 0.05,
    components: [
      {
        label: 'AI Overall',
        tooltip: 'TipRanks AI overall score 0–100, primary anchor at 40 % weight.',
        weight: 0.40,
        sourceKey: 'aiScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'AI Financial',
        tooltip: 'AI assessment of financial health and earnings quality. 0–100.',
        weight: 0.20,
        sourceKey: 'aiFinancialScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'AI Technical',
        tooltip: 'AI assessment of price chart and momentum signals. 0–100.',
        weight: 0.20,
        sourceKey: 'aiTechnicalScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'AI Valuation',
        tooltip: 'AI assessment of valuation vs peers and growth prospects. 0–100.',
        weight: 0.20,
        sourceKey: 'aiValuationScore',
        sourceProvider: 'tipranks',
      },
      {
        label: 'AI Earnings Call',
        tooltip:
          'AI sentiment analysis of the latest earnings call transcript. ' +
          'Captures tone, guidance language and management confidence signals that numbers alone miss.',
        weight: 0.15,
        sourceKey: 'aiEarningsCallScore',
        sourceProvider: 'tipranks',
      },
    ],
  },

  insiderActivityScore: {
    label: 'Insider Activity',
    tooltip:
      'Corporate insider net-buyer ratio and cluster signal over 90 days. ' +
      'Buys are strong conviction signals; sells penalised 1.5× (often liquidity-driven). ' +
      '3+ distinct insiders buying independently triggers a full cluster bonus (45% of sub-score).',
    weight: 0.05,
    components: [
      {
        label: 'Net Buyer Ratio',
        tooltip:
          'Asymmetric ratio: buyers / (buyers + 1.5 × sellers), ' +
          'discounted by √(transactions / 6) for thin coverage. 55% weight.',
        weight: 0.55,
        sourceKey: 'insiderBuyCount3M',
        sourceProvider: 'tipranks',
      },
      {
        label: 'Cluster Signal',
        tooltip:
          '3+ distinct insiders buying → 100 pts; 2 → 70 pts; 1 → 40 pts; 0 → 0 pts. ' +
          'Independent buys from multiple insiders signal stronger conviction. 45% weight.',
        weight: 0.45,
        sourceKey: 'insiderBuyersCount3M',
        sourceProvider: 'tipranks',
      },
    ],
  },

  compounderScore: {
    label: 'Compounder',
    tooltip:
      'Long-term quality composite: Fundamental ×0.30, Growth ×0.25, Conviction ×0.20, ' +
      'AI Insight ×0.15, Sentiment ×0.10. High score = buy-and-hold candidate.',
  },

  catalystScore: {
    label: 'Catalyst',
    tooltip:
      'Medium-term catalyst composite: Conviction ×0.30, Growth ×0.25, Momentum ×0.20, ' +
      'Execution ×0.15, Sentiment ×0.10. High score = catalyst-driven opportunity.',
  },

  momentumProfileScore: {
    label: 'Momentum',
    tooltip:
      'Quick-win composite: Momentum ×0.40, Conviction ×0.25, Sentiment ×0.20, ' +
      'Execution ×0.15. High score = confirmed price-trend momentum play.',
  },
};

/** Ordered list of score keys to display as columns / cards. */
export const SCORE_COLUMNS: ScoreKey[] = [
  'overallScore',
  'analystConvictionScore',
  'momentumScore',
  'fundamentalScore',
  'growthScore',
  'sentimentScore',
  'aiInsightScore',
  'insiderActivityScore',
  'incomeScore',
];

/** Buy-advice label → CSS class suffix used for colour coding. */
export function adviceClass(advice: string | null | undefined): string {
  switch (advice?.toLowerCase()) {
    case 'strong buy':  return 'strong-buy';
    case 'buy':         return 'buy';
    case 'hold':        return 'hold';
    case 'sell':        return 'sell';
    case 'strong sell': return 'strong-sell';
    default:            return 'unknown';
  }
}

/** Map a 0–100 score to a CSS class for colour coding. */
export function scoreClass(value: number | null | undefined): string {
  if (value == null) return 'score-null';
  if (value >= 75)   return 'score-strong-buy';
  if (value >= 60)   return 'score-buy';
  if (value >= 45)   return 'score-hold';
  if (value >= 30)   return 'score-sell';
  return 'score-strong-sell';
}
