import { PillarScoreEntry } from './stock-detail.model';
import { ScoreContributionBreakdown } from './score-contribution.model';

/** Four-pillar scores available on summary views — dynamic pillar array. */
export interface FourPillarSummary {
  pillars: PillarScoreEntry[];
  convictionScore: number | null;
}

/** Shape returned by GET /api/analysis (list projection). */
export interface InvestmentProfile {
  isLongTermBuy: boolean;
  isMediumTermBuy: boolean;
  isQuickWin: boolean;
  isDiamond: boolean;
  isSqueezeSetup: boolean;
  isOnRegShoThreshold: boolean;
  hedgeFundAccumulating: boolean;
  isExitSignal: boolean;
  exitReason: string | null;
}

export interface StockScores {
  analystConvictionScore: number | null;
  momentumScore: number | null;
  fundamentalScore: number | null;
  growthScore: number | null;
  incomeScore: number | null;
  sentimentScore: number | null;
  aiInsightScore: number | null;
  insiderActivityScore: number | null;
  overallScore: number | null;
  compounderScore: number | null;
  catalystScore: number | null;
  momentumProfileScore: number | null;
  /** Strong Sell / Sell / Hold / Buy / Strong Buy */
  buyAdvice: string;
  investmentProfile: InvestmentProfile;
  /** Short interest as a fraction of float (e.g. 0.085 = 8.5 %). Null when unavailable. */
  shortInterestPercent: number | null;
  /** Short-interest ratio — days to cover. Null when unavailable. */
  shortRatioDays: number | null;
  /** Bi-weekly change in short position (%). Negative = shorts covering. Null when unavailable. */
  shortChangePercent: number | null;
  /** Insider buy transactions in the last 3 months. */
  insiderBuyCount3M: number | null;
  /** Insider sell transactions in the last 3 months. */
  insiderSellCount3M: number | null;
  /** Foundation Score (business quality floor). Null when ring engine was inactive. */
  foundationScore: number | null;
  /** Opportunity Score (is now the right moment?). Null when ring engine was inactive. */
  opportunityScore: number | null;
  /** Episodic bonus/penalty modifiers on ConvictionScore. Empty when ring engine was inactive. */
  convictionModifiers: ConvictionModifier[];
  /** Four-pillar breakdown. Null when ring engine is inactive. */
  fourPillar: FourPillarSummary | null;
}

