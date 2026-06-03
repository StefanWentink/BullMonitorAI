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
import { MatExpansionModule } from '@angular/material/expansion';

import { StockAnalysisService } from '../../core/services/stock-analysis.service';
import { SyncService } from '../../core/services/sync.service';
import { PortfolioService } from '../../core/services/portfolio.service';
import { ExchangeRateService } from '../../core/services/exchange-rate.service';
import { IndustryOption, SectorOption, StockDetail, StockPricePoint, ScoreHistoryPoint, ConsensusHistoryPoint, InsiderTransactionPoint, SellAnalysis, ScoreDimension, StockInsightItem, StockNarrativeItem, ConvictionModifier, FourPillarResult } from '../../core/models/stock-detail.model';
import { ProactiveSwitchResult, StockPortfolio } from '../../core/models/portfolio.model';
import { DetailRowComponent } from '../../shared/components/detail-row/detail-row.component';
import { PriceChartComponent, ScoreBarItem, PtSeriesPoint } from '../../shared/components/price-chart/price-chart.component';
import { RingRadarComponent } from '../../shared/components/ring-radar/ring-radar.component';
import { PillarRadarComponent } from '../../shared/components/pillar-radar/pillar-radar.component';
import { DimensionBarsComponent } from '../../shared/components/dimension-bars/dimension-bars.component';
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
import { AnalystRating, AnalystPtSeriesPoint, RatingHistoryPoint } from '../../core/models/stock-detail.model';
import { RatingTrendChartComponent } from '../../shared/components/rating-trend-chart/rating-trend-chart.component';
import { MiniTrendChartComponent, MiniTrendInput } from '../../shared/components/mini-trend-chart/mini-trend-chart.component';
import { MiniBarChartComponent } from '../../shared/components/mini-bar-chart/mini-bar-chart.component';

@Component({
  selector: 'bm-stock-detail',
  standalone: true,
  imports: [
    RouterLink, DecimalPipe, PercentPipe, DatePipe,
    MatCardModule, MatButtonModule, MatIconModule, MatTooltipModule,
    MatProgressSpinnerModule, MatDividerModule,
    MatChipsModule, MatProgressBarModule, MatTableModule,
    DetailRowComponent, PriceChartComponent,
    DimensionBarsComponent,
    ScoreBadgeComponent, RingRadarComponent, PillarRadarComponent,
    MatFormFieldModule, MatSelectModule,
    EpsChartComponent,
    ScoreHistoryChartComponent,
    AnalystConsensusChartComponent,
    InsiderTransactionChartComponent,
    AnalystPtChartComponent,
    RatingTrendChartComponent,
    MiniTrendChartComponent,
    MiniBarChartComponent,
    MatExpansionModule,
  ],
  templateUrl: './stock-detail.component.html',
  styleUrl: './stock-detail.component.scss',
})
export class StockDetailComponent implements OnInit {
  /** Bound from route :symbol via withComponentInputBinding() */
  readonly symbol = input.required<string>();

  private readonly svc          = inject(StockAnalysisService);
  private readonly syncSvc      = inject(SyncService);
  private readonly portfolioSvc = inject(PortfolioService);
  private readonly rateSvc      = inject(ExchangeRateService);
  private readonly dialog       = inject(MatDialog);
  private readonly destroyRef   = inject(DestroyRef);

  readonly loading      = signal(true);
  readonly isRenewing   = signal(false);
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
  readonly switchColumns = ['rank', 'symbol', 'score', 'velocity', 'advice', 'netBenefit', 'reason'];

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

  // ── Switch candidates ────────────────────────────────────────────────────
  readonly switchCandidates = signal<ProactiveSwitchResult | null>(null);
  readonly switchLoading    = signal(false);
  readonly topCandidates    = computed(() => this.switchCandidates()?.candidates.slice(0, 10) ?? []);

