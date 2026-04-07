import {
  Component, inject, signal, computed, OnInit, DestroyRef
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { DecimalPipe, PercentPipe } from '@angular/common';

import { MatTableModule, MatTableDataSource } from '@angular/material/table';
import { MatSortModule, MatSort, Sort } from '@angular/material/sort';
import { MatPaginatorModule, MatPaginator } from '@angular/material/paginator';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSliderModule } from '@angular/material/slider';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatChipsModule } from '@angular/material/chips';
import { MatCardModule } from '@angular/material/card';
import { ViewChild, AfterViewInit } from '@angular/core';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { StockSummary } from '../../core/models/stock-summary.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { SCORE_META, SCORE_COLUMNS, ScoreKey, adviceClass } from '../../shared/score-meta';

interface ColumnDef {
  key: string;
  label: string;
  tooltip: string;
  visible: boolean;
  isScore: boolean;
}

@Component({
  selector: 'bm-stock-list',
  standalone: true,
  imports: [
    FormsModule, DecimalPipe, PercentPipe,
    MatTableModule, MatSortModule, MatPaginatorModule,
    MatInputModule, MatFormFieldModule, MatSliderModule,
    MatCheckboxModule, MatButtonModule, MatIconModule,
    MatMenuModule, MatTooltipModule, MatProgressSpinnerModule,
    MatChipsModule, MatCardModule,
    ScoreBadgeComponent,
  ],
  templateUrl: './stock-list.component.html',
  styleUrl: './stock-list.component.scss',
})
export class StockListComponent implements OnInit, AfterViewInit {
  private readonly svc    = inject(StockAnalysisService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  @ViewChild(MatSort)      sort!: MatSort;
  @ViewChild(MatPaginator) paginator!: MatPaginator;

  readonly loading  = signal(true);
  readonly error    = signal<string | null>(null);
  readonly dataSource = new MatTableDataSource<StockSummary>([]);

  // ── Filter state ──
  searchText = '';
  minOverall = 0;
  readonly selectedSectors = signal<Set<string>>(new Set());
  readonly sectors       = signal<string[]>([]);

  // ── Column visibility ──
  readonly columns: ColumnDef[] = [
    { key: 'symbol',               label: 'Symbol',   tooltip: 'Stock ticker symbol', visible: true,  isScore: false },
    { key: 'name',                 label: 'Name',     tooltip: 'Company name', visible: true, isScore: false },
    { key: 'sector',               label: 'Sector',   tooltip: 'GICS sector', visible: true,  isScore: false },
    { key: 'exchange',             label: 'Exch.',    tooltip: 'Stock exchange', visible: false, isScore: false },
    { key: 'currentPrice',         label: 'Price',    tooltip: 'Most recent closing price', visible: true, isScore: false },
    { key: 'zacksRank',            label: 'Zacks',    tooltip: 'Zacks Rank 1–5 (1=Strong Buy)', visible: true, isScore: false },
    { key: 'smartScore',           label: 'Smart',    tooltip: 'TipRanks SmartScore 1–10', visible: true, isScore: false },
    { key: 'analystPriceTarget',   label: 'Target',   tooltip: 'Analyst consensus price target', visible: true, isScore: false },
    { key: 'analystUpsidePercent', label: 'Upside%',  tooltip: 'Target upside vs current price', visible: true, isScore: false },
    { key: 'overallScore',         label: 'Overall',  tooltip: SCORE_META['overallScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'analystConvictionScore', label: 'Conv.',  tooltip: SCORE_META['analystConvictionScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'momentumScore',        label: 'Mom.',     tooltip: SCORE_META['momentumScore']?.tooltip ?? '', visible: true,  isScore: true },
    { key: 'fundamentalScore',     label: 'Fund.',    tooltip: SCORE_META['fundamentalScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'growthScore',          label: 'Growth',   tooltip: SCORE_META['growthScore']?.tooltip ?? '', visible: true,  isScore: true },
    { key: 'sentimentScore',       label: 'Sent.',    tooltip: SCORE_META['sentimentScore']?.tooltip ?? '', visible: false, isScore: true },
    { key: 'aiInsightScore',       label: 'AI',       tooltip: SCORE_META['aiInsightScore']?.tooltip ?? '', visible: false, isScore: true },
    { key: 'incomeScore',          label: 'Income',   tooltip: SCORE_META['incomeScore']?.tooltip ?? '', visible: false, isScore: true },
    { key: 'buyAdvice',            label: 'Advice',   tooltip: 'Buy advice derived from OverallScore', visible: true, isScore: false },
  ];

  get displayedColumns(): string[] {
    return this.columns.filter(c => c.visible).map(c => c.key);
  }

  readonly adviceClass = adviceClass;

  ngOnInit(): void {
    this.svc.getRankedStocks()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => {
          this.dataSource.data = data;
          this.sectors.set([...new Set(data.map(d => d.sector))].sort());
          this.loading.set(false);
          this.applyFilter();
        },
        error: err => {
          this.error.set('Failed to load stock data. Is the API running?');
          this.loading.set(false);
        },
      });

    this.dataSource.filterPredicate = (row, _) => this.matchesFilter(row);
  }

  ngAfterViewInit(): void {
    this.dataSource.sort      = this.sort;
    this.dataSource.paginator = this.paginator;
  }

  applyFilter(): void {
    // Trigger filterPredicate by updating the filter string (value is ignored, predicate has full access).
    this.dataSource.filter = Date.now().toString();
  }

  private matchesFilter(row: StockSummary): boolean {
    const text = this.searchText.toLowerCase();
    if (text && !row.symbol.toLowerCase().includes(text) && !row.name.toLowerCase().includes(text)) {
      return false;
    }
    if ((row.scores.overallScore?.score ?? 0) < this.minOverall) return false;
    const sectors = this.selectedSectors();
    if (sectors.size > 0 && !sectors.has(row.sector)) return false;
    return true;
  }

  toggleSector(sector: string): void {
    const s = new Set(this.selectedSectors());
    s.has(sector) ? s.delete(sector) : s.add(sector);
    this.selectedSectors.set(s);
    this.applyFilter();
  }

  isSectorSelected(sector: string): boolean {
    return this.selectedSectors().has(sector);
  }

  scoreOf(row: StockSummary, key: string): number | null {
    const val = (row.scores as any)[key];
    if (val == null) return null;
    if (typeof val === 'object' && 'score' in val) return val.score;
    return typeof val === 'number' ? val : null;
  }

  navigate(row: StockSummary): void {
    this.router.navigate(['/stocks', row.symbol]);
  }
}