export interface StockSummary {
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  zacksRank: number | null;
  zacksRankPrior: number | null;
  smartScore: number | null;
  smartScorePrior: number | null;
  dividendYield: number | null;
  analystPriceTarget: number | null;
  analystCount: number;
  analystUpsidePercent: number | null;
  zacksDataDate: string | null;
  tipRanksDataDate: string | null;
  priceDataDate: string | null;
  scores: StockScores;
  /** OverallScore delta vs last persisted snapshot.  Null when no baseline exists. */
  scoreVelocity: number | null;
  /** OverallScore delta vs the closest snapshot on or before 7 days ago. */
  scoreVelocity7d: number | null;
  /** OverallScore delta vs the closest snapshot on or before 28 days ago. */
  scoreVelocity28d: number | null;
  /** True when scoreVelocity exceeds the configured threshold. */
  isAccelerating: boolean;
  /** Score stability (0–100). High = consistent thesis, low = volatile/uncertain. Null when < 5 snapshots. */
  scoreStability: number | null;
  /** True when at least one top-rated analyst has a buy rating within the last 90 days. */
  isTopAnalystPick: boolean;
  /** Percentile rank (0–100) within the stock's sector. 95 = top 5%. Null when sector has < 5 stocks. */
  sectorPercentile: number | null;
  /** Calendar days until next earnings announcement. Null when unknown. */
  daysUntilEarnings: number | null;
  /** Consecutive quarters beating EPS consensus. Null when no earnings history. */
  epsBeatStreak: number | null;
  /** Number of active breakout signals (3 or 4). Null when < 3. */
  breakoutSignalCount: number | null;
  /** Names of active breakout signals from backend. Empty when < 3. */
  breakoutSignals: string[];
  /** 7-day price return percentage. Null when insufficient price history. */
  priceReturn7d: number | null;
  /** 28-day price return percentage. Null when insufficient price history. */
  priceReturn28d: number | null;
  /** SPY 7-day return percentage. Null when insufficient SPY price history. */
  marketReturn7d: number | null;
  /** SPY 28-day return percentage. Null when insufficient SPY price history. */
  marketReturn28d: number | null;
  /** Sector ETF 28-day return percentage. Null when sector ETF unmapped or insufficient data. */
  sectorReturn28d: number | null;
  /** Stock 7-day return minus SPY 7-day return (percentage points). */
  relativeReturn7d: number | null;
  /** Stock 28-day return minus SPY 28-day return (percentage points). */
  relativeReturn28d: number | null;
  /** True when relative 28d return < 15% — not broken out yet. */
  isNotBrokenOut: boolean;
  /** True when final week ≥ 40% of 4-week relative outperformance. */
  isPriceAccelerating: boolean;
  /** True when PT upside ≥ 15% OR (28d return ≥ 30% AND PT still positive). */
  hasStrongPT: boolean;
  /** True when 7d drop ≤ 5% AND 28d drop ≤ 10%. */
  hasNoPriceDrops: boolean;
  /** Short interest level: null, "mid" (10-20%), "high" (>20%). */
  shortInterestLevel: string | null;
  /** True when ≥ 3 insider buys in 3M AND zero sells. */
  isInsiderAccumulating: boolean;
  /** SmartScore change vs prior weekly snapshot (positive = improvement). Null when no prior. */
  smartScoreDelta: number | null;
  /** Zacks rank change vs prior weekly snapshot (positive = improved, i.e. lower rank number). Null when no prior. */
  zacksRankDelta: number | null;
  /** Change in all-analyst buy count vs prior weekly snapshot. Null when no prior. */
  analystBuyCountDelta: number | null;
  /** Change in top-analyst (best) buy count vs prior weekly snapshot. Null when no prior. */
  bestAnalystBuyCountDelta: number | null;
  /** 7-day change in TipRanks retail investor holding count (as fraction, e.g. 0.05 = +5%). Null when unavailable. */
  investorHoldingChange7d: number | null;
  /** TipRanks news buzz ratio: last-week articles / weekly average. Above 1.0 = above-average coverage. Null when unavailable. */
  buzzRatio: number | null;
  /** Continuous insider net buy ratio: buys / (buys + sells) over 3 months. 1.0 = all buys. Null when no activity. */
  insiderNetBuyRatio: number | null;
  /** True when the company has an active buyback programme (any repurchase in last 4 quarters). Backtest: +3.67% Q1 4w. */
  hasActiveBuyback: boolean;
  /** Ratio of analyst PT raises to (raises + cuts) in last 30 days. Maps to PTRaiseRatio30D leaf (+2.54% Q1 spread). Null when no PT actions. */
  ptRaiseRatio30D: number | null;
  /** Plain-language safety check. Null when no raw data was available. */
  risk?: RiskAssessment | null;
  /** Breakdown of per-contributor participation in overall score (e.g., Idea 5 defensive gate, Idea 3 insider trend). Null when not requested or no contributors registered. */
  contributionBreakdown?: ScoreContributionBreakdown | null;
}

/** One analyst row from GET /api/analysis/analyst-leaderboard */
export interface AnalystPickedStock {
  symbol: string;
  name: string;
  priceTarget: number | null;
  previousPriceTarget: number | null;
  ratingDate: string;
  newRating: string;
}

/** One analyst row from GET /api/analysis/analyst-leaderboard */
export interface AnalystLeaderboardEntry {
  analystName: string;
  analystFirm: string | null;
  qualityScore: number;
  successRate: number | null;
  avgReturn: number | null;
  totalRatings: number;
  recentBuyCount: number;
  stocksCount: number;
  mostRecentRatingDate: string;
  recentPicks: AnalystPickedStock[];
}

/** Shape returned by GET /api/analysis/analyst-conviction — per-stock analyst conviction scoring */
export interface StockAnalystConviction {
  stockId: number;
  symbol: string;
  name: string;
  convictionScore: number;
  overallScore: number | null;
  hasStarAnalyst: boolean;
  qualifyingAnalystCount: number;
  avgPriceTargetUpsidePercent: number | null;
  upgradeCount: number;
  priceTargetRaiseCount: number;
  currentPrice: number | null;
  analysts: AnalystConvictionCard[];
  priceHistory: PricePoint[];
}

export interface AnalystConvictionCard {
  analystName: string;
  analystFirm: string | null;
  successRate: number | null;
  avgReturn: number | null;
  qualityScore: number;
  iterations: AnalystConvictionRating[];
  totalContribution: number;
}

export interface AnalystConvictionRating {
  ratingDate: string;
  newRating: string;
  action: string | null;
  priceTarget: number | null;
  previousPriceTarget: number | null;
  recencyWeight: number | null;
  priceTargetUpsidePoints: number;
  recommendationPoints: number;
  ratingShiftPoints: number;
  totalWeightedContribution: number;
  priceAtRating: number | null;
  isPriorContext: boolean;
}