  /** Last 28 score-history snapshots sorted oldest→newest. */
  readonly scoreHistory28d = computed(() =>
    [...this.scoreHistory()]
      .sort((a, b) => a.date.localeCompare(b.date))
      .slice(-28)
  );

  /**
   * Mini SVG sparkline for the held position's 28-day score trajectory.
   * Includes the actual score path AND the OLS trend line that drives ScoreVelocity28d,
   * so the user can see exactly how the velocity figure was earned.
   */
  readonly velocitySparkline = computed(() => {
    const pts = this.scoreHistory28d();
    const scores = pts
      .map(p => p.finalScore)
      .filter((s): s is number => s != null);
    if (scores.length < 3) return null;

    const SW = 240, SH = 56, padY = 3;
    const minS = Math.min(...scores) - padY;
    const maxS = Math.max(...scores) + padY;
    const range = maxS - minS || 1;
    const n = scores.length;

    const toX = (i: number) => +((i / (n - 1)) * SW).toFixed(1);
    const toY = (s: number) => +(SH - ((s - minS) / range) * SH).toFixed(1);

    // Smooth score path (cubic bezier)
    const dots = scores.map((s, i) => ({ x: toX(i), y: toY(s) }));
    let path = `M${dots[0].x},${dots[0].y}`;
    for (let i = 1; i < dots.length; i++) {
      const p = dots[i - 1], c = dots[i], cx = (p.x + c.x) / 2;
      path += ` C${cx},${p.y} ${cx},${c.y} ${c.x},${c.y}`;
    }

    // OLS slope (same calculation as the backend ScoreVelocityCalculator)
    const xs = scores.map((_, i) => i);
    const xMean = xs.reduce((a, b) => a + b, 0) / n;
    const yMean = scores.reduce((a, b) => a + b, 0) / n;
    const num = xs.reduce((a, xi, i) => a + (xi - xMean) * (scores[i] - yMean), 0);
    const den = xs.reduce((a, xi) => a + (xi - xMean) ** 2, 0);
    const slope     = den !== 0 ? num / den : 0;         // pts per snapshot
    const intercept = yMean - slope * xMean;

    const trendY0 = toY(intercept);
    const trendY1 = toY(slope * (n - 1) + intercept);

    const rising = slope > 0;
    const delta28 = scores[n - 1] - scores[0];

    return { path, SW, SH, trendY0, trendY1, rising, delta28: +delta28.toFixed(1) };
  });
  readonly shouldSell   = computed(() => this.sellAnalysis()?.shouldConsiderSelling ?? false);
  readonly metSellConditions = computed(() => this.sellAnalysis()?.conditions.filter(c => c.isMet) ?? []);

  readonly scoreBarItems = computed<ScoreBarItem[]>(() => {
    const s = this.stock();
    if (!s) return [];
    const overall = this.overallScore();
    const overallLabel = s.scores.find(d => d.weight === 0)?.label ?? 'Overall';
    return [
      { label: overallLabel, value: overall },
      ...this.scoreDimensions().map(d => ({ label: d.label, value: d.score })),
    ];
  });

  readonly overallScore = computed<number | null>(() =>
    this.stock()?.scores.find(d => d.weight === 0)?.score ?? null
  );
  readonly foundationScore     = computed(() => this.stock()?.meta?.foundationScore     ?? null);
  readonly opportunityScore    = computed(() => this.stock()?.meta?.opportunityScore    ?? null);
  readonly adjustedConvictionScore = computed(() => this.stock()?.meta?.adjustedConvictionScore ?? null);
  readonly convictionModifiers = computed(() => this.stock()?.meta?.convictionModifiers ?? []);
  readonly fourPillar = computed(() => this.stock()?.fourPillar ?? null);

  /** Dynamic leaf-bar sections for each pillar, driven by ScoreDimension trees. */
  readonly pillarLeafSections = computed(() => {
    const fp = this.fourPillar();
    if (!fp?.pillars?.length) return [];

    return fp.pillars
      .filter(p => p.subScores?.length)
      .map(p => ({
        title: p.label,
        subtitle: p.description || p.label,
        description: p.description || p.label,
        score: p.score,
        leaves: p.subScores
          .sort((a, b) => a.order - b.order)
          .map(sub => ({ label: sub.label, tooltip: sub.description || sub.label, score: sub.score })),
      }));
  });

