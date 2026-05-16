export interface PortfolioTransaction {
  id: number;
  quantity: number;
  side: 'Buy' | 'Sell';
  pricePerShare: number;
  transactionDate: string;
  usdEurRate: number | null;
  note: string | null;
  totalValueUsd: number;
  createdAt: string;
}

export interface PortfolioPosition {
  symbol: string;
  stockName: string;
  stockId: number;
  netShares: number;
  avgBuyPriceUsd: number;
  costUsd: number;
  costEur: number | null;
  latestPriceUsd: number | null;
  latestPriceDate: string | null;
  currentValueUsd: number | null;
  currentValueEur: number | null;
  gainUsd: number | null;
  gainUsdPct: number | null;
  gainEur: number | null;
  gainEurPct: number | null;
  fxContributionEur: number | null;
  trend7dPct: number | null;
  trend30dPct: number | null;
  transactionCount: number;
}

export interface StockPortfolio {
  symbol: string;
  name: string;
  position: PortfolioPosition;
  transactions: PortfolioTransaction[];
}

export interface PortfolioSummary {
  totalCostUsd: number;
  totalCostEur: number | null;
  totalCurrentValueUsd: number | null;
  totalCurrentValueEur: number | null;
  totalGainUsd: number | null;
  totalGainUsdPct: number | null;
  totalGainEur: number | null;
  totalGainEurPct: number | null;
  positions: PortfolioPosition[];
}

export interface RegisterTransactionRequest {
  quantity: number;
  pricePerShare: number;
  transactionDate: string;
  usdEurRate: number | null;
  note: string | null;
}

export interface PagedStocks<T> {
  total: number;
  page: number;
  pageSize: number;
  items: T[];
  /** UTC timestamp when the backend computed (or served from cache) these results. */
  computedAt: string | null;
}

// ── Phase 4 — Portfolio Intelligence ─────────────────────────────────────────

export type ThesisStatus = 'Intact' | 'Watch' | 'Exit';

export interface ReplacementCandidate {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  overallScore: number | null;
  scoreDelta: number | null;
  scoreTrend: number | null;
  momentum: string;
  rank: number | null;
  netBenefit: number | null;
}

export interface PositionHealth {
  stockId: number;
  symbol: string;
  name: string;
  entryDate: string;
  entryPrice: number;
  entryOverallScore: number | null;
  entryRank: number | null;
  currentScore: number | null;
  currentRank: number | null;
  dataCoverage: number;
  scoreDelta: number | null;
  rankDelta: number | null;
  scoreTrend: number | null;
  scoreMomentum: string;
  momentumScore: number | null;
  convictionScore: number | null;
  growthScore: number | null;
  qualityScore: number | null;
  thesisStatus: ThesisStatus;
  exitSignals: string[];
  watchSignals: string[];
  /** SrCnn anomaly score 0–100. High = behaving unlike own history. Null when insufficient history. */
  anomalyScore: number | null;
  topReplacement: ReplacementCandidate | null;
}

export interface PortfolioAction {
  position: PositionHealth;
  replacement: ReplacementCandidate | null;
  actionLabel: string;
  primaryReason: string;
  urgencyScore: number;
}

export type SellConviction = 'Low' | 'Moderate' | 'High';

export interface ProactiveSwitchOpportunity {
  stockId: number;
  symbol: string;
  name: string;
  sector: string;
  currentPrice: number | null;
  overallScore: number | null;
  scoreVelocity28d: number | null;
  currentRank: number | null;
  buyAdvice: string;
  scoreImprovement: number;
  convictionScore: number | null;
  foundationScore: number | null;
  trajectoryScore: number | null;
  timingScore: number | null;
  environmentScore: number | null;
  netBenefit: number;
  reasons: string[];
}

export interface ProactiveSwitchResult {
  heldStockId: number;
  heldSymbol: string;
  heldScore: number | null;
  heldVelocity28d: number | null;
  heldPriceReturnSinceEntry: number | null;
  candidates: ProactiveSwitchOpportunity[];
  qualifyingAlternativeCount: number;
  sellConviction: SellConviction;
}
