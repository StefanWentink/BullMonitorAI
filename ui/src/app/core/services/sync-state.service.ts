import { inject, Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { interval, Subscription } from 'rxjs';
import { switchMap } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { SyncService } from './sync.service';

export interface SyncProviderStatus {
  isRunning: boolean;
  completed: number;
  total: number;
  message: string | null;
  startedAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class SyncStateService {
  private readonly http     = inject(HttpClient);
  private readonly syncSvc  = inject(SyncService);
  private readonly base     = environment.apiBase;

  /** Live map of provider-slug → current status. Shared across all pages. */
  readonly state = signal<Record<string, SyncProviderStatus>>({});

  private pollSub?: Subscription;
  private apiPollSub?: Subscription;

  /** Fire a sync POST and start polling progress. Safe to call from any component. */
  trigger(id: string): void {
    const url = this.urlFor(id);
    this.http.post(url, null)
      .subscribe({ error: () => {} });
    this.startPolling();
  }

  /** Start polling without firing a POST — use when the POST is done externally. */
  poll(): void {
    this.startPolling();
  }

  /** Start polling the API's analysis progress endpoint (for scoring/backfill). */
  pollApi(): void {
    this.startApiPolling();
  }

  private urlFor(id: string): string {
    if (id === 'benchmark-prices') return `${this.base}/seed/benchmarks`;
    if (id === 'polygon-prices') return `${this.base}/sync/prices/polygon`;
    return `${this.base}/sync/${this.pathFor(id)}`;
  }

  private pathFor(id: string): string {
    if (id === 'historical') return 'prices/historical';
    return id;
  }

  private startPolling(): void {
    if (this.pollSub) return;
    this.fetchProgress();
    this.pollSub = interval(2000)
      .pipe(switchMap(() => this.http.get<Record<string, SyncProviderStatus>>(`${this.base}/sync/progress`)))
      .subscribe({
        next: state => {
          this.state.set(state);
          if (!Object.values(state).some(s => s.isRunning)) this.stopPolling();
        },
        error: () => this.stopPolling(),
      });
  }

  private fetchProgress(): void {
    this.http.get<Record<string, SyncProviderStatus>>(`${this.base}/sync/progress`)
      .subscribe({ next: s => this.state.set(s), error: () => {} });
  }

  private stopPolling(): void {
    this.pollSub?.unsubscribe();
    this.pollSub = undefined;
  }

  private startApiPolling(): void {
    if (this.apiPollSub) return;
    this.fetchApiProgress();
    this.apiPollSub = interval(2000)
      .pipe(switchMap(() => this.http.get<Record<string, SyncProviderStatus>>(`${this.base}/analysis/progress`)))
      .subscribe({
        next: state => {
          this.state.update(current => ({ ...current, ...state }));
          if (!Object.values(state).some(s => s.isRunning)) this.stopApiPolling();
        },
        error: () => this.stopApiPolling(),
      });
  }

  private fetchApiProgress(): void {
    this.http.get<Record<string, SyncProviderStatus>>(`${this.base}/analysis/progress`)
      .subscribe({ next: s => this.state.update(current => ({ ...current, ...s })), error: () => {} });
  }

  /** Cancel a running sync topic. Optimistically marks it stopped in local state. */
  cancel(id: string): void {
    this.state.update(current => {
      const existing = current[id];
      if (!existing) return current;
      return { ...current, [id]: { ...existing, isRunning: false, message: 'Cancelling…' } };
    });
    this.syncSvc.cancelSync(id).subscribe({ error: () => {} });
  }

  private stopApiPolling(): void {
    this.apiPollSub?.unsubscribe();
    this.apiPollSub = undefined;
  }
}