  /** Dimensions excluding the overall/aggregate node, sorted by display order — fed to radar + bar components. */
  readonly scoreDimensions = computed(() =>
    (this.stock()?.scores ?? [])
      .filter(d => d.weight > 0
        && !StockDetailComponent.FOUNDATION_NAMES.has(d.name)
        && !StockDetailComponent.OPPORTUNITY_NAMES.has(d.name))
      .sort((a, b) => a.order - b.order)
  );

  private static readonly FOUNDATION_NAMES = new Set([
    'ProfitabilityPower', 'BalanceSheetFortress', 'CompoundingGrowth',
    'CapitalEfficiency', 'ValuationFloor',
  ]);
  private static readonly OPPORTUNITY_NAMES = new Set([
    'PriceMomentum', 'EarningsCatalyst', 'SmartMoneyFlow',
    'AnalystConviction', 'BreakoutSignals',
  ]);

  readonly foundationDimensions = computed(() =>
    (this.stock()?.scores ?? [])
      .filter(d => StockDetailComponent.FOUNDATION_NAMES.has(d.name))
      .sort((a, b) => a.order - b.order)
  );
  readonly opportunityDimensions = computed(() =>
    (this.stock()?.scores ?? [])
      .filter(d => StockDetailComponent.OPPORTUNITY_NAMES.has(d.name))
      .sort((a, b) => a.order - b.order)
  );

  readonly rsRating = computed(() => this.stock()?.meta?.rsRating ?? null);

  /** Whether Zacks Rank improved (lower = better) compared to previous snapshot. null = unchanged or no data. */
  readonly zacksRankImproved = computed<boolean | null>(() => {
    const history = this.zacksRankHistory();
    if (history.length < 2) return null;
    const latest = history[history.length - 1].value;
    const prev = history[history.length - 2].value;
    if (latest == null || prev == null || latest === prev) return null;
    return latest < prev; // lower rank = better
  });

  /** Whether SmartScore improved compared to previous snapshot. null = unchanged or no data. */
  readonly smartScoreImproved = computed<boolean | null>(() => {
    const history = this.smartScoreHistory();
    if (history.length < 2) return null;
    const latest = history[history.length - 1].value;
    const prev = history[history.length - 2].value;
    if (latest == null || prev == null || latest === prev) return null;
    return latest > prev; // higher = better
  });

  /** Revenue growth from TipRanks (percentage). */
  readonly revenueGrowth = computed<number | null>(() => {
    const rg = this.stock()?.latestTipRanks?.revenueGrowth;
    return rg != null ? +(rg * 100).toFixed(1) : null;
  });

  /** Trailing P/E ratio. */
  readonly peRatio = computed<number | null>(() => this.stock()?.latestTipRanks?.pe ?? null);

  /** P/E color class based on valuation zone. */
  readonly peClass = computed(() => {
    const pe = this.peRatio();
    if (pe == null) return '';
    if (pe < 0) return 'negative';
    if (pe <= 15) return 'positive';        // cheap
    if (pe <= 25) return '';                  // fair
    return 'negative';                        // expensive
  });

  /** Educational tooltip for P/E ratio. */
  peTooltip(): string {
    const pe = this.peRatio();
    const sector = this.stock()?.sector ?? 'Unknown';
    let base = `P/E Ratio (Price-to-Earnings)
How much investors pay per $1 of earnings.
Current: ${pe != null ? pe.toFixed(1) : 'N/A'}

Benchmarks:
• S&P 500 average: ~22
• < 15 = Value/cheap (or low-growth)
• 15–25 = Fair value
• 25–40 = Growth premium
• > 40 = High-growth or speculative
• Negative = Company losing money`;
    if (sector !== 'Unknown') {
      base += `\n\nSector: ${sector}`;
      // Provide rough sector P/E ranges
      const sectorHint = this.sectorPeHint(sector);
      if (sectorHint) base += `\nTypical ${sector} P/E: ${sectorHint}`;
    }
    return base;
  }

