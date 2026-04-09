export interface WeightedComponent {
  name: string;
  description: string;
  value: number | null;
  weight: number;
}

export interface ScoreResult {
  score: number | null;
  components: WeightedComponent[];
}

export interface StockScores {
  analystConvictionScore: ScoreResult | null;
  momentumScore: ScoreResult | null;
  fundamentalScore: ScoreResult | null;
  growthScore: ScoreResult | null;
  incomeScore: ScoreResult | null;
  sentimentScore: ScoreResult | null;
  aiInsightScore: ScoreResult | null;
  insiderActivityScore: ScoreResult | null;
  overallScore: ScoreResult | null;
  buyAdvice: string;
  expectedPrice: number | null;
  expectedUpsidePercentage: number | null;
  rsRating: number | null;
  daysUntilEarnings: number | null;
  shortInterestPercent: number | null;
}

/** Shape returned by GET /api/analysis (list projection). */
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
}
