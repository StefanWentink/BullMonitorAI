import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  PortfolioSummary,
  RegisterTransactionRequest,
  StockPortfolio,
  PositionHealth,
  PortfolioAction,
  ProactiveSwitchResult,
} from '../models/portfolio.model';

@Injectable({ providedIn: 'root' })
export class PortfolioService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBase}/portfolio`;

  getSummary(eurRate?: number): Observable<PortfolioSummary> {
    const params = eurRate != null ? { eurRate: String(eurRate) } : undefined;
    return this.http.get<PortfolioSummary>(this.base, params ? { params } : undefined);
  }

  getPositionById(id: number, eurRate?: number): Observable<StockPortfolio> {
    const params = eurRate != null ? { eurRate: String(eurRate) } : undefined;
    return this.http.get<StockPortfolio>(`${this.base}/by-id/${id}`, params ? { params } : undefined);
  }

  registerTransactionById(id: number, req: RegisterTransactionRequest): Observable<unknown> {
    return this.http.post(`${this.base}/by-id/${id}`, req);
  }

  deleteTransaction(id: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/${id}`);
  }

  // ── Phase 4 — Portfolio Intelligence ─────────────────────────────────────

  /** All positions with thesis-integrity status, sorted by urgency. */
  getPositionHealth(): Observable<PositionHealth[]> {
    return this.http.get<PositionHealth[]>(`${this.base}/health`);
  }

  /** Single position with full pillar breakdown and all exit/watch signals. */
  getPositionDetail(symbol: string): Observable<PositionHealth> {
    return this.http.get<PositionHealth>(`${this.base}/health/${symbol}`);
  }

  /** Actionable list: Exit and Watch positions paired with replacement candidates. */
  getPortfolioActions(): Observable<PortfolioAction[]> {
    return this.http.get<PortfolioAction[]>(`${this.base}/actions`);
  }

  /** For every held position, the qualifying alternative count and top candidates. */
  getSwitchOpportunities(): Observable<ProactiveSwitchResult[]> {
    return this.http.get<ProactiveSwitchResult[]>(`${this.base}/switch-opportunities`);
  }
}
