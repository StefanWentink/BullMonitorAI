import {
  Component, inject, signal, computed, OnInit, DestroyRef
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { DecimalPipe, PercentPipe, DatePipe } from '@angular/common';

import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatTableModule } from '@angular/material/table';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { SyncService, SyncResult } from '../../core/services/sync.service';
import { ExchangeRateService, ExchangeRate } from '../../core/services/exchange-rate.service';
import { StockSummary } from '../../core/models/stock-summary.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { adviceClass } from '../../shared/score-meta';

type SyncStatus = 'idle' | 'syncing' | 'done' | 'error';

interface SyncItem {
  id: string;
  label: string;
  description: string;
  icon: string;
  status: SyncStatus;
  message: string;
}

@Component({
  selector: 'bm-dashboard',
  standalone: true,
  imports: [
    DecimalPipe, PercentPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatProgressSpinnerModule, MatTooltipModule,
    MatDividerModule, MatChipsModule, MatTableModule,
    ScoreBadgeComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent implements OnInit {
  private readonly svc      = inject(StockAnalysisService);
  private readonly syncSvc  = inject(SyncService);
  private readonly rateSvc  = inject(ExchangeRateService);
  private readonly router   = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  // ── Data ──────────────────────────────────────────────────────────────────

  readonly loading    = signal(true);
  readonly error      = signal<string | null>(null);
  readonly allStocks  = signal<StockSummary[]>([]);
  readonly rate       = signal<ExchangeRate | null>(null);
  readonly rateLoading = signal(false);

  readonly top25 = computed(() =>
    [...this.allStocks()]
      .filter(s => s.scores.overallScore?.score != null)
      .sort((a, b) => (b.scores.overallScore!.score! - a.scores.overallScore!.score!))
      .slice(0, 25)
  );

  readonly statsTotal   = computed(() => this.allStocks().length);
  readonly statsStrongBuys = computed(() =>
    this.allStocks().filter(s => s.scores.buyAdvice === 'Strong Buy').length
  );
  readonly statsAvgScore = computed(() => {
    const scored = this.allStocks().filter(s => s.scores.overallScore?.score != null);
    if (!scored.length) return null;
    return scored.reduce((sum, s) => sum + s.scores.overallScore!.score!, 0) / scored.length;
  });

  // ── Sync panel ────────────────────────────────────────────────────────────

  readonly syncItems = signal<SyncItem[]>([
    { id: 'zacks',      label: 'Zacks',               description: 'Ratings & earnings revisions', icon: 'analytics',   status: 'idle', message: '' },
    { id: 'tipranks',   label: 'TipRanks',            description: 'Smart Score & analyst ratings', icon: 'stars',       status: 'idle', message: '' },
    { id: 'prices',     label: 'Prices (latest)',      description: 'Today\'s closing prices',      icon: 'show_chart',  status: 'idle', message: '' },
    { id: 'historical', label: 'Prices (historical)',  description: 'Full 5-year OHLCV history',    icon: 'history',     status: 'idle', message: '' },
  ]);

  readonly adviceClass = adviceClass;
  readonly top25Columns = ['rank', 'symbol', 'name', 'currentPrice', 'analystUpsidePercent', 'overallScore', 'buyAdvice'];

  // ── Lifecycle ─────────────────────────────────────────────────────────────

  ngOnInit(): void {
    this.loadStocks();
    this.loadRate();
  }

  private loadStocks(): void {
    this.loading.set(true);
    this.svc.getRankedStocks()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.allStocks.set(data); this.loading.set(false); },
        error: () => { this.error.set('Failed to load stock data.'); this.loading.set(false); },
      });
  }

  loadRate(): void {
    this.rateLoading.set(true);
    this.rateSvc.getUsdEur()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: r  => { this.rate.set(r); this.rateLoading.set(false); },
        error: () => { this.rateLoading.set(false); },
      });
  }

  // ── Sync ──────────────────────────────────────────────────────────────────

  sync(id: string): void {
    this.updateSyncItem(id, 'syncing', '');
    const obs$ = id === 'zacks'      ? this.syncSvc.syncZacks()
               : id === 'tipranks'   ? this.syncSvc.syncTipRanks()
               : id === 'prices'     ? this.syncSvc.syncPrices()
               : this.syncSvc.syncHistoricalPrices();

    obs$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (r: SyncResult) => {
        const msg = `✓ ${r.itemsImported} imported` +
          (r.itemsUpdated ? `, ${r.itemsUpdated} updated` : '') +
          ` in ${r.durationSeconds.toFixed(1)}s`;
        this.updateSyncItem(id, 'done', msg);
        if (id === 'zacks' || id === 'tipranks') this.loadStocks();
      },
      error: (err: unknown) => {
        const msg = err instanceof Error ? err.message : 'Sync failed';
        this.updateSyncItem(id, 'error', msg);
      },
    });
  }

  isSyncing(id: string): boolean {
    return this.syncItems().find(s => s.id === id)?.status === 'syncing';
  }

  private updateSyncItem(id: string, status: SyncStatus, message: string): void {
    this.syncItems.update(items =>
      items.map(item => item.id === id ? { ...item, status, message } : item)
    );
  }

  navigate(symbol: string): void {
    this.router.navigate(['/stocks', symbol]);
  }

  scoreOf(row: StockSummary, key: string): number | null {
    const val = (row.scores as unknown as Record<string, unknown>)[key];
    if (val == null) return null;
    if (typeof val === 'object' && 'score' in (val as object))
      return (val as { score: number | null }).score;
    return typeof val === 'number' ? val : null;
  }
}
