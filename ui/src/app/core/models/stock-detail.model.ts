import { InvestmentProfile } from './stock-summary.model';

export interface StockPricePoint {
  date: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
}

export interface EarningsQuarter {
  fiscalYear: number;
  fiscalQuarter: number;
  reportedDate: string | null;
  epsEstimate: number | null;
  epsActual: number | null;
  epsSurprisePercent: number | null;
  revenueEstimate: number | null;
  revenueActual: number | null;
  revenueSurprisePercent: number | null;
}

export interface PillarScoreEntry {
  name: string;
  label: string;
  score: number | null;
  velocity: number | null;
}

export interface ScoreHistoryPoint {
  date: string;
  /** Gate-adjusted final score — primary ranking value. */
  finalScore: number | null;
  /** Dynamic pillar scores with optional velocities. */
  pillars: PillarScoreEntry[];
}

export interface ConvictionModifier {
  key: string;
  label: string;
  icon: string;
  tooltip: string;
  points: number;
  isBonus: boolean;
  isMalus: boolean;
}

export interface StockAnalysisMeta {
  expectedPrice: number | null;
  expectedUpsidePercentage: number | null;
  rsRating: number | null;
  daysUntilEarnings: number | null;
  shortRatioDays: number | null;
  epsBeatStreak: number | null;
  revenueBeatStreak: number | null;
  /** Foundation Score: Quality×0.40 + CompoundingQuality×0.25 + Growth×0.35. Ring engine only. */
  foundationScore: number | null;
  /** Opportunity Score: Momentum/SmartMoney/Conviction/EstimateEngine/ValueCatalyst/ForwardMomentum blend. Ring engine only. */
  opportunityScore: number | null;
  scoreVelocity: number | null;
  isAccelerating: boolean;
  foundationVelocity: number | null;
  opportunityVelocity: number | null;
  /** Factor Ring blended conviction score: Foundation × 0.40 + Opportunity × 0.60. */
  convictionScore: number | null;
  /** ConvictionScore after episodic modifier adjustments. Sort key for command centre. */
  adjustedConvictionScore: number | null;
  /** Episodic bonus/penalty chips. Empty when ring engine inactive. */
  convictionModifiers: ConvictionModifier[];
  /** Short interest as a fraction of float (0.20 = 20 %). Null when unavailable. */
  shortInterestPercent: number | null;
  /** CSS class for the short-interest chip — pre-computed by the backend. */
  shortInterestCssClass: string;
  /** Tooltip explaining the short interest level and its scoring impact. */
  shortInterestTooltip: string;
}

/** A pre-evaluated strength or warning signal for a stock. */
export interface StockInsightItem {
  /** "strength" or "warning". */
  type: string;
  text: string;
  detail: string | null;
}

/** Four-pillar narrative insight with category, severity and pillar association. */
export interface StockNarrativeItem {
  /** "strength", "concern", "catalyst", "metric", or "sell_signal". */
  category: string;
  /** "positive", "neutral", or "negative". */
  severity: string;
  /** One-line summary. */
  headline: string;
  /** Optional supporting detail. */
  detail: string | null;
  /** "foundation", "trajectory", "timing", "environment", or null for cross-cutting. */
  pillar: string | null;
}
export interface ScoreDimension {
  name: string;
  label: string;
  description: string;
  order: number;
  score: number | null;
  weight: number;
  /** 0–100: fraction of leaves that contributed a non-null score. */
  coverage: number;
  subScores: ScoreDimension[];
}

export interface ZacksSnapshot {
  zacksRank: number | null;
  last: number | null;
  changePercent: number | null;
  forwardPeRatio: number | null;
  dividendYield: number | null;
  volatility: number | null;
  trailingEps: number | null;
  epsCurrentYearEstimate: number | null;
  epsNextYearEstimate: number | null;
  epsLatestSurprise: number | null;
  syncDate: string;
}

