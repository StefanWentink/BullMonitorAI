import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface SyncResult {
  itemsImported: number;
  itemsSkipped?: number;
  itemsUpdated?: number;
  durationSeconds: number;
}

@Injectable({ providedIn: 'root' })
export class SyncService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  syncZacks(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/zacks`, null);
  }

  syncZacksBySymbol(symbol: string): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/zacks/${symbol}`, null);
  }

  syncTipRanks(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/tipranks`, null);
  }

  syncTipRanksBySymbol(symbol: string): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/tipranks/${symbol}`, null);
  }

  syncPrices(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices`, null);
  }

  syncPricesBySymbol(symbol: string): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices/${symbol}`, null);
  }

  syncHistoricalPrices(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices/historical`, null);
  }

  syncMacro(): Observable<{ synced: boolean }> {
    return this.http.post<{ synced: boolean }>(`${this.base}/sync/macro`, null);
  }

  syncMacroHistory(years = 2): Observable<{ synced: boolean; years: number }> {
    return this.http.post<{ synced: boolean; years: number }>(
      `${this.base}/sync/macro/history?years=${years}`, null);
  }

  syncPolygonPrices(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices/polygon`, null);
  }

  syncFinra(): Observable<void> {
    return this.http.post<void>(`${this.base}/sync/finra`, null);
  }

  seedBenchmarks(): Observable<void> {
    return this.http.post<void>(`${this.base}/seed/benchmarks`, null);
  }

  compactSnapshots(): Observable<void> {
    return this.http.post<void>(`${this.base}/maintenance/compact-snapshots`, null);
  }

  compactAllSnapshots(): Observable<void> {
    return this.http.post<void>(`${this.base}/maintenance/compact-snapshots/all`, null);
  }

  cancelSync(key: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/sync/${key}/cancel`);
  }
}
