/** Shape returned by GET /api/analysis (list projection). */
export interface InvestmentProfile {
  isLongTermBuy: boolean;
  isMediumTermBuy: boolean;
  isQuickWin: boolean;
  isDiamond: boolean;
  isSqueezeSetup: boolean;
  isOnRegShoThreshold: boolean;
  hedgeFundAccumulating: boolean;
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
}

export interface StockSummary {
  symbol: string;
  name: string;
  sector: string;
  exchange: string;
  currentPrice: number | null;
  zacksRank: number | null;
  smartScore: number | null;
  dividendYield: number | null;
  analystPriceTarget: number | null;
  analystCount: number;
  analystUpsidePercent: number | null;
  zacksDataDate: string | null;
  tipRanksDataDate: string | null;
  priceDataDate: string | null;
  scores: StockScores;
  /** OverallScore delta vs. last persisted snapshot.  Null when no baseline exists. */
  scoreVelocity: number | null;
  /** True when scoreVelocity exceeds the configured threshold. */
  isAccelerating: boolean;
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