export interface TipRanksSnapshot {
  analystConsensusLabel: string | null;
  analystBuyCount: number | null;
  analystHoldCount: number | null;
  analystSellCount: number | null;
  analystPriceTarget: number | null;
  analystUpsidePercent: number | null;
  bestAnalystConsensusLabel: string | null;
  bestAnalystBuyCount: number | null;
  bestAnalystHoldCount: number | null;
  bestAnalystSellCount: number | null;
  bestAnalystPriceTarget: number | null;
  bestAnalystUpsidePercent: number | null;
  smartScore: number | null;
  pe: number | null;
  pegRatio: number | null;
  priceToBook: number | null;
  returnOnEquity: number | null;
  fundamentalScore: number | null;
  revenueGrowth: number | null;
  technicalScore: number | null;
  technicalMomentum12M: number | null;
  technicalSma21: number | null;
  technicalSma50: number | null;
  technicalSma200: number | null;
  newsSentimentScore: number | null;
  newsBuzzRatio: number | null;
  bloggerRatioPositive: number | null;
  bloggerPositiveCount: number | null;
  bloggerNegativeCount: number | null;
  investorScore: number | null;
  investorChange7Days: number | null;
  investorChange30Days: number | null;
  insiderBuyCount3M: number | null;
  insiderSellCount3M: number | null;
  insiderBuyersCount3M: number | null;
  insiderSellersCount3M: number | null;
  shortInterestPercent: number | null;
  shortRatioDays: number | null;
  aiScore: number | null;
  aiFinancialScore: number | null;
  aiTechnicalScore: number | null;
  aiValuationScore: number | null;
  yield: number | null;
  ratingDate: string;
}

export interface FmpSnapshot {
  buyCount: number;
  holdCount: number;
  sellCount: number;
  averagePriceTarget: number | null;
  highPriceTarget: number | null;
  lowPriceTarget: number | null;
  ratingEventCount: number;
}

export interface YahooSnapshot {
  buyCount: number;
  holdCount: number;
  sellCount: number;
  averagePriceTarget: number | null;
  highPriceTarget: number | null;
  lowPriceTarget: number | null;
  ratingEventCount: number;
}

export interface SectorOption {
  id: number;
  name: string;
}

export interface IndustryOption {
  id: number;
  name: string;
  sectorId: number;
}

/** A single evaluated sell condition. */
export interface SellCondition {
  name: string;
  description: string;
  isMet: boolean;
  detail: string;
}

/** Aggregated sell analysis — populated when the stock is in the portfolio. */
export interface SellAnalysis {
  shouldConsiderSelling: boolean;
  conditions: SellCondition[];
}

/** A single analyst rating event — all domain values are pre-computed by the backend. */
export interface AnalystRating {
  ratingDate: string;
  newRating: string;
  action: string | null;
  priceTarget: number | null;
  previousPriceTarget: number | null;
  /** 0–100 numeric score mapped from newRating (90=strong buy … 10=strong sell, null=unknown). */
  ratingScore: number | null;
  /** True = PT raised vs previous; false = lowered; null = no prior PT. */
  isPtRaise: boolean | null;
  analystFirm: string | null;
  analystName: string | null;
  analystRank: number | null;
  /** Ratio 0–1 of the analyst's historically successful calls. */
  successRate: number | null;
  /** Average return across all stocks the analyst has rated. */
  avgReturn: number | null;
  /** 0–100 combined analyst quality score (SR × AR formula). */
  qualityScore: number;
  /** Quality-factor × time-decay weight relative to today. Use to normalise dot sizes. */
  qualityWeight: number;
}

/** Snapshot of all three PT computations at a single reference date. */
export interface PriceTargetSnapshot {
  rawPt: number;
  rawAnalystCount: number;
  weightedPt: number;
  coverageConfidence: number;
  topAnalystPt: number | null;
  topAnalystCount: number;
}

/** One weekly point in the backend-computed analyst PT time series. */
export interface AnalystPtSeriesPoint {
  /** ISO date string of the Sunday starting this week. */
  weekStart: string;
  /** All three PT values and metadata for this week. */
  snapshot: PriceTargetSnapshot;
}

/** Single data point for Zacks rank / SmartScore historical charts. */
export interface RatingHistoryPoint {
  date: string;
  value: number | null;
}

export interface AiScoreHistoryPoint {
  date: string;
  aiScore: number | null;
  aiFinancial: number | null;
  aiTechnical: number | null;
  aiValuation: number | null;
}

export interface AnalystCountHistoryPoint {
  date: string;
  buy: number;
  hold: number;
  sell: number;
  bestBuy: number | null;
  bestHold: number | null;
  bestSell: number | null;
}

export interface SentimentHistoryPoint {
  date: string;
  sentimentScore: number | null;
  buzzRatio: number | null;
}

