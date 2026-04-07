import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { StockSummary } from '../models/stock-summary.model';
import { StockDetail } from '../models/stock-detail.model';

@Injectable({ providedIn: 'root' })
export class StockAnalysisService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  getRankedStocks(referenceDate?: string): Observable<StockSummary[]> {
    const params = referenceDate
      ? new HttpParams().set('referenceDate', referenceDate)
      : undefined;
    return this.http.get<StockSummary[]>(`${this.base}/analysis`, { params });
  }

  getStockDetail(symbol: string, referenceDate?: string): Observable<StockDetail> {
    const params = referenceDate
      ? new HttpParams().set('referenceDate', referenceDate)
      : undefined;
    return this.http.get<StockDetail>(`${this.base}/analysis/${symbol}`, { params });
  }
}
