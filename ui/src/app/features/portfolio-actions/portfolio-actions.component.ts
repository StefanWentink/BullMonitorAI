import {
  Component, inject, signal, computed, OnInit, DestroyRef, ChangeDetectionStrategy,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { DecimalPipe } from '@angular/common';

import { MatCardModule }             from '@angular/material/card';
import { MatButtonModule }           from '@angular/material/button';
import { MatIconModule }             from '@angular/material/icon';
import { MatChipsModule }            from '@angular/material/chips';
import { MatProgressSpinnerModule }  from '@angular/material/progress-spinner';
import { MatTooltipModule }          from '@angular/material/tooltip';
import { MatDividerModule }          from '@angular/material/divider';
import { MatTableModule }            from '@angular/material/table';
import { MatTabsModule }             from '@angular/material/tabs';
import { MatBadgeModule }            from '@angular/material/badge';

import { PortfolioService }          from '../../core/services/portfolio.service';
import { PositionHealth, PortfolioAction, ThesisStatus } from '../../core/models/portfolio.model';

@Component({
  selector: 'bm-portfolio-actions',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DecimalPipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatChipsModule, MatProgressSpinnerModule, MatTooltipModule,
    MatDividerModule, MatTableModule, MatTabsModule, MatBadgeModule,
  ],
  templateUrl: './portfolio-actions.component.html',
  styleUrl:    './portfolio-actions.component.scss',
})
export class PortfolioActionsComponent implements OnInit {
  private readonly svc       = inject(PortfolioService);
  private readonly router    = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  // ── State ─────────────────────────────────────────────────────────────────

  readonly loading      = signal(true);
  readonly error        = signal<string | null>(null);
  readonly positions    = signal<PositionHealth[]>([]);
  readonly actions      = signal<PortfolioAction[]>([]);
  readonly actionsLoading = signal(false);

  // ── Derived ───────────────────────────────────────────────────────────────

  readonly exitPositions  = computed(() => this.positions().filter(p => p.thesisStatus === 'Exit'));
  readonly watchPositions = computed(() => this.positions().filter(p => p.thesisStatus === 'Watch'));
  readonly intactPositions = computed(() => this.positions().filter(p => p.thesisStatus === 'Intact'));

  readonly exitCount  = computed(() => this.exitPositions().length);
  readonly watchCount = computed(() => this.watchPositions().length);

  // ── Lifecycle ─────────────────────────────────────────────────────────────

  ngOnInit(): void {
    this.loadHealth();
    this.loadActions();
  }

  loadHealth(): void {
    this.loading.set(true);
    this.error.set(null);
    this.svc.getPositionHealth()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: positions => { this.positions.set(positions); this.loading.set(false); },
        error: err => {
          this.error.set('Failed to load position health — ' + (err?.message ?? 'unknown error'));
          this.loading.set(false);
        },
      });
  }

  loadActions(): void {
    this.actionsLoading.set(true);
    this.svc.getPortfolioActions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: actions => { this.actions.set(actions); this.actionsLoading.set(false); },
        error: () => this.actionsLoading.set(false),
      });
  }

  // ── Helpers ───────────────────────────────────────────────────────────────

  navigate(symbol: string): void {
    this.router.navigate(['/stocks', symbol]);
  }

  statusIcon(s: ThesisStatus): string {
    return s === 'Exit' ? 'cancel' : s === 'Watch' ? 'warning' : 'check_circle';
  }

  statusClass(s: ThesisStatus): string {
    return s === 'Exit' ? 'chip-exit' : s === 'Watch' ? 'chip-watch' : 'chip-intact';
  }

  anomalyLabel(score: number | null): string {
    if (score == null) return '';
    if (score >= 85) return `🔴 Anomaly ${score.toFixed(0)}`;
    if (score >= 70) return `🟡 Anomaly ${score.toFixed(0)}`;
    return '';
  }

  trendArrow(slope: number | null): string {
    if (slope == null) return '–';
    if (slope > 0.3)  return `▲ ${slope.toFixed(2)}`;
    if (slope < -0.3) return `▼ ${slope.toFixed(2)}`;
    return `→ ${slope.toFixed(2)}`;
  }

  trendClass(slope: number | null): string {
    if (slope == null) return '';
    if (slope > 0.3)  return 'trend-up';
    if (slope < -0.3) return 'trend-down';
    return 'trend-flat';
  }

  scoreChip(delta: number | null): string {
    if (delta == null) return '–';
    const sign = delta > 0 ? '+' : '';
    return `${sign}${delta.toFixed(1)} pts`;
  }

  scoreChipClass(delta: number | null): string {
    if (delta == null)  return '';
    if (delta >= 0)     return 'chip-positive';
    if (delta >= -5)    return 'chip-warn';
    return 'chip-negative';
  }

  rankChip(delta: number | null): string {
    if (delta == null) return '–';
    const sign = delta > 0 ? '+' : '';
    return `${sign}${delta} ranks`;
  }

  rankChipClass(delta: number | null): string {
    if (delta == null) return '';
    if (delta <= 0)    return 'chip-positive';
    if (delta <= 20)   return 'chip-warn';
    return 'chip-negative';
  }

  readonly healthCols = ['status', 'symbol', 'score', 'delta', 'trend', 'anomaly', 'momentum'];
}