  /** Educational tooltip for Revenue Growth. */
  revGrowthTooltip(): string {
    const rg = this.revenueGrowth();
    const sector = this.stock()?.sector ?? 'Unknown';
    let base = `Revenue Growth (Year-over-Year)
How fast the company's sales are growing compared to last year.
Current: ${rg != null ? (rg > 0 ? '+' : '') + rg.toFixed(1) + '%' : 'N/A'}

Benchmarks:
• > 25% = High-growth (SaaS, biotech)
• 10–25% = Strong growth
• 3–10% = Moderate/healthy
• 0–3% = Stagnant
• < 0% = Declining (red flag unless turnaround)

Higher growth justifies higher P/E. A stock with 30% growth at 40× P/E may be cheaper than 5% growth at 20× P/E (PEG ratio logic).`;
    if (sector !== 'Unknown') {
      base += `\n\nSector: ${sector}`;
    }
    return base;
  }

  /** Rough sector P/E ranges for context. */
  private sectorPeHint(sector: string): string | null {
    const hints: Record<string, string> = {
      'Technology': '25–40 (growth premium)',
      'Healthcare': '20–35 (R&D intensive)',
      'Financial Services': '10–18 (capital-heavy)',
      'Consumer Cyclical': '15–25 (economic sensitive)',
      'Consumer Defensive': '18–25 (stable, low-growth)',
      'Industrials': '18–25 (cyclical)',
      'Energy': '8–15 (commodity-driven)',
      'Utilities': '15–20 (regulated, dividend)',
      'Real Estate': '30–50 (FFO-based, P/E misleading)',
      'Communication Services': '18–30 (mixed media/tech)',
      'Basic Materials': '10–20 (commodity-driven)',
    };
    return hints[sector] ?? null;
  }

  /** Sector average P/E for chart reference line. */
  readonly sectorAvgPe = computed<number | null>(() => {
    const sector = this.stock()?.sector;
    if (!sector) return null;
    const avgs: Record<string, number> = {
      'Technology': 30,
      'Healthcare': 25,
      'Financial Services': 14,
      'Consumer Cyclical': 20,
      'Consumer Defensive': 22,
      'Industrials': 21,
      'Energy': 12,
      'Utilities': 17,
      'Real Estate': 38,
      'Communication Services': 22,
      'Basic Materials': 15,
    };
    return avgs[sector] ?? null;
  });

  /** Short sector name for chart label. */
  readonly sectorShortLabel = computed<string | null>(() => {
    const sector = this.stock()?.sector;
    if (!sector || sector === 'Unknown') return null;
    const shorts: Record<string, string> = {
      'Technology': 'Tech',
      'Healthcare': 'Health',
      'Financial Services': 'Fin',
      'Consumer Cyclical': 'Cons.Cyc',
      'Consumer Defensive': 'Cons.Def',
      'Industrials': 'Ind',
      'Energy': 'Energy',
      'Utilities': 'Util',
      'Real Estate': 'REIT',
      'Communication Services': 'Comm',
      'Basic Materials': 'Mats',
    };
    return shorts[sector] ?? sector.slice(0, 4);
  });


