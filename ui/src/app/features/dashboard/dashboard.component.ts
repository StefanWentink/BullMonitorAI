import {
  Component, inject, signal, computed, effect, OnInit, DestroyRef
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { DecimalPipe, DatePipe, SlicePipe } from '@angular/common';

import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatTableModule } from '@angular/material/table';
import { MatTabsModule } from '@angular/material/tabs';
import { MatSelectModule } from '@angular/material/select';
import { MatFormFieldModule } from '@angular/material/form-field';
import { FormsModule } from '@angular/forms';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { SyncStateService, SyncProviderStatus } from '../../core/services/sync-state.service';
import { SyncService } from '../../core/services/sync.service';
import { ExchangeRateService, ExchangeRate } from '../../core/services/exchange-rate.service';
import { MacroService } from '../../core/services/macro.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { StockSummary, AnalystLeaderboardEntry, ConvictionPickResult, StockAnalystConviction, RankingMomentumEntry, ConvictionLeaderEntry } from '../../core/models/stock-summary.model';
import { PortfolioSummary, ProactiveSwitchResult } from '../../core/models/portfolio.model';
import { MacroRegime } from '../../core/models/macro.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { AlphaAlignmentPicksComponent, computeAlphaAlignment } from '../../shared/components/alpha-alignment-picks/alpha-alignment-picks.component';
import { SignalSurgePicksComponent, computeSignalSurge } from '../../shared/components/signal-surge-picks/signal-surge-picks.component';
import { RiskMeterComponent } from '../../shared/components/risk-meter/risk-meter.component';
import { adviceClass } from '../../shared/score-meta';

interface SyncItem {
  id: string;
  label: string;
  description: string;
  icon: string;
}

interface MatrixDot {
  stock: StockSummary;
  cx: number;
  cy: number;
  /** Base radius — velocity-scaled for non-diamonds. */
  r: number;
  color: string;
  profileLabel: string;
  /** Short-interest ring colour: 'high' (>20%), 'mid' (10-20%), or null. */
  shortRing: 'high' | 'mid' | null;
  /** True when insiderBuyCount3M > 2 and insiderSellCount3M === 0. */
  insiderBadge: boolean;
  /** Pre-built multiline tooltip text. */
  tooltip: string;
}

// ── Matrix axis definitions ────────────────────────────────────────────────
export interface MatrixAxis {
  key: string;
  label: string;
  shortLabel: string;
  getValue: (s: StockSummary) => number | null;
  /** Range [min, max] used to normalise cx/cy within the plot area. */
  range: [number, number];
  /** Grid tick values. */
  ticks: number[];
  /** Format a tick label for the axis. */
  formatTick: (v: number) => string;
}

function pillarScoreByName(s: StockSummary, name: string): number | null {
  return s.scores.fourPillar?.pillars?.find(p => p.name === name)?.score ?? null;
}

