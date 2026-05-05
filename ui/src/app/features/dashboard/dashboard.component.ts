import {
  Component, inject, signal, computed, effect, OnInit, DestroyRef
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
import { MatTabsModule } from '@angular/material/tabs';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { SyncStateService, SyncProviderStatus } from '../../core/services/sync-state.service';
import { SyncService } from '../../core/services/sync.service';
import { ExchangeRateService, ExchangeRate } from '../../core/services/exchange-rate.service';
import { MacroService } from '../../core/services/macro.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { StockSummary, StockRiser, AnalystLeaderboardEntry, MomentumWatchEntry, MlLeaderboardEntry, ConvictionPickResult } from '../../core/models/stock-summary.model';
import { PortfolioSummary, ProactiveSwitchResult } from '../../core/models/portfolio.model';
import { MacroRegime } from '../../core/models/macro.model';
import { ScoreBadgeComponent } from '../../shared/components/score-badge/score-badge.component';
import { adviceClass } from '../../shared/score-meta';

interface SyncItem {
  id: string;
  label: string;
  description: string;
  icon: string;
}

interface CommandCard {
  stock: StockSummary;
  scoreBars: Array<{ label: string; color: string; value: number | null }>;
}

interface MatrixDot {
  stock: StockSummary;
  cx: number;
  cy: number;
  r: number;
  color: string;
  profileLabel: string;
}

@Component({
  selector: 'bm-dashboard',
  standalone: true,
  imports: [
    DecimalPipe, PercentPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule,
    MatProgressSpinnerModule, MatProgressBarModule, MatTooltipModule,
    MatDividerModule, MatChipsModule, MatTableModule, MatTabsModule,
    ScoreBadgeComponent,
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

  readonly risers        = signal<StockRiser[]>([]);
  readonly risersLoading = signal(false);
  readonly risersLoaded  = signal(false);

  readonly leaderboard        = signal<AnalystLeaderboardEntry[]>([]);
  readonly leaderboardLoading = signal(false);
  readonly leaderboardLoaded  = signal(false);
  readonly expandedAnalysts   = signal<Set<string>>(new Set());
  readonly stockMap           = computed(() => new Map(this.allStocks().map(s => [s.symbol, s])));

  readonly momentumWatch        = signal<MomentumWatchEntry[]>([]);
  readonly momentumWatchLoading = signal(false);
  readonly momentumWatchLoaded  = signal(false);

  readonly mlLeaderboard        = signal<MlLeaderboardEntry[]>([]);
  readonly mlLeaderboardLoading = signal(false);
  readonly mlLeaderboardLoaded  = signal(false);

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
          return advice === 'sell' || advice === 'strong sell'
              || (s.scores.overallScore != null && s.scores.overallScore < 40)
              || (s.scoreVelocity28d != null && s.scoreVelocity28d < -5);
        })(),
      }));
  });

  readonly sellAlertCount = computed(() => this.ownedWithScores().filter(p => p.shouldSell).length);

  readonly hoveredDot = signal<MatrixDot | null>(null);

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

  // ── Curated lists (all derived from allStocks, zero extra API calls) ───────────

  readonly top25 = computed(() =>
    this.allStocks().slice(0, 25)
  );

  readonly top50 = computed(() =>
    this.mlLeaderboard()
  );

  readonly diamonds = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 25)
  );

  readonly catalystPlays = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isMediumTermBuy && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 25)
  );

  readonly compounders = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isLongTermBuy && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.foundationScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.foundationScore ?? a.scores.overallScore ?? -1))
      .slice(0, 25)
  );

  readonly quickWins = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isQuickWin && !r.scores.investmentProfile.isDiamond)
      .sort((a, b) => (b.scores.opportunityScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.opportunityScore ?? a.scores.overallScore ?? -1))
      .slice(0, 25)
  );

  readonly squeezeSetups = computed(() =>
    this.allStocks()
      .filter(r => r.scores.investmentProfile.isSqueezeSetup)
      .sort((a, b) => (b.scores.momentumScore ?? b.scores.overallScore ?? -1)
                    - (a.scores.momentumScore ?? a.scores.overallScore ?? -1))
      .slice(0, 25)
  );

  readonly insiderBuys = computed(() =>
    this.allStocks()
      .filter(r => (r.scores.insiderActivityScore ?? 0) > 50)
      .sort((a, b) => (b.scores.insiderActivityScore ?? -1) - (a.scores.insiderActivityScore ?? -1))
      .slice(0, 25)
  );

  // Feature 1: stocks flagged by a top-rated analyst with a PT raise (or new PT) in last 90 days.
  // Source: leaderboard recentPicks (quality ≥ 60) × allStocks for current price / score.
  // Rules: quality ≥ 60, buy-equivalent rating, PT not lower than previous, upside ≥ 5 %.
  readonly topAnalystPicks = computed(() => {
    const TOP_QUALITY = 60;
    const stockMap = this.stockMap();

    type Pick = {
      symbol: string; name: string;
      analystName: string; analystFirm: string | null;
      priceTarget: number | null; ratingDate: string; newRating: string;
      isPtRaise: boolean;
      upsidePercent: number | null; overallScore: number | null; qualityScore: number;
    };

    const seen = new Set<string>();
    const result: Pick[] = [];

    for (const analyst of this.leaderboard()) {
      if (analyst.qualityScore < TOP_QUALITY) continue;
      for (const pick of analyst.recentPicks) {
        if (pick.previousPriceTarget != null && pick.priceTarget != null
            && pick.priceTarget < pick.previousPriceTarget) continue;

        const key = `${pick.symbol}|${analyst.analystName}`;
        if (seen.has(key)) continue;
        seen.add(key);

        const stock = stockMap.get(pick.symbol);
        const currentPrice = stock?.currentPrice ?? null;
        const upsidePercent =
          pick.priceTarget != null && currentPrice != null && currentPrice > 0
            ? (pick.priceTarget - currentPrice) / currentPrice
            : (stock?.analystUpsidePercent ?? null);

        result.push({
          symbol: pick.symbol, name: pick.name,
          analystName: analyst.analystName, analystFirm: analyst.analystFirm,
          priceTarget: pick.priceTarget, ratingDate: pick.ratingDate, newRating: pick.newRating,
          isPtRaise: pick.previousPriceTarget == null || pick.priceTarget == null
                     || pick.priceTarget >= pick.previousPriceTarget,
          upsidePercent,
          overallScore: stock?.scores.overallScore ?? null,
          qualityScore: analyst.qualityScore,
        });
      }
    }

    return result
      .filter(p => (p.upsidePercent ?? 0) >= 0.05)
      .sort((a, b) => (b.upsidePercent ?? 0) - (a.upsidePercent ?? 0))
      .slice(0, 25);
  });

  /** Risers are pre-ranked by the backend (scoreDelta × currentScore/50). */
  readonly sortedRisers = computed(() => this.risers());

  readonly bestPick = computed(() => this.top25()[0] ?? null);

  readonly commandCards = computed<CommandCard[]>(() =>
    this.allStocks().slice(0, 24).map(s => ({
      stock: s,
      scoreBars: [
        { label: 'O',  color: '#80deea', value: s.scores.overallScore },
        { label: 'F',  color: '#69f0ae', value: s.scores.foundationScore  ?? s.scores.fundamentalScore },
        { label: 'Op', color: '#ffd740', value: s.scores.opportunityScore ?? s.scores.momentumScore },
      ],
    }))
  );

  readonly matrixDots = computed<MatrixDot[]>(() => {
    const plotW = 630, plotH = 340, L = 50, T = 20;
    return this.allStocks()
      .filter(s => s.scores.overallScore != null)
      .map(s => {
        const score  = s.scores.overallScore!;
        const upside = Math.min(Math.max(s.analystUpsidePercent ?? 0, -0.1), 0.6);
        const cx = L + ((upside + 0.1) / 0.7) * plotW;
        const minScore = 50;
        const cy = T + plotH - (Math.max(score, minScore) - minScore) / (100 - minScore) * plotH;
        const { isDiamond, isLongTermBuy, isMediumTermBuy, isQuickWin } = s.scores.investmentProfile;
        let color: string;
        let profileLabel: string;
        if (isDiamond)          { color = '#80deea'; profileLabel = 'Diamond';    }
        else if (isLongTermBuy) { color = '#69f0ae'; profileLabel = 'Compounder'; }
        else if (isMediumTermBuy){ color = '#ffd740'; profileLabel = 'Catalyst';  }
        else if (isQuickWin)    { color = '#ce93d8'; profileLabel = 'Quick Win';  }
        else                    { color = '#455a64'; profileLabel = '–';          }
        return { stock: s, cx, cy, r: isDiamond ? 6 : 4, color, profileLabel };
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
  ];

  readonly adviceClass = adviceClass;

  readonly recalcLoading = signal(false);
  readonly recalcMessage = signal<{ text: string; isError: boolean } | null>(null);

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
    this.loadLeaderboard();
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
        next: data => { this.allStocks.set(data.items); this.loading.set(false); },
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

  private loadLeaderboard(): void {
    this.leaderboardLoading.set(true);
    this.svc.getAnalystLeaderboard(500)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.leaderboard.set(data); this.leaderboardLoading.set(false); this.leaderboardLoaded.set(true); },
        error: ()  => { this.leaderboardLoading.set(false); },
      });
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

  recalc(period: 'week' | 'month' | 'all'): void {
    const today = new Date();
    let from: string;
    let to = today.toISOString().slice(0, 10);

    if (period === 'week') {
      const dow = today.getDay();
      const daysBack = dow === 0 ? 6 : dow - 1;
      const monday = new Date(today);
      monday.setDate(today.getDate() - daysBack);
      from = monday.toISOString().slice(0, 10);
    } else if (period === 'month') {
      const month = new Date(today);
      month.setDate(today.getDate() - 30);
      from = month.toISOString().slice(0, 10);
    } else {
      from = '2025-01-01';
    }

    this.recalcLoading.set(true);
    this.recalcMessage.set(null);
    this.svc.recalculateScores(from, to)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          // 202 Accepted — backend is running in background; start polling the "scoring" key
          this.syncStateSvc.poll();
        },
        error: () => {
          this.recalcLoading.set(false);
          this.recalcMessage.set({ text: 'Recalculation failed — check API logs.', isError: true });
        },
      });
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
    if (index === 2 && !this.momentumWatchLoaded()) {
      this.momentumWatchLoaded.set(true);
      this.loadMomentumWatch();
    }
    if (index === 3 && !this.risersLoaded()) {
      this.risersLoaded.set(true);
      this.loadRisers();
    }
    if (index === 5 && !this.mlLeaderboardLoaded()) {
      this.mlLeaderboardLoaded.set(true);
      this.loadMlLeaderboard();
    }
  }

  onDotEnter(dot: MatrixDot): void { this.hoveredDot.set(dot); }
  onDotLeave(): void { this.hoveredDot.set(null); }

  signalIcon(type: string): string {
    switch (type) {
      case 'SmartScoreLift':      return '⭐';
      case 'ZacksRankImproved':   return '📈';
      case 'PtVelocity':          return '🎯';
      case 'ConsensusShift':      return '📊';
      case 'EpsSetup':            return '💰';
      case 'ShortSqueeze':        return '🔥';
      default:                    return '📌';
    }
  }

  private loadMomentumWatch(): void {
    this.momentumWatchLoading.set(true);
    this.svc.getMomentumWatch(50)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.momentumWatch.set(data); this.momentumWatchLoading.set(false); },
        error: ()   => { this.momentumWatchLoading.set(false); },
      });
  }

  private loadMlLeaderboard(): void {
    this.mlLeaderboardLoading.set(true);
    this.svc.getMlLeaderboard(50)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.mlLeaderboard.set(data); this.mlLeaderboardLoading.set(false); },
        error: ()  => { this.mlLeaderboardLoading.set(false); },
      });
  }

  private loadRisers(): void {
    this.risersLoading.set(true);
    this.svc.getRisers(14, 20)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: data => { this.risers.set(data); this.risersLoading.set(false); },
        error: ()   => { this.risersLoading.set(false); },
      });
  }

  adviceChange(row: StockRiser): string {
    return row.pastAdvice === row.currentAdvice
      ? row.currentAdvice
      : `${row.pastAdvice} → ${row.currentAdvice}`;
  }

  navigate(symbol: string): void {
    this.router.navigate(['/stocks', symbol]);
  }

  scoreOf(row: StockSummary, key: string): number | null {
    const val = (row.scores as unknown as Record<string, unknown>)[key];
    return typeof val === 'number' ? val : null;
  }
}