  /** Data freshness: hours since most recent provider sync.
   *  Prefers the precise `dataSyncedAt` UTC timestamp (from entity CreatedAt).
   *  Falls back to date-only fields interpreted as local noon to avoid the phantom-staleness
   *  bug where `new Date("2025-06-01")` parses as midnight UTC, adding up to 24 phantom hours
   *  for users in UTC+ timezones.
   */
  readonly dataAgeHours = computed<number | null>(() => {
    const s = this.stock();
    if (!s) return null;

    // Prefer the precise sync timestamp (ISO datetime with timezone info).
    if (s.dataSyncedAt) {
      const ms = Date.now() - new Date(s.dataSyncedAt).getTime();
      return Math.round(ms / 3600000);
    }

    // Fallback: interpret DateOnly strings as local noon to avoid UTC-midnight timezone skew.
    const dates = [s.zacksDataDate, s.tipRanksDataDate, s.priceDataDate, s.finraDataDate]
      .filter((d): d is string => d != null)
      .map(d => {
        const [year, month, day] = d.split('-').map(Number);
        const local = new Date(year, month - 1, day, 12, 0, 0); // local noon
        return local.getTime();
      });
    if (dates.length === 0) return null;
    const mostRecent = Math.max(...dates);
    return Math.round((Date.now() - mostRecent) / 3600000);
  });

  /** 7-day price return percentage (computed from price history). */
  readonly priceReturn7d = computed<number | null>(() => {
    const prices = this.priceHistory();
    if (prices.length < 2) return null;
    const latest = prices[prices.length - 1];
    const target = prices.find((_, i) => i >= prices.length - 6) ?? prices[0];
    // Find the price ~7 days ago
    const latestDate = new Date(latest.date);
    let best: StockPricePoint | null = null;
    for (const p of prices) {
      const diff = (latestDate.getTime() - new Date(p.date).getTime()) / 86400000;
      if (diff >= 5 && diff <= 9) { best = p; break; }
    }
    if (!best) best = prices.length > 5 ? prices[prices.length - 6] : null;
    if (!best || best.close === 0) return null;
    return ((latest.close - best.close) / best.close) * 100;
  });

  /** 28-day price return percentage (computed from price history). */
  readonly priceReturn28d = computed<number | null>(() => {
    const prices = this.priceHistory();
    if (prices.length < 10) return null;
    const latest = prices[prices.length - 1];
    const latestDate = new Date(latest.date);
    let best: StockPricePoint | null = null;
    for (const p of prices) {
      const diff = (latestDate.getTime() - new Date(p.date).getTime()) / 86400000;
      if (diff >= 25 && diff <= 31) { best = p; break; }
    }
    if (!best) best = prices.length > 20 ? prices[prices.length - 21] : null;
    if (!best || best.close === 0) return null;
    return ((latest.close - best.close) / best.close) * 100;
  });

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
  readonly convictionScore  = computed(() => this.stock()?.meta?.convictionScore ?? null);
  readonly momentumDimScore = computed(() =>
    this.scoreDimensions().find(d => d.order === 0)?.score ?? null);
  readonly fundamentalScore = computed(() =>
    this.scoreDimensions().find(d => d.weight > 1.5 && d.order > 4)?.score ?? null);

  // ── Chart data ──────────────────────────────────────────────────────────────
  readonly consensusHistory     = computed<ConsensusHistoryPoint[]>(() => this.stock()?.consensusHistory ?? []);
  readonly insiderTransactions  = computed<InsiderTransactionPoint[]>(() => this.stock()?.insiderTransactions ?? []);
  readonly analystRatings       = computed<AnalystRating[]>(() => this.stock()?.analystRatings ?? []);
  readonly analystPtSeries      = computed<AnalystPtSeriesPoint[]>(() => this.stock()?.analystPtSeries ?? []);
  readonly zacksRankHistory     = computed<RatingHistoryPoint[]>(() => this.stock()?.zacksRankHistory ?? []);
  readonly smartScoreHistory    = computed<RatingHistoryPoint[]>(() => this.stock()?.smartScoreHistory ?? []);
  readonly peHistory            = computed<RatingHistoryPoint[]>(() => this.stock()?.peHistory ?? []);
  readonly peChartMax           = computed(() => {
    const pts = this.peHistory().filter(p => p.value != null);
    if (pts.length === 0) return 60;
    const max = Math.max(...pts.map(p => p.value!));
    return Math.max(30, Math.ceil(max / 10) * 10 + 10); // round up to next 10, min 30
  });
  readonly shortInterestHistory = computed<RatingHistoryPoint[]>(() => this.stock()?.shortInterestHistory ?? []);
  readonly dividendYieldHistory = computed<RatingHistoryPoint[]>(() => this.stock()?.dividendYieldHistory ?? []);
  readonly aiScoreHistory       = computed(() => this.stock()?.aiScoreHistory ?? []);
  readonly analystCountHistory  = computed(() => this.stock()?.analystCountHistory ?? []);
  readonly sentimentHistory     = computed(() => this.stock()?.sentimentHistory ?? []);

