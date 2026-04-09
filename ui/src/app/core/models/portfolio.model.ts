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
  netShares: number;
  avgBuyPrice: number;
  totalCostUsd: number;
  latestPriceUsd: number | null;
  latestPriceDate: string | null;
  currentValueUsd: number | null;
  unrealizedPnlUsd: number | null;
  unrealizedPnlPct: number | null;
}

export interface StockPortfolio {
  symbol: string;
  name: string;
  position: PortfolioPosition;
  transactions: PortfolioTransaction[];
}

export interface PortfolioSummaryPosition {
  symbol: string;
  stockName: string;
  netShares: number;
  avgBuyPrice: number;
  totalCostUsd: number;
  latestPriceUsd: number | null;
  latestPriceDate: string | null;
  currentValueUsd: number | null;
  unrealizedPnlUsd: number | null;
  unrealizedPnlPct: number | null;
  transactionCount: number;
}

export interface PortfolioSummary {
  totalCostUsd: number;
  positions: PortfolioSummaryPosition[];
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
