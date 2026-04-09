import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ExchangeRate {
  usdToEur: number | null;
  eurToUsd: number | null;
  updatedAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class ExchangeRateService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  getUsdEur(): Observable<ExchangeRate> {
    return this.http.get<ExchangeRate>(`${this.base}/rates/usdeur`);
  }
}
