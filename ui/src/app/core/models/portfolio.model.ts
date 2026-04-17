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
}
