import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { StockSummary, StockRiser, MomentumWatchEntry, MlLeaderboardEntry, ConvictionPickResult, StockAnalystConviction, RankingMomentumEntry, ConvictionLeaderEntry } from '../models/stock-summary.model';
import { IndustryOption, SectorOption, ScoreHistoryPoint, StockDetail, StockPricePoint } from '../models/stock-detail.model';
import { PagedStocks } from '../models/portfolio.model';
import { MacroRegime } from '../models/macro.model';
import { TrackRecordResult } from '../models/track-record.model';

@Injectable({ providedIn: 'root' })
export class StockAnalysisService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  getStats(referenceDate?: string): Observable<{ totalCount: number; scoredCount: number; highConviction: number; avgScore: number | null; highConvictionPercent: number }> {
    const params = referenceDate ? new HttpParams().set('referenceDate', referenceDate) : undefined;
    return this.http.get<{ totalCount: number; scoredCount: number; highConviction: number; avgScore: number | null; highConvictionPercent: number }>(`${this.base}/analysis/stats`, { params });
  }

  getRisers(days = 14, topN = 20): Observable<StockRiser[]> {
    const params = new HttpParams().set('days', days.toString()).set('topN', topN.toString());
    return this.http.get<StockRiser[]>(`${this.base}/analysis/risers`, { params });
  }

  getRankedStocks(page = 1, pageSize = 50, referenceDate?: string): Observable<PagedStocks<StockSummary>> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());
    if (referenceDate) params = params.set('referenceDate', referenceDate);
    return this.http.get<PagedStocks<StockSummary>>(`${this.base}/analysis`, { params });
  }

  getStockDetail(symbol: string, referenceDate?: string): Observable<StockDetail> {
    const params = referenceDate
      ? new HttpParams().set('referenceDate', referenceDate)
      : undefined;
    return this.http.get<StockDetail>(`${this.base}/analysis/${symbol}`, { params });
  }

  getStockDetailById(id: number, referenceDate?: string): Observable<StockDetail> {
    const params = referenceDate
      ? new HttpParams().set('referenceDate', referenceDate)
      : undefined;
    return this.http.get<StockDetail>(`${this.base}/analysis/by-id/${id}`, { params });
  }

  getPriceHistory(symbol: string, days = 90): Observable<StockPricePoint[]> {
    const params = new HttpParams().set('days', days.toString());
    return this.http.get<StockPricePoint[]>(`${this.base}/analysis/${symbol}/prices`, { params });
  }

  getPriceHistoryById(id: number, days = 90): Observable<StockPricePoint[]> {
    const params = new HttpParams().set('days', days.toString());
    return this.http.get<StockPricePoint[]>(`${this.base}/analysis/by-id/${id}/prices`, { params });
  }

  getAnalystLeaderboard(topN = 25): Observable<import('../models/stock-summary.model').AnalystLeaderboardEntry[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<import('../models/stock-summary.model').AnalystLeaderboardEntry[]>(`${this.base}/analysis/analyst-leaderboard`, { params })
      .pipe(catchError(() => of([])));
  }

  getAnalystConviction(topN = 30): Observable<StockAnalystConviction[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<StockAnalystConviction[]>(`${this.base}/analysis/analyst-conviction`, { params })
      .pipe(catchError(() => of([])));
  }

  getRankingMomentum(topN = 100): Observable<RankingMomentumEntry[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<RankingMomentumEntry[]>(`${this.base}/analysis/ranking-momentum`, { params })
      .pipe(catchError(() => of([])));
  }

  getConvictionLeaders(topN = 25): Observable<ConvictionLeaderEntry[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<ConvictionLeaderEntry[]>(`${this.base}/analysis/conviction-leaders`, { params })
      .pipe(catchError(() => of([])));
  }

  getMomentumWatch(topN = 50): Observable<MomentumWatchEntry[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<MomentumWatchEntry[]>(`${this.base}/analysis/momentum-watch`, { params })
      .pipe(catchError(() => of([])));
  }

  getMlLeaderboard(topN = 50): Observable<MlLeaderboardEntry[]> {
    const params = new HttpParams().set('topN', topN.toString());
    return this.http.get<MlLeaderboardEntry[]>(`${this.base}/analysis/ml-leaderboard`, { params })
      .pipe(catchError(() => of([])));
  }

  getConvictionPick(): Observable<ConvictionPickResult | null> {
    return this.http.get<ConvictionPickResult>(`${this.base}/analysis/conviction-pick`)
      .pipe(catchError(() => of(null)));
  }

  recalculateScores(from: string, to: string): Observable<void> {
    const params = new HttpParams().set('from', from).set('to', to).set('overwrite', 'true');
    return this.http.post<void>(`${this.base}/analysis/snapshot/backfill`, null, { params });
  }

  getScoreHistoryById(id: number, days = 90): Observable<ScoreHistoryPoint[]> {
    const params = new HttpParams().set('days', days.toString());
    return this.http.get<ScoreHistoryPoint[]>(`${this.base}/analysis/by-id/${id}/score-history`, { params });
  }

  getSectors(): Observable<SectorOption[]> {
    return this.http.get<SectorOption[]>(`${this.base}/refs/sectors`);
  }

  getIndustries(sectorId?: number): Observable<IndustryOption[]> {
    const params = sectorId != null
      ? new HttpParams().set('sectorId', sectorId.toString())
      : undefined;
    return this.http.get<IndustryOption[]>(`${this.base}/refs/industries`, { params });
  }

  updateIndustry(symbol: string, industryId: number): Observable<void> {
    return this.http.patch<void>(`${this.base}/stocks/${symbol}/industry`, { industryId });
  }

  updateIndustryById(id: number, industryId: number): Observable<void> {
    return this.http.patch<void>(`${this.base}/stocks/by-id/${id}/industry`, { industryId });
  }

  getMacroRegime(): Observable<MacroRegime | null> {
    return this.http.get<MacroRegime | null>(`${this.base}/macro/regime`).pipe(
      catchError(() => of(null))
    );
  }

  getTrackRecord(days?: number): Observable<TrackRecordResult | null> {
    const params = days ? new HttpParams().set('days', days) : undefined;
    return this.http.get<TrackRecordResult>(`${this.base}/analysis/track-record`, { params }).pipe(
      catchError(() => of(null))
    );
  }
}