  /** Mini-trend: AI scores (composite, financial, technical, valuation). */
  readonly aiScoreTrend = computed<MiniTrendInput>(() => {
    const pts = this.aiScoreHistory();
    return {
      dates: pts.map(p => p.date),
      series: [
        { label: 'AI', color: '#80cbc4', values: pts.map(p => p.aiScore) },
        { label: 'Financial', color: '#a5d6a7', values: pts.map(p => p.aiFinancial) },
        { label: 'Technical', color: '#90caf9', values: pts.map(p => p.aiTechnical) },
        { label: 'Valuation', color: '#ce93d8', values: pts.map(p => p.aiValuation) },
      ],
    };
  });

  /** Mini-trend: Analyst B/H/S counts (all analysts). */
  readonly analystCountTrend = computed<MiniTrendInput>(() => {
    const pts = this.analystCountHistory();
    return {
      dates: pts.map(p => p.date),
      series: [
        { label: 'Buy', color: '#66bb6a', values: pts.map(p => p.buy) },
        { label: 'Hold', color: '#ffa726', values: pts.map(p => p.hold) },
        { label: 'Sell', color: '#ef5350', values: pts.map(p => p.sell) },
      ],
    };
  });

  /** Mini-trend: Best-analyst B/H/S counts. */
  readonly bestAnalystCountTrend = computed<MiniTrendInput>(() => {
    const pts = this.analystCountHistory();
    const hasBest = pts.some(p => p.bestBuy != null);
    if (!hasBest) return { dates: [], series: [] };
    return {
      dates: pts.map(p => p.date),
      series: [
        { label: 'Buy', color: '#66bb6a', values: pts.map(p => p.bestBuy) },
        { label: 'Hold', color: '#ffa726', values: pts.map(p => p.bestHold) },
        { label: 'Sell', color: '#ef5350', values: pts.map(p => p.bestSell) },
      ],
    };
  });

  /** Mini-trend: News sentiment + buzz ratio. */
  readonly sentimentTrend = computed<MiniTrendInput>(() => {
    const pts = this.sentimentHistory();
    return {
      dates: pts.map(p => p.date),
      series: [
        { label: 'Sentiment', color: '#4fc3f7', values: pts.map(p => p.sentimentScore) },
        { label: 'Buzz', color: '#ffab91', values: pts.map(p => p.buzzRatio) },
      ],
    };
  });

  /**
   * Quality-weighted analyst PT for each trading day in priceHistory.
   * Uses the backend-computed weekly series, interpolated to daily price dates.
   */
  readonly ptSeriesForPriceChart = computed<PtSeriesPoint[]>(() => {
    const series = this.analystPtSeries();
    if (series.length === 0) return [];

    // Build a lookup: for each price date, find the latest weekly snapshot
    return this.priceHistory()
      .map(p => {
        const pDate = p.date;
        // Find latest series point on or before this price date
        let best: AnalystPtSeriesPoint | null = null;
        for (const s of series) {
          if (s.weekStart <= pDate) best = s;
          else break;
        }
        if (!best || best.snapshot.weightedPt <= 0) return null;
        return { date: p.date, pt: best.snapshot.weightedPt };
      })
      .filter((p): p is PtSeriesPoint => p !== null);
  });
  readonly growthScore      = computed(() =>
    this.scoreDimensions().find(d => d.label.toLowerCase().includes('growth'))?.score ?? null);
  readonly sentimentScore   = computed(() =>
    this.scoreDimensions().find(d => d.label.toLowerCase().includes('smart') || d.label.toLowerCase().includes('sentiment'))?.score ?? null);
  readonly insiderScore     = computed(() =>
    this.scoreDimensions().find(d => d.label.toLowerCase().includes('insider'))?.score ?? null);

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
  readonly foundationVelocity  = computed(() => this.stock()?.meta?.foundationVelocity  ?? null);
  readonly opportunityVelocity = computed(() => this.stock()?.meta?.opportunityVelocity ?? null);

