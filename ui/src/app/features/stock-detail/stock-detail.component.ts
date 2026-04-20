import { Component, inject, signal, computed, OnInit, DestroyRef, input } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { DecimalPipe, PercentPipe, DatePipe } from '@angular/common';

import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatDialog } from '@angular/material/dialog';
import { MatTableModule } from '@angular/material/table';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { ExchangeRateService } from '../../core/services/exchange-rate.service';
import { IndustryOption, SectorOption, StockDetail, StockPricePoint, ScoreHistoryPoint, ConsensusHistoryPoint, InsiderTransactionPoint, SellAnalysis, ScoreDimension } from '../../core/models/stock-detail.model';
import { StockPortfolio } from '../../core/models/portfolio.model';
import { DetailRowComponent } from '../../shared/components/detail-row/detail-row.component';
import { PriceChartComponent, ScoreBarItem, PtSeriesPoint } from '../../shared/components/price-chart/price-chart.component';
import { ScoreRadarComponent } from '../../shared/components/score-radar/score-radar.component';
import { DimensionBarsComponent } from '../../shared/components/dimension-bars/dimension-bars.component';
import { StockInsightsComponent } from '../../shared/components/stock-insights/stock-insights.component';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import {
  SCORE_META, SCORE_COLUMNS, ScoreKey, ScoreMeta, ComponentMeta, adviceClass, scoreClass
} from '../../shared/score-meta';
import {
  TransactionDialogComponent,
  TransactionDialogData,
} from '../../shared/components/transaction-dialog/transaction-dialog.component';
import { EpsChartComponent } from '../../shared/components/eps-chart/eps-chart.component';
import { ScoreHistoryChartComponent } from '../../shared/components/score-history-chart/score-history-chart.component';
import { AnalystConsensusChartComponent } from '../../shared/components/analyst-consensus-chart/analyst-consensus-chart.component';
import { InsiderTransactionChartComponent } from '../../shared/components/insider-transaction-chart/insider-transaction-chart.component';
import { AnalystPtChartComponent } from '../../shared/components/analyst-pt-chart/analyst-pt-chart.component';
import { AnalystRating } from '../../core/models/stock-detail.model';

/**
 * Quality-time weight for an analyst rating.
 * Higher success rate and higher avg return increase the weight;
 * older ratings decay exponentially with a 6-month halflife.
 */
function analystWeight(r: AnalystRating, today: Date): number {
  const sr = r.analystSuccessRate ?? 0.5;
  const ret = r.analystAvgReturn ?? 0;
  const monthsOld = (today.getTime() - new Date(r.ratingDate).getTime()) / (1000 * 60 * 60 * 24 * 30.44);
  return Math.pow(sr, 1.5) * (1 + Math.max(ret, 0)) * Math.exp(-monthsOld / 6);
}

@Component({
  selector: 'bm-stock-detail',
  standalone: true,
  imports: [
    RouterLink, DecimalPipe, PercentPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule, MatTooltipModule,
    MatProgressSpinnerModule, MatDividerModule,
    MatChipsModule, MatProgressBarModule, MatTableModule,
    DetailRowComponent, PriceChartComponent,
    ScoreRadarComponent, DimensionBarsComponent, StockInsightsComponent,
    ScoreBadgeComponent,
    MatFormFieldModule, MatSelectModule,
    EpsChartComponent,
    ScoreHistoryChartComponent,
    AnalystConsensusChartComponent,
    InsiderTransactionChartComponent,
    AnalystPtChartComponent,
  ],
  templateUrl: './stock-detail.component.html',
  styleUrl: './stock-detail.component.scss',
})
export class StockDetailComponent implements OnInit {
  /** Bound from route :symbol via withComponentInputBinding() */
  readonly symbol = input.required<string>();

  private readonly svc          = inject(StockAnalysisService);
  private readonly portfolioSvc = inject(PortfolioService);
  private readonly rateSvc      = inject(ExchangeRateService);
  private readonly dialog       = inject(MatDialog);
  private readonly destroyRef   = inject(DestroyRef);

  readonly loading      = signal(true);
  readonly error        = signal<string | null>(null);
  readonly stock        = signal<StockDetail | null>(null);
  readonly priceHistory = signal<StockPricePoint[]>([]);
  readonly priceLoading = signal(false);
  readonly selectedDays = signal(90);
  // ── Portfolio ──────────────────────────────────────────────────────────────
  readonly portfolio       = signal<StockPortfolio | null>(null);
  readonly portfolioLoading = signal(false);
  readonly usdEurRate      = signal<number | null>(null);

