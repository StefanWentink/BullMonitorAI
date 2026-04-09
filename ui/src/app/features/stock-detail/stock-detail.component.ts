import { Component, inject, signal, computed, OnInit, DestroyRef, input } from '@angular/core';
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
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { IndustryOption, SectorOption, StockDetail, StockPricePoint } from '../../core/models/stock-detail.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { DetailRowComponent } from '../../shared/components/detail-row/detail-row.component';
import { PriceChartComponent, ScoreBarItem } from '../../shared/components/price-chart/price-chart.component';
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
    ScoreBadgeComponent, DetailRowComponent, PriceChartComponent,
    MatFormFieldModule, MatSelectModule,
  ],
  templateUrl: './stock-detail.component.html',
  styleUrl: './stock-detail.component.scss',
})
export class StockDetailComponent implements OnInit {
  /** Bound from route :symbol via withComponentInputBinding() */
  readonly symbol = input.required<string>();

  private readonly svc        = inject(StockAnalysisService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading      = signal(true);
  readonly error        = signal<string | null>(null);
  readonly stock        = signal<StockDetail | null>(null);
  readonly priceHistory = signal<StockPricePoint[]>([]);
  readonly priceLoading = signal(false);
  readonly selectedDays = signal(90);
  readonly showScores   = signal(false);

  readonly scoreBarItems = computed<ScoreBarItem[]>(() => {
    const s = this.stock();
    if (!s) return [];
    const sc = s.scores;
    return [
      { label: 'Overall',     value: sc.overallScore?.score            ?? null },
      { label: 'Conviction',  value: sc.analystConvictionScore?.score  ?? null },
      { label: 'Momentum',    value: sc.momentumScore?.score           ?? null },
      { label: 'Fundamental', value: sc.fundamentalScore?.score        ?? null },
      { label: 'Growth',      value: sc.growthScore?.score             ?? null },
      { label: 'Sentiment',   value: sc.sentimentScore?.score          ?? null },
      { label: 'AI Insight',  value: sc.aiInsightScore?.score          ?? null },
      { label: 'Income',      value: sc.incomeScore?.score             ?? null },
    ];
  });

  readonly sectors            = signal<SectorOption[]>([]);
  readonly industries         = signal<IndustryOption[]>([]);
  readonly selectedSectorId  = signal<number | null>(null);
  readonly selectedIndustryId = signal<number | null>(null);
  readonly savingIndustry   = signal(false);

  readonly needsIndustryEdit = computed(() => {
    const s = this.stock();
    return s !== null && (s.sector === 'Unknown' || s.industry === 'Unknown');
  });

  readonly showSectorDropdown = computed(() => this.stock()?.sector === 'Unknown');

  readonly scoreMeta  = SCORE_META;
  readonly scoreKeys  = SCORE_COLUMNS;
  readonly adviceClass = adviceClass;
  readonly scoreClass  = scoreClass;

  readonly dayOptions = [30, 90, 180, 365] as const;

  ngOnInit(): void {
    this.svc.getStockDetail(this.symbol())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => {
          this.stock.set(data);
          this.loading.set(false);
          if (data.sector === 'Unknown' || data.industry === 'Unknown') {
            this.svc.getSectors()
              .pipe(takeUntilDestroyed(this.destroyRef))
              .subscribe({
                next: secs => {
                  this.sectors.set(secs);
                  if (data.sector !== 'Unknown') {
                    const match = secs.find(s => s.name === data.sector);
                    if (match) {
                      this.selectedSectorId.set(match.id);
                      this.svc.getIndustries(match.id)
                        .pipe(takeUntilDestroyed(this.destroyRef))
                        .subscribe({ next: inds => this.industries.set(inds) });
                    }
                  }
                },
              });
          }
        },
        error: () => { this.error.set('Could not load stock detail.'); this.loading.set(false); },
      });
    this.loadPriceHistory(90);
  }

  onSectorChange(sectorId: number): void {
    this.selectedSectorId.set(sectorId);
    this.selectedIndustryId.set(null);
    this.industries.set([]);
    this.svc.getIndustries(sectorId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: inds => this.industries.set(inds) });
  }

  saveIndustry(): void {
    const industryId = this.selectedIndustryId();
    if (!industryId) return;
    this.savingIndustry.set(true);
    this.svc.updateIndustry(this.symbol(), industryId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.svc.getStockDetail(this.symbol())
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({
              next: data => {
                this.stock.set(data);
                this.savingIndustry.set(false);
                this.sectors.set([]);
                this.industries.set([]);
                this.selectedSectorId.set(null);
                this.selectedIndustryId.set(null);
              },
              error: () => this.savingIndustry.set(false),
            });
        },
        error: () => this.savingIndustry.set(false),
      });
  }

  loadPriceHistory(days: number): void {
    this.selectedDays.set(days);
    this.priceLoading.set(true);
    this.svc.getPriceHistory(this.symbol(), days)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.priceHistory.set(data); this.priceLoading.set(false); },
        error: ()  => { this.priceHistory.set([]); this.priceLoading.set(false); },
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
