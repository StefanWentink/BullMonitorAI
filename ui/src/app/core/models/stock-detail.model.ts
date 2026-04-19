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

export interface ScoreHistoryPoint {
  date: string;
  overallScore: number | null;
  momentumScore: number | null;
  fundamentalScore: number | null;
  growthScore: number | null;
}

export interface StockAnalysisMeta {
  expectedPrice: number | null;
  expectedUpsidePercentage: number | null;
  rsRating: number | null;
  daysUntilEarnings: number | null;
  shortInterestPercent: number | null;
  shortRatioDays: number | null;
  epsBeatStreak: number | null;
  revenueBeatStreak: number | null;
  compounderScore: number | null;
  catalystScore: number | null;
  momentumProfileScore: number | null;
  scoreVelocity: number | null;
  isAccelerating: boolean;
  compounderVelocity: number | null;
  catalystVelocity: number | null;
  momentumProfileVelocity: number | null;
}

export interface ScoreDimension {
  name: string;
  label: string;
  description: string;
  order: number;
  score: number | null;
  weight: number;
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

/** A single analyst rating event with quality metrics for weighted PT computation. */
export interface AnalystRating {
  ratingDate: string;
  newRating: string;
  action: string | null;
  priceTarget: number | null;
  previousPriceTarget: number | null;
  analystFirm: string | null;
  analystName: string | null;
  analystRank: number | null;
  /** Ratio 0–1 of the analyst's historically successful calls. 0.85 = excellent. */
  analystSuccessRate: number | null;
  /** Average return across all stocks the analyst has rated. Higher = more credible PT. */
  analystAvgReturn: number | null;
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
  buyAdvice: string;
  investmentProfile: InvestmentProfile;
  meta: StockAnalysisMeta;
  scores: ScoreDimension[];
  earningsHistory: EarningsQuarter[];
  latestZacks: ZacksSnapshot | null;
  latestTipRanks: TipRanksSnapshot | null;
  latestFmp: FmpSnapshot | null;
  latestYahoo: YahooSnapshot | null;
  consensusHistory: ConsensusHistoryPoint[];
  insiderTransactions: InsiderTransactionPoint[];
  analystRatings: AnalystRating[];
  sellAnalysis: SellAnalysis | null;
}

export interface ConsensusHistoryPoint {
  weekStart: string;
  buyCount: number;
  holdCount: number;
  sellCount: number;
}

export interface InsiderTransactionPoint {
  transactionDate: string;
  transactionType: string;
  sharesAmount: number | null;
  insiderName: string | null;
  insiderRole: string | null;
}