  /** Map pillar name → score for narrative badge display. */
  readonly pillarScoreMap = computed<Record<string, number | null>>(() => {
    const fp = this.fourPillar();
    if (!fp?.pillars?.length) return {};
    const map: Record<string, number | null> = {};
    for (const p of fp.pillars) {
      map[p.name.toLowerCase()] = p.score;
      map[p.label.toLowerCase()] = p.score;
    }
    return map;
  });

  /** Get pillar score for a narrative item's pillar tag. */
  pillarScoreFor(pillar: string | null): number | null {
    if (!pillar) return null;
    return this.pillarScoreMap()[pillar.toLowerCase()] ?? null;
  }

  readonly scoreHistory        = signal<ScoreHistoryPoint[]>([]);
  readonly scoreHistoryLoading = signal(false);

  // ── Collapsible panels ────────────────────────────────────────────────────
  private readonly _panels = signal<Record<string, boolean>>({
    diamond: false, squeeze: false, riser: false,
    strengths: true, position: false, alternatives: true, foundation: false, opportunity: false, providers: false,
  });

  togglePanel(key: string): void {
    this._panels.update(m => ({ ...m, [key]: !m[key] }));
  }

  isPanelOpen(key: string): boolean {
    if (key === 'position') return this.isOwned() || (this._panels()[key] ?? false);
    return this._panels()[key] ?? true;
  }

  // ── Narrative (four-pillar aware) ─────────────────────────────────────────
  readonly narrativeItems = computed(() => this.stock()?.narrative ?? []);
  readonly strengthPoints = computed(() => this.narrativeItems().filter(i => i.category === 'strength'));
  readonly concernPoints  = computed(() => this.narrativeItems().filter(i => i.category === 'concern'));
  readonly catalystPoints = computed(() => this.narrativeItems().filter(i => i.category === 'catalyst'));
  readonly metricPoints   = computed(() => this.narrativeItems().filter(i => i.category === 'metric'));
  readonly sellSignalPoints = computed(() => this.narrativeItems().filter(i => i.category === 'sell_signal'));
  readonly warningPoints  = computed(() => this.narrativeItems().filter(i => i.severity === 'negative'));

  // ── Breakout Signals ──────────────────────────────────────────────────────
  readonly breakoutSignals = computed(() => {
    const s = this.stock();
    if (!s) return [];
    return s.breakoutSignalDetails ?? [];
  });

  readonly breakoutActiveCount = computed(() => this.breakoutSignals().filter(s => s.active).length);

  /** Narrative items for a specific pillar. */
  narrativeForPillar(pillar: string): StockNarrativeItem[] {
    return this.narrativeItems().filter(i => i.pillar === pillar);
  }

  readonly drugPipeline = computed(() => this.stock()?.drugPipeline ?? []);
  readonly hasDrugPipeline = computed(() => this.drugPipeline().length > 0);

  /** Human-readable stage label for display in the pipeline table. */
  stageLabelOf(stage: string): string {
    const map: Record<string, string> = {
      phase1: 'Phase 1', phase2: 'Phase 2', phase3: 'Phase 3',
      approved: 'Approved', discontinued: 'Discontinued',
      preclinical: 'Pre-clinical',
    };
    return map[stage.toLowerCase()] ?? stage;
  }