  readonly netShares  = computed(() => this.portfolio()?.position.netShares ?? 0);
  readonly isOwned    = computed(() => this.netShares() > 0);
  readonly txColumns  = ['date', 'side', 'qty', 'price', 'total', 'rate', 'note', 'delete'];

  /** Current value of holding in EUR — taken from backend when available, falls back to client calculation. */
  readonly holdingEur = computed(() => {
    const p = this.portfolio()?.position;
    if (!p) return null;
    if (p.currentValueEur != null) return p.currentValueEur;
    const rate = this.usdEurRate();
    if (!p.currentValueUsd || !rate) return null;
    return p.currentValueUsd * rate;
  });

  /** Unrealized P&L in EUR. */
  readonly pnlEur = computed(() => {
    const p = this.portfolio()?.position;
    if (!p) return null;
    return p.gainEur ?? null;
  });

  /** FX contribution in EUR (how much of the gain comes from EUR/USD movement). */
  readonly fxContributionEur = computed(() => this.portfolio()?.position.fxContributionEur ?? null);

  /** 7-day price trend for the owned position (in USD %). */
  readonly trend7dPct = computed(() => this.portfolio()?.position.trend7dPct ?? null);

  /** 30-day price trend for the owned position (in USD %). */
  readonly trend30dPct = computed(() => this.portfolio()?.position.trend30dPct ?? null);

  // ── Sell analysis ──────────────────────────────────────────────────────────
  readonly sellAnalysis = computed<SellAnalysis | null>(() => this.stock()?.sellAnalysis ?? null);
  readonly shouldSell   = computed(() => this.sellAnalysis()?.shouldConsiderSelling ?? false);
  readonly metSellConditions = computed(() => this.sellAnalysis()?.conditions.filter(c => c.isMet) ?? []);

  readonly scoreBarItems = computed<ScoreBarItem[]>(() => {
    const s = this.stock();
    if (!s) return [];
    const dim = (name: string) => s.scores.find(d => d.name === name)?.score ?? null;
    return [
      { label: 'Overall',     value: dim('Overall')           },
      { label: 'Conviction',  value: dim('AnalystConviction') },
      { label: 'Momentum',    value: dim('Momentum')          },
      { label: 'Fundamental', value: dim('Fundamental')       },
      { label: 'Growth',      value: dim('Growth')            },
      { label: 'Sentiment',   value: dim('Sentiment')         },
      { label: 'AI Insight',  value: dim('AiInsight')         },
      { label: 'Insider',     value: dim('InsiderActivity')   },
      { label: 'Income',      value: dim('Income')            },
    ];
  });

  readonly overallScore    = computed(() => this.stock()?.scores.find(d => d.name === 'Overall')?.score ?? null);
  readonly compounderScore = computed(() => this.stock()?.meta?.compounderScore ?? null);
  readonly catalystScore   = computed(() => this.stock()?.meta?.catalystScore   ?? null);
  readonly momentumProfileScore = computed(() => this.stock()?.meta?.momentumProfileScore ?? null);

  /** Dimensions excluding Overall, sorted by display order — fed to radar + bar components. */
  readonly scoreDimensions = computed(() =>
    (this.stock()?.scores ?? [])
      .filter(d => d.name !== 'Overall')
      .sort((a, b) => a.order - b.order)
  );
  readonly rsRating     = computed(() => this.stock()?.meta?.rsRating ?? null);
  readonly earningsHistory = computed(() => this.stock()?.earningsHistory ?? []);
  readonly isDiamond           = computed(() => this.stock()?.investmentProfile?.isDiamond ?? false);
  readonly isSqueezeSetup      = computed(() => this.stock()?.investmentProfile?.isSqueezeSetup ?? false);
  readonly isOnRegShoThreshold = computed(() => this.stock()?.investmentProfile?.isOnRegShoThreshold ?? false);
  readonly isAccelerating  = computed(() => this.stock()?.meta?.isAccelerating ?? false);
  readonly scoreVelocity   = computed(() => this.stock()?.meta?.scoreVelocity ?? null);
  readonly isLongTermBuy      = computed(() => this.stock()?.investmentProfile?.isLongTermBuy ?? false);
  readonly isMediumTermBuy    = computed(() => this.stock()?.investmentProfile?.isMediumTermBuy ?? false);
  readonly hedgeFundAccumulating = computed(() => this.stock()?.investmentProfile?.hedgeFundAccumulating ?? false);

  // ── Per-dimension score shortcuts (used by qualifier card) ─────────────────
  readonly convictionScore  = computed(() => this.stock()?.scores.find(d => d.name === 'AnalystConviction')?.score ?? null);
  readonly momentumDimScore = computed(() => this.stock()?.scores.find(d => d.name === 'Momentum')?.score ?? null);
  readonly fundamentalScore = computed(() => this.stock()?.scores.find(d => d.name === 'Fundamental')?.score ?? null);