const MATRIX_AXES: MatrixAxis[] = [
  {
    key: 'analystUpside',
    label: 'Analyst Upside %',
    shortLabel: 'Upside',
    getValue: s => s.analystUpsidePercent != null ? s.analystUpsidePercent * 100 : null,
    range: [-10, 60],
    ticks: [-10, 0, 20, 40, 60],
    formatTick: v => `${v}%`,
  },
  {
    key: 'trajectoryScore',
    label: 'Trajectory Score',
    shortLabel: 'Trajectory',
    getValue: s => pillarScoreByName(s, 'CurrentSignal') ?? null,
    range: [0, 100],
    ticks: [0, 25, 50, 75, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'timingScore',
    label: 'Timing Score',
    shortLabel: 'Timing',
    getValue: s => pillarScoreByName(s, 'SignalMomentum') ?? null,
    range: [0, 100],
    ticks: [0, 25, 50, 75, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'environmentScore',
    label: 'Environment Score',
    shortLabel: 'Environment',
    getValue: s => pillarScoreByName(s, 'RelativePositioning') ?? null,
    range: [0, 100],
    ticks: [0, 25, 50, 75, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'convictionScore',
    label: 'Conviction Score',
    shortLabel: 'Conviction',
    getValue: s => s.scores.fourPillar?.convictionScore ?? null,
    range: [0, 120],
    ticks: [0, 30, 60, 90, 120],
    formatTick: v => `${v}`,
  },
];

const MATRIX_Y_AXES: MatrixAxis[] = [
  {
    key: 'overallScore',
    label: 'Overall Score',
    shortLabel: 'Overall',
    getValue: s => s.scores.overallScore,
    range: [50, 100],
    ticks: [50, 60, 70, 80, 90, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'foundationScore',
    label: 'Foundation Score',
    shortLabel: 'Foundation',
    getValue: s => pillarScoreByName(s, 'Foundation') ?? s.scores.foundationScore ?? null,
    range: [0, 100],
    ticks: [0, 25, 50, 75, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'trajectoryScore',
    label: 'Trajectory Score',
    shortLabel: 'Trajectory',
    getValue: s => pillarScoreByName(s, 'CurrentSignal') ?? null,
    range: [0, 100],
    ticks: [0, 25, 50, 75, 100],
    formatTick: v => `${v}`,
  },
  {
    key: 'convictionScore',
    label: 'Conviction Score',
    shortLabel: 'Conviction',
    getValue: s => s.scores.fourPillar?.convictionScore ?? null,
    range: [0, 120],
    ticks: [0, 30, 60, 90, 120],
    formatTick: v => `${v}`,
  },
];

@Component({
  selector: 'bm-dashboard',
  standalone: true,
  imports: [
    DecimalPipe, DatePipe, SlicePipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatProgressSpinnerModule, MatProgressBarModule, MatTooltipModule,
    MatDividerModule, MatChipsModule, MatTableModule, MatTabsModule,
    MatSelectModule, MatFormFieldModule, FormsModule,
    ScoreBadgeComponent, AlphaAlignmentPicksComponent, SignalSurgePicksComponent, RiskMeterComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent implements OnInit {
  private readonly svc          = inject(StockAnalysisService);
  private readonly syncStateSvc = inject(SyncStateService);
  private readonly syncSvc      = inject(SyncService);
  private readonly rateSvc      = inject(ExchangeRateService);
  private readonly macroSvc     = inject(MacroService);
  private readonly portfolioSvc = inject(PortfolioService);
  private readonly router       = inject(Router);
  private readonly destroyRef   = inject(DestroyRef);

  // ── Data ──────────────────────────────────────────────────────────────────

  readonly loading    = signal(true);
  readonly error      = signal<string | null>(null);
  readonly allStocks    = signal<StockSummary[]>([]);
  readonly computedAt = signal<Date | null>(null);
  readonly rate       = signal<ExchangeRate | null>(null);
  readonly rateLoading = signal(false);
  readonly macro       = signal<MacroRegime | null>(null);
  readonly macroLoading = signal(false);
  readonly macroHistorySyncing = signal(false);

  readonly yieldCurveDelta = computed(() => this.macro()?.yieldCurveDelta ?? null);
  readonly fedFundsDelta   = computed(() => this.macro()?.fedFundsDelta   ?? null);
  readonly vixDelta        = computed(() => this.macro()?.vixDelta        ?? null);

  macroTrendClass(_delta: number | null, series: 'yc' | 'ff' | 'vix'): string {
    const signal = series === 'yc' ? this.macro()?.yieldCurveSignal
                 : series === 'ff' ? this.macro()?.fedFundsSignal
                 : this.macro()?.vixSignal;
    return signal ?? '';
  }

  macroTrendLabel(delta: number | null, decimals: number): string {
    if (delta == null) return '';
    const sign = delta > 0 ? '▲' : '▼';
    return `${sign} ${Math.abs(delta).toFixed(decimals)}`;
  }

  readonly stats = signal<{ totalCount: number; scoredCount: number; highConviction: number; avgScore: number | null; highConvictionPercent: number } | null>(null);
  readonly statsAvgScore           = computed(() => this.stats()?.avgScore ?? null);
  readonly statsHighConviction     = computed(() => this.stats()?.highConviction ?? 0);
  readonly statsScoredCount        = computed(() => this.stats()?.scoredCount ?? 0);
  readonly statsHighConvictionPct  = computed(() => this.stats()?.highConvictionPercent ?? 0);

  readonly leaderboard        = signal<AnalystLeaderboardEntry[]>([]);
  readonly leaderboardLoading = signal(false);
  readonly leaderboardLoaded  = signal(false);
  readonly expandedAnalysts   = signal<Set<string>>(new Set());
  readonly stockMap           = computed(() => new Map(this.allStocks().map(s => [s.symbol, s])));

  readonly analystConviction        = signal<StockAnalystConviction[]>([]);
  readonly analystConvictionLoading = signal(false);
  readonly analystConvictionLoaded  = signal(false);
  readonly expandedConviction       = signal<Set<string>>(new Set());

  readonly rankingMomentum        = signal<RankingMomentumEntry[]>([]);
  readonly rankingMomentumLoading = signal(false);
  readonly rankingMomentumLoaded  = signal(false);

  readonly convictionLeaders        = signal<ConvictionLeaderEntry[]>([]);
  readonly convictionLeadersLoading = signal(false);
  readonly convictionLeadersLoaded  = signal(false);

  readonly convictionPick        = signal<ConvictionPickResult | null>(null);
  readonly convictionPickLoading = signal(false);

  /** Portfolio positions enriched with live score data from allStocks. */
  readonly ownedWithScores = computed(() => {
    const map = this.stockMap();
    return (this.portfolioSummary()?.positions.filter(p => p.netShares > 0) ?? [])
      .map(p => ({
        ...p,
        stock: map.get(p.symbol) ?? null,
        shouldSell: (() => {
          const s = map.get(p.symbol);
          if (!s) return false;
          const advice = s.scores.buyAdvice?.toLowerCase() ?? '';
          const effectiveScore = s.scores.fourPillar?.convictionScore ?? s.scores.overallScore;
          return advice === 'sell' || advice === 'strong sell'
              || (effectiveScore != null && effectiveScore < 40)
              || (s.scoreVelocity28d != null && s.scoreVelocity28d < -5)
              || s.scores.investmentProfile?.isExitSignal === true;
        })(),
      }));
  });

  readonly sellAlertCount = computed(() => this.ownedWithScores().filter(p => p.shouldSell).length);

  readonly hoveredDot = signal<MatrixDot | null>(null);

  // ── Matrix axis selectors ─────────────────────────────────────────────────
  readonly matrixXAxes = MATRIX_AXES;
  readonly matrixYAxes = MATRIX_Y_AXES;
  readonly matrixXKey  = signal<string>('analystUpside');
  readonly matrixYKey  = signal<string>('overallScore');

  readonly matrixXAxis = computed(() => this.matrixXAxes.find(a => a.key === this.matrixXKey()) ?? this.matrixXAxes[0]);
  readonly matrixYAxis = computed(() => this.matrixYAxes.find(a => a.key === this.matrixYKey()) ?? this.matrixYAxes[0]);

  readonly portfolioSummary  = signal<PortfolioSummary | null>(null);
  readonly portfolioLoading  = signal(false);
  readonly proactiveSwitches = signal<ProactiveSwitchResult[]>([]);
  readonly replacementCountMap = computed(() =>
    new Map(this.proactiveSwitches().map(s => [s.heldSymbol, s.qualifyingAlternativeCount]))
  );
  readonly ownedPositions    = computed(() =>
    this.portfolioSummary()?.positions.filter(p => p.netShares > 0) ?? []
  );
  readonly portfolioColumns  = ['sell', 'symbol', 'replacements', 'shares', 'avgBuy', 'costEur', 'valueEur', 'pnlUsd', 'pnlEur', 'fx', 'trend7d', 'trend30d'];

  // ── Smart filters for Top Picks ───────────────────────────────────────────
  readonly filterNotBrokenOut = signal(false);
  readonly filterAccelerating = signal(false);
  readonly filterTopPT = signal(false);
  readonly filterNoPriceDrops = signal(false);
  readonly filterTopSectors = signal(false);
  readonly filterDiamonds = signal(false);
  readonly hideVeryRisky = signal(false);
  readonly capSectors = signal(false);
  readonly maxPerSector = 3;

  // ── Curated lists (all derived from allStocks, zero extra API calls) ───────────

  readonly top50 = computed(() =>
    this.allStocks().slice(0, 100)
  );

  readonly filteredTopPicks = computed(() => {
    let list = this.top50();

    if (this.filterNotBrokenOut()) {
      list = list.filter(s => s.isNotBrokenOut);
    }
    if (this.filterAccelerating()) {
      list = list.filter(s => s.isPriceAccelerating);
    }
    if (this.filterTopPT()) {
      list = list.filter(s => s.hasStrongPT);
    }
    if (this.filterNoPriceDrops()) {
      list = list.filter(s => s.hasNoPriceDrops);
    }
    if (this.filterTopSectors()) {
      // Top 3 sectors by highest 28-day sector ETF return
      const sectorReturns = new Map<string, number>();
      for (const s of this.allStocks()) {
        if (s.sectorReturn28d != null && !sectorReturns.has(s.sector)) {
          sectorReturns.set(s.sector, s.sectorReturn28d);
        }
      }
      const topSectors = [...sectorReturns.entries()]
        .sort((a, b) => b[1] - a[1])
        .slice(0, 3)
        .map(e => e[0]);
      list = list.filter(s => topSectors.includes(s.sector));
    }
    if (this.filterDiamonds()) {
      list = list.filter(s => s.scores.investmentProfile.isDiamond);
    }
    if (this.hideVeryRisky()) {
      list = list.filter(s => (s.risk?.level ?? 0) < 4);
    }
    if (this.capSectors()) {
      const perSector = new Map<string, number>();
      list = list.filter(s => {
        const count = perSector.get(s.sector) ?? 0;
        perSector.set(s.sector, count + 1);
        return count < this.maxPerSector;
      });
    }

    return list;
  });

  readonly diamonds = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 50)
  );

  readonly catalystPlays = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isMediumTermBuy && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 50)
  );

  readonly compounders = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isLongTermBuy && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.foundationScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.foundationScore ?? a.scores.overallScore ?? -1))
      .slice(0, 50)
  );

  readonly quickWins = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isQuickWin && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 50)
  );

  readonly breakoutLeaders = computed(() =>
    this.allStocks()
      .filter(s => s.breakoutSignalCount != null && s.breakoutSignalCount >= 3)
      .map(s => ({ stock: s, active: s.breakoutSignalCount!, total: 6, signals: s.breakoutSignals }))
      .sort((a, b) => b.active - a.active || (b.stock.scores.overallScore ?? 0) - (a.stock.scores.overallScore ?? 0))
      .slice(0, 50)
  );

  readonly bestPick = computed(() => this.top50()[0] ?? null);

  /** Top picks ranked by alignment with the most convincing backtested alpha signals.
   *  Price-driven signals are discounted ×0.55 to prevent pure-momentum dominance. */
  readonly alphaAlignmentPicks = computed(() => computeAlphaAlignment(this.allStocks(), 20));

  /** Stocks where the most non-price signals improved this week (since Monday of prior week).
   *  Stocks with an already-large 7d price move are penalised to surface pre-move opportunities. */
  readonly signalSurgePicks = computed(() => computeSignalSurge(this.allStocks(), 20));

  readonly matrixDots = computed<MatrixDot[]>(() => {
    const plotW = 630, plotH = 340, L = 50, T = 20;
    const axisX = this.matrixXAxis();
    const axisY = this.matrixYAxis();
    const [xMin, xMax] = axisX.range;
    const [yMin, yMax] = axisY.range;

    return this.allStocks()
      .filter(s => axisX.getValue(s) != null && axisY.getValue(s) != null)
      .map(s => {
        const xVal = Math.min(Math.max(axisX.getValue(s)!, xMin), xMax);
        const yVal = Math.min(Math.max(axisY.getValue(s)!, yMin), yMax);
        const cx = L + ((xVal - xMin) / (xMax - xMin)) * plotW;
        const cy = T + plotH - ((yVal - yMin) / (yMax - yMin)) * plotH;

        const { isDiamond, isLongTermBuy, isMediumTermBuy, isQuickWin } = s.scores.investmentProfile;
        let color: string;
        let profileLabel: string;
        if (isDiamond)           { color = '#80deea'; profileLabel = 'Diamond';    }
        else if (isLongTermBuy)  { color = '#69f0ae'; profileLabel = 'Compounder'; }
        else if (isMediumTermBuy){ color = '#ffd740'; profileLabel = 'Catalyst';   }
        else if (isQuickWin)     { color = '#ce93d8'; profileLabel = 'Quick Win';  }
        else                     { color = '#455a64'; profileLabel = '–';          }

        // Suggestion 2: velocity-scaled radius
        const vel28 = s.scoreVelocity28d ?? 0;
        let r: number;
        if (isDiamond) {
          r = 6;
        } else if (s.isAccelerating) {
          r = Math.min(4 + Math.abs(vel28) * 0.4, 8);
        } else if (vel28 < 0) {
          r = 3;
        } else {
          r = 4;
        }

        // Suggestion 3: short-interest ring (pre-classified by backend)
        const si = s.scores.shortInterestPercent != null ? Number(s.scores.shortInterestPercent) : null;
        const shortRing: MatrixDot['shortRing'] = s.shortInterestLevel as MatrixDot['shortRing'];

        // Suggestion 6: insider badge (pre-classified by backend)
        const insiderBadge = s.isInsiderAccumulating;

        // Suggestion 5: enriched tooltip
        const fp = s.scores.fourPillar;
        const pillarLine = fp?.pillars?.length
          ? fp.pillars.map(p => `${p.label}: ${p.score?.toFixed(0) ?? '–'}`).join('  ')
          : null;
        const velLine = s.scoreVelocity28d != null
          ? `Score Δ28d: ${s.scoreVelocity28d > 0 ? '+' : ''}${s.scoreVelocity28d.toFixed(1)}${s.isAccelerating ? ' 🔥' : ''}`
          : null;
        const insiderLine = insiderBadge ? `Insiders: ${s.scores.insiderBuyCount3M} buys, 0 sells (90d) 🟢` : null;
        const shortLine   = si != null ? `Short Interest: ${(si * 100).toFixed(1)}%` : null;
        const tooltip = [
          `${s.symbol} (${s.name})`,
          `Profile: ${profileLabel}`,
          `${axisY.shortLabel}: ${axisY.getValue(s)?.toFixed(0) ?? '–'}  ${axisX.shortLabel}: ${axisX.getValue(s)?.toFixed(axisX.key === 'analystUpside' ? 0 : 0)}${axisX.key === 'analystUpside' ? '%' : ''}`,
          `Advice: ${s.scores.buyAdvice}`,
          pillarLine, velLine, shortLine, insiderLine,
        ].filter(Boolean).join('\n');

        return { stock: s, cx, cy, r, color, profileLabel, shortRing, insiderBadge, tooltip };
      });
  });

  // ── Sync panel ────────────────────────────────────────────────────────────

  readonly syncItems: SyncItem[] = [
    { id: 'zacks',             label: 'Zacks',             description: 'Ratings & earnings revisions',                                                    icon: 'analytics'  },
    { id: 'tipranks',          label: 'TipRanks',          description: 'Smart Score & analyst ratings',                                                    icon: 'stars'      },
    { id: 'prices',            label: 'Prices',            description: 'TipRanks first, Yahoo fallback · fetches missing prices up to today per ticker',   icon: 'show_chart' },
    { id: 'benchmark-prices',  label: 'Benchmark Prices',  description: 'Seeds SPY + sector ETFs (XLK…XLC) and fetches their price history via Yahoo Finance',     icon: 'ssid_chart' },
    { id: 'finra',             label: 'FINRA',             description: 'Short interest + daily short volume (both datasets per stock)',                     icon: 'balance'         },
    { id: 'edgar',             label: 'EDGAR',             description: 'SEC fundamental time-series (XBRL) — revenue, EPS, assets, equity and more',         icon: 'account_balance' },
    { id: 'finviz',            label: 'Finviz',            description: 'Technical snapshot: RSI, SMA, short interest, performance, analyst consensus',        icon: 'candlestick_chart' },
    { id: 'polygon-prices',    label: 'Polygon Prices',    description: 'Bulk OHLCV fill via Polygon.io grouped-daily — backfills gaps for all tracked stocks', icon: 'cloud_download'    },
  ];

  readonly adviceClass = adviceClass;
  readonly Math = Math;

  readonly recalcLoading = signal(false);
  readonly recalcMessage = signal<{ text: string; isError: boolean } | null>(null);

  readonly compactLoading = signal(false);
  readonly compactMessage = signal<{ text: string; isError: boolean } | null>(null);

  constructor() {
    effect(() => {
      const scoring = this.syncStateSvc.state()['scoring'];
      if (!scoring) return;
      if (scoring.isRunning) {
        this.recalcLoading.set(true);
        this.recalcMessage.set(null);
      } else if (scoring.message?.toLowerCase().startsWith('error')) {
        this.recalcLoading.set(false);
        this.recalcMessage.set({ text: scoring.message, isError: true });
      } else if (scoring.message) {
        this.recalcLoading.set(false);
        this.recalcMessage.set({ text: scoring.message, isError: false });
        this.loadStocks();
      }
    });
  }

  ngOnInit(): void {
    this.loadStocks();
    this.loadRateThenPortfolio();
    this.loadMacro();
    this.loadStats();
    this.loadConvictionPick();
  }

  /** Force-refresh all dashboard data (bypasses cache on next load). */
  forceRefresh(): void {
    this.loadStocks();
    this.loadStats();
    this.loadConvictionPick();
  }

  private loadConvictionPick(): void {
    this.convictionPickLoading.set(true);
    this.svc.getConvictionPick()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: pick => { this.convictionPick.set(pick); this.convictionPickLoading.set(false); },
        error: ()  => { this.convictionPickLoading.set(false); },
      });
  }

  private loadStocks(): void {
    this.loading.set(true);
    this.svc.getRankedStocks(1, 1000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => {
          this.allStocks.set(data.items);
          this.computedAt.set(data.computedAt ? new Date(data.computedAt) : null);
          this.loading.set(false);
        },
        error: () => { this.error.set('Failed to load stock data.'); this.loading.set(false); },
      });
  }

  private loadStats(): void {
    this.svc.getStats()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: s  => this.stats.set(s),
        error: () => {},
      });
  }



  private loadAnalystConviction(): void {
    this.analystConvictionLoading.set(true);
    this.svc.getAnalystConviction(100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.analystConviction.set(data); this.analystConvictionLoading.set(false); this.analystConvictionLoaded.set(true); },
        error: ()  => { this.analystConvictionLoading.set(false); },
      });
  }

  private loadRankingMomentum(): void {
    this.rankingMomentumLoading.set(true);
    this.svc.getRankingMomentum(100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.rankingMomentum.set(data); this.rankingMomentumLoading.set(false); this.rankingMomentumLoaded.set(true); },
        error: ()  => { this.rankingMomentumLoading.set(false); },
      });
  }

  private loadConvictionLeaders(): void {
    this.convictionLeadersLoading.set(true);
    this.svc.getConvictionLeaders(25)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.convictionLeaders.set(data); this.convictionLeadersLoading.set(false); this.convictionLeadersLoaded.set(true); },
        error: ()  => { this.convictionLeadersLoading.set(false); },
      });
    // Also ensure analyst conviction and momentum data is loaded for the expanded details
    if (this.analystConviction().length === 0) this.loadAnalystConviction();
    if (!this.rankingMomentumLoaded()) { this.rankingMomentumLoaded.set(true); this.loadRankingMomentum(); }
  }

  private expandedLeaders = new Set<string>();
  toggleLeaderExpand(symbol: string): void {
    if (this.expandedLeaders.has(symbol)) this.expandedLeaders.delete(symbol);
    else this.expandedLeaders.add(symbol);
  }
  isLeaderExpanded(symbol: string): boolean { return this.expandedLeaders.has(symbol); }

  getLeaderConviction(stockId: number): StockAnalystConviction | undefined {
    return this.analystConviction().find(a => a.stockId === stockId);
  }
  getLeaderMomentum(stockId: number): RankingMomentumEntry | undefined {
    return this.rankingMomentum().find(m => m.stockId === stockId);
  }

  formatScoreTrajectory(values: (number | null)[]): string {
    return values.map(v => v != null ? String(v) : '–').join(' → ');
  }
  toggleConvictionStock(symbol: string): void {
    const s = new Set(this.expandedConviction());
    s.has(symbol) ? s.delete(symbol) : s.add(symbol);
    this.expandedConviction.set(s);
  }

  isConvictionExpanded(symbol: string): boolean {
    return this.expandedConviction().has(symbol);
  }

  sparklinePoints(prices: { close: number }[]): string {
    if (prices.length < 2) return '';
    const closes = prices.map(p => p.close);
    const min = Math.min(...closes);
    const max = Math.max(...closes);
    const range = max - min || 1;
    return prices.map((p, i) =>
      `${(i / (prices.length - 1)) * 200},${48 - ((p.close - min) / range) * 44}`
    ).join(' ');
  }

  sparklineMin(prices: { close: number }[]): number {
    return Math.min(...prices.map(p => p.close));
  }

  sparklineMax(prices: { close: number }[]): number {
    return Math.max(...prices.map(p => p.close));
  }

  getTopPtY(c: StockAnalystConviction): { y: number; pt: number } | null {
    if (!c.analysts.length) return null;
    const topAnalyst = c.analysts[0];
    const latestWithPt = topAnalyst.iterations.find(i => i.priceTarget != null);
    if (!latestWithPt?.priceTarget || c.priceHistory.length < 2) return null;

    const pt = latestWithPt.priceTarget;
    const closes = c.priceHistory.map(p => p.close);
    const min = Math.min(...closes);
    const max = Math.max(...closes, pt);
    const range = max - min || 1;
    const y = 48 - ((pt - min) / range) * 44;
    return { y, pt };
  }

  toggleAnalyst(name: string): void {
    const s = new Set(this.expandedAnalysts());
    s.has(name) ? s.delete(name) : s.add(name);
    this.expandedAnalysts.set(s);
  }

  isAnalystExpanded(name: string): boolean {
    return this.expandedAnalysts().has(name);
  }

  loadPortfolio(eurRate?: number): void {
    this.portfolioLoading.set(true);
    this.portfolioSvc.getSummary(eurRate)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: s  => {
          this.portfolioSummary.set(s);
          this.portfolioLoading.set(false);
          if (s.positions.some(p => p.netShares > 0)) {
            this.loadSwitchOpportunities();
          }
        },
        error: () => { this.portfolioLoading.set(false); },
      });
  }

  private loadSwitchOpportunities(): void {
    this.portfolioSvc.getSwitchOpportunities()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => this.proactiveSwitches.set(data),
        error: ()  => {},
      });
  }

  private loadRateThenPortfolio(): void {
    this.rateLoading.set(true);
    this.rateSvc.getUsdEur()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: r  => { this.rate.set(r); this.rateLoading.set(false); this.loadPortfolio(r.usdToEur ?? undefined); },
        error: () => { this.rateLoading.set(false); this.loadPortfolio(); },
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

  cancelSync(id: string): void {
    this.syncStateSvc.cancel(id);
  }

  /** Back-fills 2 years of FRED history then reloads the macro regime. */
  syncMacroHistory(): void {
    if (this.macroHistorySyncing()) return;
    this.macroHistorySyncing.set(true);
    this.syncSvc.syncMacroHistory(2)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => { this.macroHistorySyncing.set(false); this.loadMacro(); },
        error: () => { this.macroHistorySyncing.set(false); },
      });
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

  recalc(period: 'week' | 'quarter' | 'month' | 'all'): void {
    const today = new Date();
    let from: string;
    let to = today.toISOString().slice(0, 10);

    // Always align 'from' to a Monday (backend scores Mondays)
    const toMonday = (d: Date): Date => {
      const dow = d.getDay();
      const daysBack = dow === 0 ? 6 : dow - 1;
      d.setDate(d.getDate() - daysBack);
      return d;
    };

    if (period === 'week') {
      from = toMonday(new Date(today)).toISOString().slice(0, 10);
    } else if (period === 'month') {
      const d = new Date(today);
      d.setDate(today.getDate() - 30);
      from = toMonday(d).toISOString().slice(0, 10);
    } else if (period === 'quarter') {
      const d = new Date(today);
      d.setDate(today.getDate() - 90);
      from = toMonday(d).toISOString().slice(0, 10);
    } else {
      from = '2024-12-30'; // First Monday aligned date
    }

    this.recalcLoading.set(true);
    this.recalcMessage.set(null);
    this.svc.recalculateScores(from, to)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          // 202 Accepted — backend is running in background; start polling the API's scoring progress
          this.syncStateSvc.pollApi();
        },
        error: () => {
          this.recalcLoading.set(false);
          this.recalcMessage.set({ text: 'Recalculation failed — check API logs.', isError: true });
        },
      });
  }

  compact(scope: 'week' | 'all'): void {
    this.compactLoading.set(true);
    this.compactMessage.set(null);
    const obs = scope === 'all'
      ? this.syncSvc.compactAllSnapshots()
      : this.syncSvc.compactSnapshots();
    obs.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.compactMessage.set({ text: `Compact (${scope}) running…`, isError: false });
          this.syncStateSvc.poll();
          this.watchCompactProgress(scope === 'all' ? 'compact-snapshots-all' : 'compact-snapshots');
        },
        error: () => {
          this.compactLoading.set(false);
          this.compactMessage.set({ text: 'Compact failed — check API logs.', isError: true });
        },
      });
  }

  private watchCompactProgress(key: string): void {
    const check = setInterval(() => {
      const s = this.syncStateSvc.state()[key];
      if (!s) return;
      if (s.isRunning) {
        const pct = s.total > 0 ? Math.round((s.completed / s.total) * 100) : 0;
        this.compactMessage.set({ text: `Running… ${s.completed}/${s.total} (${pct}%)`, isError: false });
      } else {
        this.compactLoading.set(false);
        const isErr = s.message?.toLowerCase().startsWith('error') ?? false;
        this.compactMessage.set({ text: s.message ?? 'Completed', isError: isErr });
        clearInterval(check);
      }
    }, 1500);
  }

  loadMacro(): void {
    this.macroLoading.set(true);
    this.macroSvc.getRegime()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: m  => { this.macro.set(m); this.macroLoading.set(false); },
        error: () => { this.macroLoading.set(false); },
      });
  }

  macroRegimeClass(m: MacroRegime | null): string {
    if (!m) return '';
    return m.regimeLabel === 'Green' ? 'stat-card--regime-green'
         : m.regimeLabel === 'Red'   ? 'stat-card--regime-red'
         : 'stat-card--regime-amber';
  }

  macroSignalClass(value: number | null, series: 'yc' | 'ff' | 'vix'): string {
    if (value == null) return 'regime-mini-signal--ok';
    if (series === 'yc')  return value < -0.25 ? 'regime-mini-signal--bearish' : value < 0.25 ? 'regime-mini-signal--caution' : 'regime-mini-signal--ok';
    if (series === 'ff')  return value > 5.0   ? 'regime-mini-signal--bearish' : value > 3.0  ? 'regime-mini-signal--caution' : 'regime-mini-signal--ok';
    /* vix */             return value > 25    ? 'regime-mini-signal--bearish' : value > 18   ? 'regime-mini-signal--caution' : 'regime-mini-signal--ok';
  }

  /** Returns 0–100 position along the gauge bar for the slider knob. */
  macroGaugePosition(value: number, series: 'yc' | 'ff' | 'vix'): number {
    let pct: number;
    if (series === 'yc') {
      // Range: -1.5 to +2.5 → 0–100%
      pct = ((value - (-1.5)) / (2.5 - (-1.5))) * 100;
    } else if (series === 'ff') {
      // Range: 0 to 6.5 → 0–100%
      pct = (value / 6.5) * 100;
    } else {
      // VIX range: 10 to 40 → 0–100%
      pct = ((value - 10) / (40 - 10)) * 100;
    }
    return Math.max(1, Math.min(99, pct));
  }

  yieldCurveLabel(spread: number | null): string {
    if (spread == null) return 'YC: –';
    if (spread < -0.5)  return `YC ${spread.toFixed(2)}% ▼`;
    if (spread < 0)     return `YC ${spread.toFixed(2)}%`;
    return `YC +${spread.toFixed(2)}%`;
  }

  macroPlainText(m: MacroRegime): string[] {
    const lines: string[] = [];
    const yc = m.yieldCurveSpread;
    const ff = m.fedFundsRate;
    const vx = m.vixClose;
    if (yc != null) {
      if (yc < -0.5)      lines.push('Yield curve is inverted — historically precedes recession within 12–18 months.');
      else if (yc < 0)    lines.push('Yield curve is slightly inverted — slowdown risk is rising.');
      else if (yc < 0.5)  lines.push('Yield curve is flat — neutral outlook, watch for direction.');
      else                lines.push('Yield curve is normal — growth outlook is positive for equities.');
    }
    if (ff != null) {
      if (ff > 5.5)       lines.push(`Fed rate is ${ff.toFixed(2)}% — highly restrictive, headwind for high-multiple growth stocks.`);
      else if (ff > 4)    lines.push(`Fed rate is ${ff.toFixed(2)}% — restrictive, prefer value and cash-generating stocks.`);
      else if (ff > 2)    lines.push(`Fed rate is ${ff.toFixed(2)}% — neutral; balanced environment for equities.`);
      else                lines.push(`Fed rate is ${ff.toFixed(2)}% — stimulative, tailwind for growth stocks and multiple expansion.`);
    }
    if (vx != null) {
      if (vx > 40)        lines.push(`VIX at ${vx.toFixed(1)} — extreme fear. Historically near a short-term market bottom.`);
      else if (vx > 30)   lines.push(`VIX at ${vx.toFixed(1)} — high fear. Selective opportunities forming for patient investors.`);
      else if (vx > 20)   lines.push(`VIX at ${vx.toFixed(1)} — elevated anxiety. Risk-off sentiment, be selective.`);
      else if (vx > 15)   lines.push(`VIX at ${vx.toFixed(1)} — mild concern in the market, within normal range.`);
      else                lines.push(`VIX at ${vx.toFixed(1)} — market is calm. Watch for potential complacency.`);
    }
    return lines;
  }

  trendArrow(change: number | null | undefined): string {

    if (change == null) return '';
    return change > 0 ? '▲' : change < 0 ? '▼' : '→';
  }

  trendClass(change: number | null | undefined): string {
    if (change == null) return '';
    return change > 0 ? 'positive' : change < 0 ? 'negative' : '';
  }

  rateTrendTooltip(change: number | null | undefined, days: number): string {
    if (change == null) return `EUR/USD ${days}-day change — no data`;
    const abs  = Math.abs(change).toFixed(2);
    const period = days === 7 ? '7 days' : `${days} days`;
    if (change > 0)
      return `EUR strengthened ${abs}% vs USD over ${period}.\nThe dollar got cheaper — US stocks cost fewer EUR.`;
    if (change < 0)
      return `EUR weakened ${abs}% vs USD over ${period}.\nThe dollar got more expensive — US stocks cost more EUR.`;
    return `EUR/USD rate was unchanged over ${period}.`;
  }

  toEur(usd: number | null): number | null {
    const r = this.rate()?.usdToEur;
    if (usd == null || r == null) return null;
    return usd * r;
  }

  onTabChange(index: number): void {
    if (index === 1 && !this.analystConvictionLoaded()) {
      this.loadAnalystConviction();
    }
    // index 2 = Signal Surge (computed, no lazy load needed)
    // index 3 = Alpha Alignment (computed, no lazy load needed)
    if (index === 4 && !this.convictionLeadersLoaded()) {
      this.convictionLeadersLoaded.set(true);
      this.loadConvictionLeaders();
    }
  }

  onDotEnter(dot: MatrixDot): void { this.hoveredDot.set(dot); }
  onDotLeave(): void { this.hoveredDot.set(null); }

  navigate(symbol: string, event?: MouseEvent): void {
    if (event && (event.ctrlKey || event.metaKey)) {
      window.open(`/stocks/${symbol}`, '_blank');
    } else {
      this.router.navigate(['/stocks', symbol]);
    }
  }

  scoreOf(row: StockSummary, key: string): number | null {
    const val = (row.scores as unknown as Record<string, unknown>)[key];
    return typeof val === 'number' ? val : null;
  }
}