  // ── Paired dimension bars (sorted by sub-score count for balanced layout) ─
  readonly pairedDimensions = computed<[ScoreDimension, ScoreDimension | null][]>(() => {
    const dims = this.scoreDimensions();
    const sorted = [...dims].sort((a, b) => (b.subScores?.length ?? 0) - (a.subScores?.length ?? 0));
    const pairs: [ScoreDimension, ScoreDimension | null][] = [];
    for (let i = 0; i < sorted.length; i += 2)
      pairs.push([sorted[i], sorted[i + 1] ?? null]);
    return pairs;
  });

  readonly foundationPairedDimensions = computed<[ScoreDimension, ScoreDimension | null][]>(() => {
    const dims = this.foundationDimensions();
    const sorted = [...dims].sort((a, b) => (b.subScores?.length ?? 0) - (a.subScores?.length ?? 0));
    const pairs: [ScoreDimension, ScoreDimension | null][] = [];
    for (let i = 0; i < sorted.length; i += 2)
      pairs.push([sorted[i], sorted[i + 1] ?? null]);
    return pairs;
  });

  readonly opportunityPairedDimensions = computed<[ScoreDimension, ScoreDimension | null][]>(() => {
    const dims = this.opportunityDimensions();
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

  /** Pre-computed by the backend — matches scoring-engine penalty thresholds exactly. */
  readonly shortInterestChipClass = computed(() => this.stock()?.meta?.shortInterestCssClass ?? '');
  readonly shortInterestTooltip   = computed(() => this.stock()?.meta?.shortInterestTooltip  ?? '');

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
    this.loadDetail();
    this.loadPriceHistory(90);
    this.loadRate();
  }

  /** Re-sync Zacks + TipRanks + prices for this symbol, then reload the detail page. */
  renewData(): void {
    const sym = this.symbol();
    this.isRenewing.set(true);
    const zacks$     = this.syncSvc.syncZacksBySymbol(sym);
    const tipRanks$  = this.syncSvc.syncTipRanksBySymbol(sym);
    const prices$    = this.syncSvc.syncPricesBySymbol(sym);
    import('rxjs').then(({ forkJoin }) => {
      forkJoin([zacks$, tipRanks$, prices$])
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => { this.isRenewing.set(false); this.loadDetail(); },
          error: () => { this.isRenewing.set(false); this.loadDetail(); },
        });
    });
  }

  private loadDetail(): void {
    this.loading.set(true);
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
  }

  // ── Portfolio ─────────────────────────────────────────────────────────────

  loadPortfolio(): void {
    const stockId = this.stock()?.stockId;
    if (stockId == null) return;
    this.portfolioLoading.set(true);
    this.portfolioSvc.getPositionById(stockId, this.usdEurRate() ?? undefined)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: p => {
          this.portfolio.set(p);
          this.portfolioLoading.set(false);
          if (p && (p.position.netShares ?? 0) > 0) this.loadSwitchCandidates();
        },
        error: () => { this.portfolio.set(null); this.portfolioLoading.set(false); },
      });
  }

  private loadSwitchCandidates(): void {
    this.switchLoading.set(true);
    this.portfolioSvc.getSwitchOpportunities()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: all => {
          const sym = this.symbol().toUpperCase();
          this.switchCandidates.set(all.find(r => r.heldSymbol.toUpperCase() === sym) ?? null);
          this.switchLoading.set(false);
        },
        error: () => this.switchLoading.set(false),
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

  pillarScoreClass(score: number | null): string {
    if (score == null) return 'pillar-score--na';
    if (score >= 70) return 'pillar-score--strong';
    if (score >= 50) return 'pillar-score--good';
    if (score >= 30) return 'pillar-score--weak';
    return 'pillar-score--poor';
  }

  pillarBarClass(score: number | null): string {
    if (score == null) return 'leaf-fill--na';
    if (score >= 70) return 'leaf-fill--strong';
    if (score >= 50) return 'leaf-fill--good';
    if (score >= 30) return 'leaf-fill--weak';
    return 'leaf-fill--poor';
  }
}