  // ── Chart data ──────────────────────────────────────────────────────────────
  readonly consensusHistory     = computed<ConsensusHistoryPoint[]>(() => this.stock()?.consensusHistory ?? []);
  readonly insiderTransactions  = computed<InsiderTransactionPoint[]>(() => this.stock()?.insiderTransactions ?? []);
  readonly analystRatings       = computed<AnalystRating[]>(() => this.stock()?.analystRatings ?? []);

  /**
   * Cumulative quality-weighted analyst PT for each trading day in priceHistory.
   * For each candle date we take all ratings on or before that date, weight them
   * by analystWeight (success rate × avg return × time decay), and return the
   * weighted average PT.  This replaces the old static PT (All) / PT (Best) lines.
   */
  readonly ptSeriesForPriceChart = computed<PtSeriesPoint[]>(() => {
    const today = new Date();
    const ratings = this.analystRatings()
      .filter(r => r.priceTarget != null && r.ratingDate)
      .sort((a, b) => a.ratingDate.localeCompare(b.ratingDate));
    if (ratings.length === 0) return [];

    return this.priceHistory()
      .map(p => {
        const available = ratings.filter(r => r.ratingDate <= p.date);
        if (available.length === 0) return null;
        const totalW = available.reduce((s, r) => s + analystWeight(r, today), 0);
        const pt = totalW > 0
          ? available.reduce((s, r) => s + r.priceTarget! * analystWeight(r, today), 0) / totalW
          : available.reduce((s, r) => s + r.priceTarget!, 0) / available.length;
        return { date: p.date, pt };
      })
      .filter((p): p is PtSeriesPoint => p !== null);
  });

  /** Simple (unweighted) average analyst PT for each trading day in priceHistory. */
  readonly simplePtSeriesForPriceChart = computed<PtSeriesPoint[]>(() => {
    const ratings = this.analystRatings()
      .filter(r => r.priceTarget != null && r.ratingDate)
      .sort((a, b) => a.ratingDate.localeCompare(b.ratingDate));
    if (ratings.length === 0) return [];
    return this.priceHistory()
      .map(p => {
        const available = ratings.filter(r => r.ratingDate <= p.date);
        if (available.length === 0) return null;
        const pt = available.reduce((s, r) => s + r.priceTarget!, 0) / available.length;
        return { date: p.date, pt };
      })
      .filter((p): p is PtSeriesPoint => p !== null);
  });
  readonly growthScore      = computed(() => this.stock()?.scores.find(d => d.name === 'Growth')?.score ?? null);
  readonly sentimentScore   = computed(() => this.stock()?.scores.find(d => d.name === 'Sentiment')?.score ?? null);
  readonly insiderScore     = computed(() => this.stock()?.scores.find(d => d.name === 'InsiderActivity')?.score ?? null);

  /** Total shares bought by insiders in the displayed transaction window (null when no share amounts available). */
  readonly insiderBuyVolume = computed<number | null>(() => {
    const txns = this.insiderTransactions();
    const total = txns
      .filter(t => t.transactionType.toLowerCase().includes('buy') && (t.sharesAmount ?? 0) > 0)
      .reduce((sum, t) => sum + (t.sharesAmount ?? 0), 0);
    return total > 0 ? total : null;
  });

  /** Total shares sold by insiders in the displayed transaction window (null when no share amounts available). */
  readonly insiderSellVolume = computed<number | null>(() => {
    const txns = this.insiderTransactions();
    const total = txns
      .filter(t => !t.transactionType.toLowerCase().includes('buy') && (t.sharesAmount ?? 0) > 0)
      .reduce((sum, t) => sum + (t.sharesAmount ?? 0), 0);
    return total > 0 ? total : null;
  });

  // ── Composite profile score velocity (used by flame section) ──────────────
  readonly compounderVelocity     = computed(() => this.stock()?.meta?.compounderVelocity ?? null);
  readonly catalystVelocity       = computed(() => this.stock()?.meta?.catalystVelocity ?? null);
  readonly momentumProfileVelocity = computed(() => this.stock()?.meta?.momentumProfileVelocity ?? null);

  readonly scoreHistory        = signal<ScoreHistoryPoint[]>([]);
  readonly scoreHistoryLoading = signal(false);

  // ── Collapsible panels ────────────────────────────────────────────────────
  private readonly _panels = signal<Record<string, boolean>>({
    diamond: false, squeeze: false, riser: false,
    strengths: false, position: false, score: true, providers: true,
  });