export interface PricePoint {
  date: string;
  close: number;
}

/** Shape returned by GET /api/analysis/risers */
export interface StockRiser {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  currentScore: number;
  pastScore: number;
  scoreDelta: number;
  currentAdvice: string;
  pastAdvice: string;
  pastDate: string;
}

/** Single momentum alert for a stock returned by GET /api/analysis/momentum-watch */
export interface MomentumSignal {
  type: string;
  label: string;
  detail: string;
  strength: number;
  cssClass: string;
}

/** One row from GET /api/analysis/momentum-watch */
export interface MomentumWatchEntry {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  overallScore: number | null;
  analystConvictionScore: number | null;
  momentumDimensionScore: number | null;
  fundamentalScore: number | null;
  growthScore: number | null;
  buyAdvice: string;
  isTopAnalystPick: boolean;
  scoreVelocity: number | null;
  momentumScore: number;
  signals: MomentumSignal[];
}

/** One row from GET /api/analysis/ml-leaderboard */
export interface MlLeaderboardEntry {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  overallScore: number | null;
  /** Composite MlForwardMomentum score 0–100 (Outperformer 50% + MarketRelative 20% + ConsensusMomentum 30%). */
  mlScore: number;
  buyAdvice: string;
}

/** Returned by GET /api/analysis/conviction-pick */
export interface ConvictionModifier {
  key: string;
  label: string;
  icon: string;
  tooltip: string;
  points: number;
  isBonus: boolean;
  isMalus: boolean;
}

export type RiskVerdict = 'Go' | 'Caution' | 'Avoid';

/** One plain-language warning from the risk gate. */
export interface RiskFlag {
  key: string;
  severity: RiskVerdict;
  title: string;
  explanation: string;
  /** 0 (none) to 1 (extreme). */
  intensity: number;
}

/** Safety check for a pick. Separate from the score; never blended into it. */
export interface RiskAssessment {
  verdict: RiskVerdict;
  headline: string;
  flags: RiskFlag[];
  /** 1 (low) to 5 (very high). */
  level: number;
  /** Low, Mild, Moderate, High, Very high. */
  label: string;
  /** Price minus 2x ATR. Null when ATR or price unknown. */
  suggestedStopPrice?: number | null;
  /** Distance to the suggested stop as a fraction (0.08 = 8% below). */
  suggestedStopPercent?: number | null;
}

export interface ConvictionPickResult {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  priceTarget: number | null;
  analystUpsidePercent: number | null;
  analystCount: number;
  overallScore: number;
  mlScore: number;
  convictionScore: number;
  buyAdvice: string;
  investmentProfile: string;
  reasons: string[];
  /** Foundation Score (Profitability×25% + BalanceSheet×20% + CompoundingGrowth×20% + CapitalEfficiency×20% + ValuationFloor×15%). Null in legacy path. */
  foundationScore: number | null;
  /** Opportunity Score (PriceMomentum×25% + EarningsCatalyst×20% + SmartMoneyFlow×20% + AnalystConviction×20% + BreakoutSignals×15%). Null in legacy path. */
  opportunityScore: number | null;
  /** ConvictionScore after episodic modifiers. Null in legacy path. */
  adjustedConvictionScore: number | null;
  /** Episodic bonus/penalty chips. Empty in legacy path. */
  convictionModifiers: ConvictionModifier[];
  /** Plain-language safety check. Null when no raw data was available. */
  risk: RiskAssessment | null;
}

/** Ranking Momentum dashboard entry — tracks TipRanks/Zacks rank trajectory over 4 weeks. */
export interface RankingMomentumEntry {
  stockId: number;
  symbol: string;
  name: string;
  sector: string | null;
  currentPrice: number | null;
  overallScore: number | null;
  momentumScore: number;
  tipRanksScores: (number | null)[];
  zacksRanks: (number | null)[];
  priceReturnPercent: number | null;
  marketReturnPercent: number | null;
  relativeReturnPercent: number | null;
  tipRanksComponent: number;
  zacksComponent: number;
  deltaComponent: number;
  priceComponent: number;
}

export interface ConvictionLeaderEntry {
  stockId: number;
  symbol: string;
  name: string;
  sector: string | null;
  currentPrice: number | null;
  compositeScore: number;
  overallScore: number;
  analystConvictionScore: number | null;
  momentumScore: number | null;
  velocity7d: number | null;
  hasStarAnalyst: boolean;
  metricCount: number;
  /** Safety check; null when the stock is not in the current ranked list. */
  risk?: RiskAssessment | null;
}
