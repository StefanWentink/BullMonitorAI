import {
  Component, inject, signal, OnInit, DestroyRef, ViewChild, AfterViewInit, OnDestroy
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { Subject, debounceTime } from 'rxjs';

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
import { ScoreContributionBreakdown } from '../../core/models/score-contribution.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { ScoreContributionBadgeComponent } from '../../shared/components/score-contribution-badge/score-contribution-badge.component';
import { ScoreContributionDetailsComponent } from '../../shared/components/score-contribution-details/score-contribution-details.component';
import { SCORE_META, adviceClass } from '../../shared/score-meta';

type ProfileFilter = 'all' | 'foundation' | 'opportunity';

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
    ScoreContributionBadgeComponent,
    ScoreContributionDetailsComponent,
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

  // \u2500\u2500 Score contribution details \u2500\u2500
  readonly expandedContributionSymbol = signal<string | null>(null);
  readonly selectedContributionBreakdown = signal<ScoreContributionBreakdown | null>(null);

  private allItems: StockSummary[] = [];

  // ── Filter state ──
  searchText = '';
  minOverall = 0;
  readonly profileFilter   = signal<ProfileFilter>('all');
  readonly selectedSectors = signal<Set<string>>(new Set());
  readonly sectors         = signal<string[]>([]);
  readonly profileCounts   = signal<Record<ProfileFilter, number>>({ all: 0, foundation: 0, opportunity: 0 });

  private static readonly PROFILE_THRESHOLD = 55;

  // ── Column visibility ──
  readonly columns: ColumnDef[] = [
    { key: 'owned',                  label: '',              tooltip: 'You own this stock',                       visible: true,  isScore: false },
    { key: 'symbol',                 label: 'Symbol',        tooltip: 'Stock ticker symbol',                      visible: true,  isScore: false },
    { key: 'name',                   label: 'Name',          tooltip: 'Company name',                             visible: true,  isScore: false },
    { key: 'sector',                 label: 'Sector',        tooltip: 'GICS sector',                              visible: true,  isScore: false },
    { key: 'exchange',               label: 'Exch.',         tooltip: 'Stock exchange',                           visible: false, isScore: false },
    { key: 'currentPrice',           label: 'Price',         tooltip: 'Most recent closing price',                visible: true,  isScore: false },
    { key: 'zacksRank',              label: 'Zacks',         tooltip: 'Zacks Rank 1–5 (1=Strong Buy)',            visible: true,  isScore: false },
    { key: 'smartScore',             label: 'Smart',         tooltip: 'TipRanks SmartScore 1–10',                 visible: true,  isScore: false },
    { key: 'analystPriceTarget',     label: 'Target',        tooltip: 'Analyst consensus price target',           visible: true,  isScore: false },
    { key: 'analystUpsidePercent',   label: 'Upside%',       tooltip: 'Target upside vs current price',           visible: true,  isScore: false },
    { key: 'overallScore',           label: 'Overall',       tooltip: SCORE_META['overallScore']?.tooltip ?? '',       visible: true,  isScore: true  },
    { key: 'foundationScore',        label: 'Foundation',    tooltip: SCORE_META['foundationScore']?.tooltip ?? '',    visible: true,  isScore: true  },
    { key: 'opportunityScore',       label: 'Opportunity',   tooltip: SCORE_META['opportunityScore']?.tooltip ?? '',   visible: true,  isScore: true  },
    { key: 'analystConvictionScore', label: 'Conv.',         tooltip: SCORE_META['analystConvictionScore']?.tooltip ?? '', visible: false, isScore: true },
    { key: 'momentumScore',          label: 'Mom.',          tooltip: SCORE_META['momentumScore']?.tooltip ?? '',  visible: false, isScore: true  },
    { key: 'fundamentalScore',       label: 'Fund.',         tooltip: SCORE_META['fundamentalScore']?.tooltip ?? '', visible: false, isScore: true },
    { key: 'growthScore',            label: 'Growth',        tooltip: SCORE_META['growthScore']?.tooltip ?? '',   visible: false, isScore: true  },
    { key: 'sentimentScore',         label: 'Sent.',         tooltip: SCORE_META['sentimentScore']?.tooltip ?? '', visible: false, isScore: true  },
    { key: 'aiInsightScore',         label: 'AI',            tooltip: SCORE_META['aiInsightScore']?.tooltip ?? '', visible: false, isScore: true  },
    { key: 'incomeScore',            label: 'Income',        tooltip: SCORE_META['incomeScore']?.tooltip ?? '',   visible: false, isScore: true  },
    { key: 'buyAdvice',              label: 'Advice',        tooltip: 'Buy advice derived from OverallScore',     visible: true,  isScore: false },
    { key: 'scoreTrend',             label: 'Trend',         tooltip: '7d / 28d score velocity (pts)',             visible: true,  isScore: false },
  ];

  get displayedColumns(): string[] {
    return this.columns.filter(c => c.visible).map(c => c.key);
  }

  readonly adviceClass = adviceClass;

  ngOnInit(): void {
    this.filterChange$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.applyFilters());

    this.loadAll();
    this.loadOwnedSymbols();
  }

  ngAfterViewInit(): void {
    // Score columns are nested under row.scores — override the default accessor.
    this.dataSource.sortingDataAccessor = (row, id) => {
      const scoreVal = (row.scores as unknown as Record<string, unknown>)[id];
      if (scoreVal !== undefined) return typeof scoreVal === 'number' ? scoreVal : -1;
      const val = (row as unknown as Record<string, unknown>)[id];
      return typeof val === 'number' ? val : typeof val === 'string' ? val : '';
    };
    this.dataSource.sort      = this.sort;
    this.dataSource.paginator = this.paginator;
  }

  ngOnDestroy(): void {
    this.filterChange$.complete();
  }

  // ── Data loading ─────────────────────────────────────────────────────────

  private loadAll(): void {
    this.loading.set(true);
    // Fetch top 500 in a single request; all subsequent filtering is client-side.
    this.svc.getRankedStocks(1, 500)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: paged => {
          this.allItems = paged.items;
          const sectorSet = new Set(paged.items.map(d => d.sector));
          this.sectors.set([...sectorSet].sort());
          this.updateProfileCounts();
          this.applyFilters();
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

  // ── Client-side filtering ─────────────────────────────────────────────────

  private applyFilters(): void {
    const text      = this.searchText.toLowerCase();
    const minScore  = this.minOverall;
    const sectors   = this.selectedSectors();
    const profile   = this.profileFilter();
    const threshold = StockListComponent.PROFILE_THRESHOLD;

    const filtered = this.allItems.filter(row => {
      if (text && !row.symbol.toLowerCase().includes(text) && !row.name.toLowerCase().includes(text))
        return false;
      if (minScore > 0 && (row.scores.overallScore ?? -1) < minScore)
        return false;
      if (sectors.size > 0 && !sectors.has(row.sector))
        return false;
      if (profile === 'foundation'  && (row.scores.foundationScore  ?? 0) < threshold) return false;
      if (profile === 'opportunity' && (row.scores.opportunityScore ?? 0) < threshold) return false;
      return true;
    });

    // When a profile is active, sort by that profile's score so the best matches surface first.
    const sorted = this.sortByProfile(filtered, profile);
    this.dataSource.data = sorted;
    this.totalItems.set(sorted.length);
    if (this.paginator) this.paginator.firstPage();
  }

  private sortByProfile(items: StockSummary[], profile: ProfileFilter): StockSummary[] {
    if (profile === 'all') return items;
    const key: keyof typeof items[0]['scores'] =
      profile === 'foundation'  ? 'foundationScore' :
                                  'opportunityScore';
    return [...items].sort((a, b) => ((b.scores[key] as number | null) ?? -1) - ((a.scores[key] as number | null) ?? -1));
  }

  private updateProfileCounts(): void {
    const t = StockListComponent.PROFILE_THRESHOLD;
    this.profileCounts.set({
      all:        this.allItems.length,
      foundation:  this.allItems.filter(r => (r.scores.foundationScore  ?? 0) >= t).length,
      opportunity: this.allItems.filter(r => (r.scores.opportunityScore ?? 0) >= t).length,
    });
  }

  // ── Paginator event ──────────────────────────────────────────────────────

  onPage(_e: PageEvent): void { /* handled by MatTableDataSource.paginator */ }

  // ── Filters ──────────────────────────────────────────────────────────────

  onFilterChange(): void {
    this.filterChange$.next();
  }

  setProfileFilter(f: ProfileFilter): void {
    this.profileFilter.set(f);
    this.applyFilters();
  }

  toggleSector(sector: string): void {
    const s = new Set(this.selectedSectors());
    s.has(sector) ? s.delete(sector) : s.add(sector);
    this.selectedSectors.set(s);
    this.applyFilters();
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
    return typeof val === 'number' ? val : null;
  }

  navigate(row: StockSummary): void {
    this.router.navigate(['/stocks', row.symbol]);
  }

  /**
   * Handle badge click to expand contributor details.
   * Only one row can show details at a time.
   */
  onContributionBadgeClicked(row: StockSummary, breakdown: ScoreContributionBreakdown): void {
    const symbol = row.symbol;

    // Toggle: if already expanded, close it; otherwise open this one
    if (this.expandedContributionSymbol() === symbol) {
      this.expandedContributionSymbol.set(null);
      this.selectedContributionBreakdown.set(null);
    } else {
      this.expandedContributionSymbol.set(symbol);
      this.selectedContributionBreakdown.set(breakdown);
    }
  }

  trendLabel(v7d: number | null, v28d: number | null): string {
    const parts: string[] = [];
    if (v7d  != null) parts.push(`7d: ${v7d  >= 0 ? '+' : ''}${v7d.toFixed(1)}`);
    if (v28d != null) parts.push(`28d: ${v28d >= 0 ? '+' : ''}${v28d.toFixed(1)}`);
    return parts.join('  ');
  }

  trendClass(v: number | null): string {
    if (v == null) return '';
    if (v > 2)  return 'trend-up';
    if (v < -2) return 'trend-down';
    return 'trend-flat';
  }
}
