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
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatTableModule } from '@angular/material/table';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { SyncStateService, SyncProviderStatus } from '../../core/services/sync-state.service';
import { ExchangeRateService, ExchangeRate } from '../../core/services/exchange-rate.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { StockSummary } from '../../core/models/stock-summary.model';
import { PortfolioSummary } from '../../core/models/portfolio.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { adviceClass } from '../../shared/score-meta';

interface SyncItem {
  id: string;
  label: string;
  description: string;
  icon: string;
}

@Component({
  selector: 'bm-dashboard',
  standalone: true,
  imports: [
    DecimalPipe, PercentPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatProgressSpinnerModule, MatProgressBarModule, MatTooltipModule,
    MatDividerModule, MatChipsModule, MatTableModule,
    ScoreBadgeComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent implements OnInit {
  private readonly svc          = inject(StockAnalysisService);
  private readonly syncStateSvc = inject(SyncStateService);
  private readonly rateSvc      = inject(ExchangeRateService);
  private readonly portfolioSvc = inject(PortfolioService);
  private readonly router       = inject(Router);
  private readonly destroyRef   = inject(DestroyRef);

  // ── Data ──────────────────────────────────────────────────────────────────

  readonly loading    = signal(true);
  readonly error      = signal<string | null>(null);
  readonly allStocks  = signal<StockSummary[]>([]);
  readonly rate       = signal<ExchangeRate | null>(null);
  readonly rateLoading = signal(false);

  readonly portfolioSummary  = signal<PortfolioSummary | null>(null);
  readonly portfolioLoading  = signal(false);
  readonly ownedPositions    = computed(() =>
    this.portfolioSummary()?.positions.filter(p => p.netShares > 0) ?? []
  );
  readonly portfolioColumns  = ['symbol', 'shares', 'costUsd', 'valueEur', 'pnlEur', 'pnlPct'];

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

  readonly syncItems: SyncItem[] = [
    { id: 'zacks',    label: 'Zacks',    description: 'Ratings & earnings revisions',                                          icon: 'analytics'  },
    { id: 'tipranks', label: 'TipRanks', description: 'Smart Score & analyst ratings',                                          icon: 'stars'      },
    { id: 'prices',   label: 'Prices',   description: 'TipRanks first, Yahoo fallback · fetches missing prices up to today per ticker', icon: 'show_chart' },
  ];

  readonly adviceClass = adviceClass;
  readonly top25Columns = ['rank', 'symbol', 'name', 'currentPrice', 'analystUpsidePercent', 'overallScore', 'buyAdvice'];

  // ── Lifecycle ─────────────────────────────────────────────────────────────

  ngOnInit(): void {
    this.loadStocks();
    this.loadRate();
    this.loadPortfolio();
  }

  private loadStocks(): void {
    this.loading.set(true);
    this.svc.getRankedStocks(1, 500)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.allStocks.set(data.items); this.loading.set(false); },
        error: () => { this.error.set('Failed to load stock data.'); this.loading.set(false); },
      });
  }

  loadPortfolio(): void {
    this.portfolioLoading.set(true);
    this.portfolioSvc.getSummary()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: s  => { this.portfolioSummary.set(s); this.portfolioLoading.set(false); },
        error: () => { this.portfolioLoading.set(false); },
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

  /** Delegated to the root SyncStateService — survives navigation. */
  sync(id: string): void {
    this.syncStateSvc.trigger(id);
  }

  syncStatus(id: string): 'idle' | 'syncing' | 'done' | 'error' {
    const s = this.syncStateSvc.state()[id];
    if (!s) return 'idle';
    if (s.isRunning) return 'syncing';
    if (s.message?.toLowerCase().startsWith('error')) return 'error';
    if (s.message) return 'done';
    return 'idle';
  }

  syncProgress(id: string): SyncProviderStatus | null {
    return this.syncStateSvc.state()[id] ?? null;
  }

  isSyncing(id: string): boolean {
    return this.syncStatus(id) === 'syncing';
  }

  private updateSyncItem(_id: string, _status: unknown, _message: string): void { /* replaced by SyncStateService */ }

  toEur(usd: number | null): number | null {
    const r = this.rate()?.usdToEur;
    if (usd == null || r == null) return null;
    return usd * r;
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