  togglePanel(key: string): void {
    this._panels.update(m => ({ ...m, [key]: !m[key] }));
  }

  isPanelOpen(key: string): boolean {
    return this._panels()[key] ?? true;
  }

  // ── Strengths & Warnings ─────────────────────────────────────────────────
  private readonly _allSignals = computed<{ type: 'strength' | 'warning'; text: string; detail?: string }[]>(() => {
    const s = this.stock();
    if (!s) return [];
    const items: { type: 'strength' | 'warning'; text: string; detail?: string }[] = [];
    const overall    = this.overallScore();
    const momentum   = this.momentumDimScore();
    const conviction = this.convictionScore();
    const fundamental = this.fundamentalScore();
    const growth     = this.growthScore();
    const insider    = this.insiderScore();
    const rs         = this.rsRating();
    const si         = s.meta.shortInterestPercent;
    const epsBeat    = s.meta.epsBeatStreak ?? 0;
    const upside     = s.meta.expectedUpsidePercentage ?? 0;

    if ((overall    ?? 0) >= 70)  items.push({ type: 'strength', text: `Strong overall composite (${overall?.toFixed(1)})` });
    if ((conviction ?? 0) >= 70)  items.push({ type: 'strength', text: `High analyst conviction (${conviction?.toFixed(1)})`, detail: 'Broad buy consensus with strong price target' });
    if ((fundamental ?? 0) >= 70) items.push({ type: 'strength', text: `Solid fundamentals (${fundamental?.toFixed(1)})`, detail: 'Favorable P/E, ROE and balance sheet metrics' });
    if ((growth     ?? 0) >= 65)  items.push({ type: 'strength', text: `Positive growth trajectory (${growth?.toFixed(1)})`, detail: 'Revenue and EPS growth on track' });
    if ((momentum   ?? 0) >= 70)  items.push({ type: 'strength', text: `Strong price momentum (${momentum?.toFixed(1)})`, detail: 'Technical trend and 12-month return above peers' });
    if (epsBeat >= 3)             items.push({ type: 'strength', text: `EPS beat streak: ${epsBeat} consecutive quarters`, detail: 'Consistent earnings delivery above analyst estimates' });
    if (upside >= 0.15)           items.push({ type: 'strength', text: `${(upside * 100).toFixed(1)}% expected upside to consensus target` });
    if ((rs ?? 0) >= 80)          items.push({ type: 'strength', text: `RS Rating ${rs?.toFixed(0)} — top-quintile price performer` });
    if ((insider ?? 0) >= 60)     items.push({ type: 'strength', text: `Net insider buying (score ${insider?.toFixed(1)})`, detail: 'Multiple insiders acquiring shares in the last 90 days' });
    if ((s.meta.revenueBeatStreak ?? 0) >= 2)
      items.push({ type: 'strength', text: `Revenue beat streak: ${s.meta.revenueBeatStreak} quarters` });

    for (const c of (s.sellAnalysis?.conditions ?? []).filter(c => c.isMet))
      items.push({ type: 'warning', text: c.description, detail: c.detail });
    if ((si ?? 0) >= 0.20)        items.push({ type: 'warning', text: `High short interest: ${((si ?? 0) * 100).toFixed(1)}% of float`, detail: 'Conviction score penalised; potential squeeze risk' });
    if ((overall ?? 100) < 40)    items.push({ type: 'warning', text: `Weak overall composite (${overall?.toFixed(1)})` });
    if ((conviction ?? 100) < 40) items.push({ type: 'warning', text: `Weak analyst conviction (${conviction?.toFixed(1)})` });
    if (upside < -0.05)           items.push({ type: 'warning', text: `Negative expected upside (${(upside * 100).toFixed(1)}%)`, detail: 'Consensus target is below current price' });

    return items;
  });

  readonly strengthPoints = computed(() => this._allSignals().filter(i => i.type === 'strength'));
  readonly warningPoints  = computed(() => this._allSignals().filter(i => i.type === 'warning'));

  // ── Paired dimension bars (sorted by sub-score count for balanced layout) ─
  readonly pairedDimensions = computed<[ScoreDimension, ScoreDimension | null][]>(() => {
    const dims = this.scoreDimensions();
    const sorted = [...dims].sort((a, b) => (b.subScores?.length ?? 0) - (a.subScores?.length ?? 0));
    const pairs: [ScoreDimension, ScoreDimension | null][] = [];
    for (let i = 0; i < sorted.length; i += 2)
      pairs.push([sorted[i], sorted[i + 1] ?? null]);
    return pairs;
  });

