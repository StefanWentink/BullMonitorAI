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

  syncTipRanks(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/tipranks`, null);
  }

  syncPrices(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices`, null);
  }

  syncHistoricalPrices(): Observable<SyncResult> {
    return this.http.post<SyncResult>(`${this.base}/sync/prices/historical`, null);
  }

  syncMacro(): Observable<{ synced: boolean }> {
    return this.http.post<{ synced: boolean }>(`${this.base}/sync/macro`, null);
  }
}