/** One drug pipeline entry from TipRanks for healthcare/biotech stocks. */
export interface DrugPipelineEntry {
  name: string | null;
  condition: string | null;
  stage: string;
  status: string | null;
  studyName: string | null;
  date: string | null;
}

/** V2 scoring result: dynamic pillar array + gate-adjusted final score. */
export interface FourPillarResult {
  /** All pillar dimensions ordered by display order. Frontend loops this. */
  pillars: ScoreDimension[];
  /** Weighted average of pillar scores before gate adjustments (0–100). */
  rawScore: number | null;
  /** Gate-adjusted final score — primary ranking value. */
  convictionScore: number | null;
  /** Gate multipliers (informational). */
  foundationGateMultiplier: number;
  confluenceMultiplier: number;
  riskDampeningMultiplier: number;
  coherenceMultiplier: number;
  earningsProximityMultiplier: number;
  ptPurityMultiplier: number;
  conflictFlagged: boolean;
}

/** Shape returned by GET /api/analysis/:symbol (full detail). */
export interface StockDetail {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  industry: string;
  industryId: number;
  exchange: string;
  currentPrice: number | null;
  zacksRank: number | null;
  smartScore: number | null;
  dividendYield: number | null;
  analystUpsidePercent: number | null;
  analystPriceTarget: number | null;
  analystCount: number;
  zacksDataDate: string | null;
  tipRanksDataDate: string | null;
  priceDataDate: string | null;
  finraDataDate: string | null;
  edgarDataDate: string | null;
  finvizDataDate: string | null;
  /** ISO-8601 UTC datetime of the most recent provider sync. More accurate than date-only fields for freshness. */
  dataSyncedAt: string | null;
  buyAdvice: string;
  isTopAnalystPick: boolean;
  investmentProfile: InvestmentProfile;
  meta: StockAnalysisMeta;
  scores: ScoreDimension[];
  /** Four-pillar breakdown (Foundation/Trajectory/Timing/Environment). Null when ring engine inactive. */
  fourPillar: FourPillarResult | null;
  earningsHistory: EarningsQuarter[];
  latestZacks: ZacksSnapshot | null;
  latestTipRanks: TipRanksSnapshot | null;
  latestFmp: FmpSnapshot | null;
  latestYahoo: YahooSnapshot | null;
  consensusHistory: ConsensusHistoryPoint[];
  insiderTransactions: InsiderTransactionPoint[];
  analystRatings: AnalystRating[];
  analystPtSeries: AnalystPtSeriesPoint[];
  zacksRankHistory: RatingHistoryPoint[];
  smartScoreHistory: RatingHistoryPoint[];
  /** Trailing P/E ratio over time (weekly, up to 6 months). */
  peHistory: RatingHistoryPoint[];
  /** Short interest % of float over time (weekly, up to 6 months). */
  shortInterestHistory: RatingHistoryPoint[];
  /** Dividend yield over time (weekly, up to 6 months). */
  dividendYieldHistory: RatingHistoryPoint[];
  /** AI scores over time (last 10 weeks). */
  aiScoreHistory: AiScoreHistoryPoint[];
  /** Analyst B/H/S counts over time (all + best, last 10 weeks). */
  analystCountHistory: AnalystCountHistoryPoint[];
  /** News sentiment + buzz over time (last 10 weeks). */
  sentimentHistory: SentimentHistoryPoint[];
  sellAnalysis: SellAnalysis | null;
  /** Pre-evaluated strength and warning signals — no threshold logic needed in the frontend. */
  stockInsights: StockInsightItem[];
  /** Four-pillar narrative insights, categorized and pillar-tagged. */
  narrative: StockNarrativeItem[];
  /** Drug pipeline entries from TipRanks. Non-empty only for healthcare/biotech stocks. */
  drugPipeline: DrugPipelineEntry[];
  /** Breakout readiness signals with current value and threshold from backend. */
  breakoutSignalDetails: BreakoutSignalDetail[];
}

export interface BreakoutSignalDetail {
  name: string;
  active: boolean;
  value: string;
  threshold: string;
}

export interface ConsensusHistoryPoint {
  weekStart: string;
  strongBuyCount: number;
  buyCount: number;
  holdCount: number;
  sellCount: number;
  strongSellCount: number;
}

export interface InsiderTransactionPoint {
  date: string;
  transactionType: string;
  sharesAmount: number | null;
  insiderName: string | null;
  insiderRole: string | null;
}
