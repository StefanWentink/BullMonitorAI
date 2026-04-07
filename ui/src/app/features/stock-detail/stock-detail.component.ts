import { Component, inject, signal, OnInit, DestroyRef, input } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { DecimalPipe, PercentPipe, SlicePipe } from '@angular/common';

import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressBarModule } from '@angular/material/progress-bar';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { StockDetail } from '../../core/models/stock-detail.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { DetailRowComponent } from '../../shared/components/detail-row/detail-row.component';
import {
  SCORE_META, SCORE_COLUMNS, ScoreKey, ScoreMeta, ComponentMeta, adviceClass, scoreClass
} from '../../shared/score-meta';

@Component({
  selector: 'bm-stock-detail',
  standalone: true,
  imports: [
    RouterLink, DecimalPipe, PercentPipe, SlicePipe,
    MatCardModule, MatButtonModule, MatIconModule, MatTooltipModule,
    MatProgressSpinnerModule, MatExpansionModule, MatDividerModule,
    MatChipsModule, MatProgressBarModule,
    ScoreBadgeComponent, DetailRowComponent,
  ],
  templateUrl: './stock-detail.component.html',
  styleUrl: './stock-detail.component.scss',
})
export class StockDetailComponent implements OnInit {
  /** Bound from route :symbol via withComponentInputBinding() */
  readonly symbol = input.required<string>();

  private readonly svc        = inject(StockAnalysisService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly error   = signal<string | null>(null);
  readonly stock   = signal<StockDetail | null>(null);

  readonly scoreMeta  = SCORE_META;
  readonly scoreKeys  = SCORE_COLUMNS;
  readonly adviceClass = adviceClass;
  readonly scoreClass  = scoreClass;

  ngOnInit(): void {
    this.svc.getStockDetail(this.symbol())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.stock.set(data); this.loading.set(false); },
        error: ()  => { this.error.set('Could not load stock detail.'); this.loading.set(false); },
      });
  }

  /** Retrieve a score value from StockScores by key. */
  scoreOf(key: ScoreKey): number | null {
    const val = (this.stock()?.scores as any)?.[key];
    if (val == null) return null;
    if (typeof val === 'object' && 'score' in val) return val.score;
    return typeof val === 'number' ? val : null;
  }

  /** Retrieve a raw value from the appropriate provider snapshot by ComponentMeta. */
  rawValueOf(comp: ComponentMeta): unknown {
    const s = this.stock();
    if (!s || !comp.sourceKey) return null;
    const snap: any =
      comp.sourceProvider === 'zacks'    ? s.latestZacks    :
      comp.sourceProvider === 'tipranks' ? s.latestTipRanks :
      comp.sourceProvider === 'fmp'      ? s.latestFmp      :
      comp.sourceProvider === 'yahoo'    ? s.latestYahoo    : null;
    return snap?.[comp.sourceKey] ?? null;
  }

  metaFor(key: ScoreKey): ScoreMeta | undefined {
    return this.scoreMeta[key];
  }
}
