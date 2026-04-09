import {
  Component, inject, signal, OnInit, DestroyRef, ViewChild, AfterViewInit, OnDestroy
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';

import { MatTableModule, MatTableDataSource } from '@angular/material/table';
import { MatSortModule, MatSort } from '@angular/material/sort';
import { MatPaginatorModule, MatPaginator, PageEvent } from '@angular/material/paginator';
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

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { StockSummary } from '../../core/models/stock-summary.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { SCORE_META, adviceClass } from '../../shared/score-meta';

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
export class StockListComponent implements OnInit, AfterViewInit, OnDestroy {
  private readonly svc           = inject(StockAnalysisService);
  private readonly portfolioSvc  = inject(PortfolioService);
  private readonly router        = inject(Router);
  private readonly destroyRef    = inject(DestroyRef);
  private readonly filterChange$ = new Subject<void>();

  @ViewChild(MatSort) sort!: MatSort;
  @ViewChild(MatPaginator) paginator!: MatPaginator;

  readonly loading      = signal(true);
  readonly error        = signal<string | null>(null);
  readonly totalItems   = signal(0);
  readonly dataSource   = new MatTableDataSource<StockSummary>([]);
  readonly ownedSymbols = signal<Set<string>>(new Set());

  // ── Server-side paging state ──
  currentPage     = 1;
  currentPageSize = 50;

  // ── Filter state (applied client-side on the current page) ──
  searchText = '';
  minOverall = 0;

  // ── Sector filter state ──
  readonly selectedSectors = signal<Set<string>>(new Set());
  readonly sectors         = signal<string[]>([]);

  // ── Column visibility ──
  readonly columns: ColumnDef[] = [
    { key: 'owned',                label: '',         tooltip: 'You own this stock', visible: true, isScore: false },
    { key: 'symbol',               label: 'Symbol',   tooltip: 'Stock ticker symbol', visible: true, isScore: false },
    { key: 'name',                 label: 'Name',     tooltip: 'Company name', visible: true, isScore: false },
    { key: 'sector',               label: 'Sector',   tooltip: 'GICS sector', visible: true, isScore: false },
    { key: 'exchange',             label: 'Exch.',    tooltip: 'Stock exchange', visible: false, isScore: false },
    { key: 'currentPrice',         label: 'Price',    tooltip: 'Most recent closing price', visible: true, isScore: false },
    { key: 'zacksRank',            label: 'Zacks',    tooltip: 'Zacks Rank 1–5 (1=Strong Buy)', visible: true, isScore: false },
    { key: 'smartScore',           label: 'Smart',    tooltip: 'TipRanks SmartScore 1–10', visible: true, isScore: false },
    { key: 'analystPriceTarget',   label: 'Target',   tooltip: 'Analyst consensus price target', visible: true, isScore: false },
    { key: 'analystUpsidePercent', label: 'Upside%',  tooltip: 'Target upside vs current price', visible: true, isScore: false },
    { key: 'overallScore',         label: 'Overall',  tooltip: SCORE_META['overallScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'analystConvictionScore', label: 'Conv.',  tooltip: SCORE_META['analystConvictionScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'momentumScore',        label: 'Mom.',     tooltip: SCORE_META['momentumScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'fundamentalScore',     label: 'Fund.',    tooltip: SCORE_META['fundamentalScore']?.tooltip ?? '', visible: true, isScore: true },
    { key: 'growthScore',          label: 'Growth',   tooltip: SCORE_META['growthScore']?.tooltip ?? '', visible: true, isScore: true },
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
    this.filterChange$
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.paginator) this.paginator.pageIndex = 0;
        this.loadPage(1);
      });

    this.loadPage(1);
    this.loadOwnedSymbols();
  }

  ngAfterViewInit(): void {
    this.dataSource.sort = this.sort;
  }

  ngOnDestroy(): void {
    this.filterChange$.complete();
  }

  // ── Data loading ─────────────────────────────────────────────────────────

  loadPage(page: number): void {
    this.loading.set(true);
    this.currentPage = page;
    this.svc.getRankedStocks(page, this.currentPageSize)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: paged => {
          this.dataSource.data = paged.items;
          this.totalItems.set(paged.total);
          const existing = new Set(this.sectors());
          paged.items.forEach(d => existing.add(d.sector));
          this.sectors.set([...existing].sort());
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Failed to load stock data. Is the API running?');
          this.loading.set(false);
        },
      });
  }

  private loadOwnedSymbols(): void {
    this.portfolioSvc.getSummary()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: summary => {
          const owned = new Set(
            summary.positions.filter(p => p.netShares > 0).map(p => p.symbol)
          );
          this.ownedSymbols.set(owned);
        },
        error: () => { /* empty portfolio — ignore */ },
      });
  }

  // ── Paginator event ──────────────────────────────────────────────────────

  onPage(e: PageEvent): void {
    this.currentPageSize = e.pageSize;
    this.loadPage(e.pageIndex + 1);
  }

  // ── Filters ──────────────────────────────────────────────────────────────

  onFilterChange(): void {
    this.filterChange$.next();
  }

  toggleSector(sector: string): void {
    const s = new Set(this.selectedSectors());
    s.has(sector) ? s.delete(sector) : s.add(sector);
    this.selectedSectors.set(s);
  }

  isSectorSelected(sector: string): boolean {
    return this.selectedSectors().has(sector);
  }

  isOwned(symbol: string): boolean {
    return this.ownedSymbols().has(symbol);
  }

  // ── Helpers ───────────────────────────────────────────────────────────────

  scoreOf(row: StockSummary, key: string): number | null {
    const val = (row.scores as unknown as Record<string, unknown>)[key];
    if (val == null) return null;
    if (typeof val === 'object' && 'score' in (val as object))
      return (val as { score: number | null }).score;
    return typeof val === 'number' ? val : null;
  }

  navigate(row: StockSummary): void {
    this.router.navigate(['/stocks', row.symbol]);
  }
}
