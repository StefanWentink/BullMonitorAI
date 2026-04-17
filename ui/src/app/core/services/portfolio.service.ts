import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  PortfolioSummary,
  RegisterTransactionRequest,
  StockPortfolio,
} from '../models/portfolio.model';

@Injectable({ providedIn: 'root' })
export class PortfolioService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBase}/portfolio`;

  getSummary(eurRate?: number): Observable<PortfolioSummary> {
    const params = eurRate != null ? { eurRate: eurRate.toString() } : {};
    return this.http.get<PortfolioSummary>(this.base, { params });
  }

  getPositionById(id: number, eurRate?: number): Observable<StockPortfolio> {
    const params = eurRate != null ? { eurRate: eurRate.toString() } : {};
    return this.http.get<StockPortfolio>(`${this.base}/by-id/${id}`, { params });
  }

  registerTransactionById(id: number, req: RegisterTransactionRequest): Observable<unknown> {
    return this.http.post(`${this.base}/by-id/${id}`, req);
  }

  deleteTransaction(id: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/${id}`);
  }
}
