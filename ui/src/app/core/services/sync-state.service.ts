import { inject, Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { interval, Subscription } from 'rxjs';
import { switchMap } from 'rxjs/operators';
import { environment } from '../../../environments/environment';

export interface SyncProviderStatus {
  isRunning: boolean;
  completed: number;
  total: number;
  message: string | null;
  startedAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class SyncStateService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBase;

  /** Live map of provider-slug → current status. Shared across all pages. */
  readonly state = signal<Record<string, SyncProviderStatus>>({});

  private pollSub?: Subscription;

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

  private urlFor(id: string): string {
    if (id === 'benchmark-prices') return `${this.base}/seed/benchmarks`;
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
}