  // ── Flags ─────────────────────────────────────────────────────────────────

  /** Earnings chip text — null when no upcoming earnings within 14 days. */
  readonly earningsChip = computed(() => {
    const d = this.stock()?.meta?.daysUntilEarnings;
    if (d == null) return null;
    return d === 0 ? 'EPS Today' : `EPS in ${d}d`;
  });

  readonly earningsChipClass = computed(() => {
    const d = this.stock()?.meta?.daysUntilEarnings;
    if (d == null) return '';
    if (d <= 2) return 'danger';
    if (d <= 6) return 'warn';
    return 'info';
  });

  /** Short interest chip text — shown whenever data is available. */
  readonly shortInterestChip = computed(() => {
    const si = this.stock()?.meta?.shortInterestPercent;
    if (si == null) return null;
    return `${(si * 100).toFixed(1)}% short`;
  });

  readonly shortInterestChipClass = computed(() => {
    const si = this.stock()?.meta?.shortInterestPercent;
    if (si == null) return '';
    if (si >= 0.30) return 'danger';
    if (si >= 0.20) return 'warn';
    if (si >= 0.10) return 'caution';
    return 'ok';
  });

  readonly shortInterestTooltip = computed(() => {
    const si = this.stock()?.meta?.shortInterestPercent;
    const ratio = this.stock()?.latestTipRanks?.shortRatioDays;
    if (si == null) return '';
    const pct = (si * 100).toFixed(1);
    let tip = `${pct}% of float is sold short.`;
    if (ratio != null) tip += ` Short ratio: ${ratio.toFixed(1)} days to cover.`;
    if (si >= 0.30) tip += ' Very high — conviction score is hard-capped at 40. Elevated squeeze risk or strong bearish signal.';
    else if (si >= 0.20) tip += ' High — conviction score is penalised −15%.';
    else if (si >= 0.10) tip += ' Moderate — conviction score is penalised −5%.';
    else tip += ' Low short interest.';
    return tip;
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
          this.loadPortfolio();
          this.loadScoreHistory(data.stockId);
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
    this.loadRate();
  }

  // ── Portfolio ─────────────────────────────────────────────────────────────

  loadPortfolio(): void {
    const stockId = this.stock()?.stockId;
    if (stockId == null) return;
    this.portfolioLoading.set(true);
    this.portfolioSvc.getPositionById(stockId, this.usdEurRate() ?? undefined)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next:  p  => { this.portfolio.set(p); this.portfolioLoading.set(false); },
        error: () => { this.portfolio.set(null); this.portfolioLoading.set(false); },
      });
  }

  private loadRate(): void {
    this.rateSvc.getUsdEur()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: r => this.usdEurRate.set(r.usdToEur) });
  }

  openTransaction(initialSide: 'buy' | 'sell'): void {
    const s = this.stock();
    if (!s) return;
    const data: TransactionDialogData = {
      symbol:      this.symbol(),
      stockId:     s.stockId,
      stockName:   s.name,
      currentPrice: s.currentPrice != null ? Number(s.currentPrice) : null,
      usdEurRate:  this.usdEurRate(),
      netShares:   this.netShares(),
      initialSide,
    };

    this.dialog.open(TransactionDialogComponent, {
      data,
      width: '460px',
      disableClose: false,
    }).afterClosed().subscribe(saved => {
      if (saved) this.loadPortfolio();
    });
  }

  deleteTransaction(id: number): void {
    if (!confirm('Remove this transaction?')) return;
    this.portfolioSvc.deleteTransaction(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: () => this.loadPortfolio() });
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

  private loadScoreHistory(stockId: number): void {
    this.scoreHistoryLoading.set(true);
    this.svc.getScoreHistoryById(stockId, 90)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.scoreHistory.set(data); this.scoreHistoryLoading.set(false); },
        error: ()   => { this.scoreHistoryLoading.set(false); },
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

  private readonly scoreKeyNames: Partial<Record<ScoreKey, string>> = {
    overallScore:           'Overall',
    analystConvictionScore: 'AnalystConviction',
    momentumScore:          'Momentum',
    fundamentalScore:       'Fundamental',
    growthScore:            'Growth',
    incomeScore:            'Income',
    sentimentScore:         'Sentiment',
    aiInsightScore:         'AiInsight',
    insiderActivityScore:   'InsiderActivity',
  };

  /** Retrieve a score value from the ScoreDimension tree by ScoreKey. */
  scoreOf(key: ScoreKey): number | null {
    const name = this.scoreKeyNames[key];
    if (!name) return null;
    return this.stock()?.scores.find(d => d.name === name)?.score ?? null;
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
