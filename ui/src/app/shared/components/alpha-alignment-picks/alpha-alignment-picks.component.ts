import {
  Component, input, output, computed,
} from '@angular/core';
import { DecimalPipe, SlicePipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatIconModule } from '@angular/material/icon';
import { ScoreBadgeComponent } from '../score-badge/score-badge.component';
import { ScoreContributionBadgeComponent } from '../score-contribution-badge/score-contribution-badge.component';
import { StockSummary } from '../../../core/models/stock-summary.model';
import { adviceClass } from '../../score-meta';

// ── Signal definitions ─────────────────────────────────────────────────────
//
// Source: leaf_quintile_analysis.csv — 12-week forward excess return, all signals
// with Monotonicity = 100% and N ≥ 50 000 observations.
//
// Price-driven signals are discounted ×0.55 (backtest shows they pull scores
// together more than non-price signals and are partly coincident with each other).
//
// effectiveWeight = rawSpread (×0.55 if price) normalised to sum = 1.0.

export interface AlphaSignal {
  key: string;
  label: string;
  shortLabel: string;
  tooltip: string;
  /** Whether this is a price-momentum signal (discount factor applies). */
  isPriceSignal: boolean;
  /** Raw 12w Q1−Q5 spread from leaf analysis — used only for relative weighting. */
  rawSpread: number;
  /** Normalised weight used in alignment score (sums to 1.0 across all signals). */
  weight: number;
  /** Extract a 0–1 value from the StockSummary; null if data unavailable. */
  getValue: (s: StockSummary) => number | null;
}

function pillar(s: StockSummary, name: string): number | null {
  return s.scores.fourPillar?.pillars?.find(p => p.name === name)?.score ?? null;
}

// ── Raw signal list ────────────────────────────────────────────────────────
// getValue returns 0–100 to match pillar scores; bars show /100.

const RAW_SIGNALS: Omit<AlphaSignal, 'weight'>[] = [
  {
    key: 'momentum12m',
    label: 'Momentum 12M',
    shortLabel: 'Mom12M',
    tooltip: 'Momentum Ranking subpillar (RelativePositioning) — dominated by 12M price momentum. 12w spread +27.9%, 100% monotonic, N=159K.',
    isPriceSignal: true,
    rawSpread: 0.279,
    getValue: s => pillar(s, 'RelativePositioning'),
  },
  {
    key: 'perfYear',
    label: 'Perf Year',
    shortLabel: 'PerfYr',
    tooltip: 'Price Momentum subpillar (SignalMomentum) — multi-timeframe price performance anchored at 12M. 12w spread +27.9%, 100% monotonic.',
    isPriceSignal: true,
    rawSpread: 0.279,
    getValue: s => pillar(s, 'SignalMomentum'),
  },
  {
    key: 'priceVsSma200',
    label: 'vs SMA-200',
    shortLabel: 'SMA200',
    tooltip: 'Technical Position subpillar (CurrentSignal) — anchored by price vs SMA-200, which is the strongest single technical leaf. 12w spread +22.5%, 100% monotonic.',
    isPriceSignal: true,
    rawSpread: 0.225,
    getValue: s => pillar(s, 'CurrentSignal'),
  },
  {
    key: 'smartScore',
    label: 'SmartScore',
    shortLabel: 'Smart',
    tooltip: 'TipRanks SmartScore (composite 1–10). Non-price signal — independent validation of momentum by data aggregator. 12w spread +11.8%, 100% monotonic, N=158K.',
    isPriceSignal: false,
    rawSpread: 0.118,
    getValue: s => s.smartScore != null ? (s.smartScore - 1) / 9 * 100 : null,
  },
  {
    key: 'investorHolding',
    label: 'Investor Crowd',
    shortLabel: 'Crowd',
    tooltip: 'Investor crowd delta: 7-day change in TipRanks retail investor holding count. Strongest non-price leaf in InvestorCrowd sub-pillar. 12w spread +10.9%, 75% monotonic, N=126K.',
    isPriceSignal: false,
    rawSpread: 0.109,
    getValue: s => {
      // investorHoldingChange7d is a fraction (e.g. 0.05 = +5% change).
      // Map to 0-100: 0% change → 50, +5% → 100, -5% → 0. Capped at ±10%.
      const d = s.investorHoldingChange7d;
      if (d == null) return null;
      return Math.max(0, Math.min(100, 50 + d * 1000));
    },
  },
  {
    key: 'analystConsensus',
    label: 'Analyst Consensus',
    shortLabel: 'Analyst',
    tooltip: 'QualityWeightedConsensus leaf — analyst buy/hold/sell consensus weighted by analyst quality tier. 12w spread +10.5%, 100% monotonic, N=158K.',
    isPriceSignal: false,
    rawSpread: 0.105,
    getValue: s => s.scores.analystConvictionScore,
  },
  {
    key: 'zacksRank',
    label: 'Zacks Rank',
    shortLabel: 'Zacks',
    tooltip: 'ZacksRank (1=Strong Buy → 5=Strong Sell). Non-price, earnings-revision driven. 12w spread +7.6%, 75% monotonic, N=140K.',
    isPriceSignal: false,
    rawSpread: 0.076,
    getValue: s => s.zacksRank != null ? (5 - s.zacksRank) / 4 * 100 : null,
  },
];

// Compute normalised weights (price signals ×0.55 discount)
const PRICE_DISCOUNT = 0.55;
const adjustedSpreads = RAW_SIGNALS.map(s => s.rawSpread * (s.isPriceSignal ? PRICE_DISCOUNT : 1.0));
const totalAdjusted   = adjustedSpreads.reduce((a, b) => a + b, 0);

export const ALPHA_SIGNALS: AlphaSignal[] = RAW_SIGNALS.map((s, i) => ({
  ...s,
  weight: adjustedSpreads[i] / totalAdjusted,
}));

// ── Alpha Alignment score  ─────────────────────────────────────────────────

export interface AlphaAlignmentEntry {
  stock: StockSummary;
  alignmentScore: number;
  signalBars: { signal: AlphaSignal; value: number | null; weightedContribution: number }[];
}

export function computeAlphaAlignment(stocks: StockSummary[], topN = 20): AlphaAlignmentEntry[] {
  return stocks
    .map(stock => {
      let totalWeight = 0;
      let weightedSum = 0;
      const signalBars = ALPHA_SIGNALS.map(sig => {
        const raw = sig.getValue(stock);
        const value = raw != null ? Math.min(100, Math.max(0, raw)) : null;
        if (value != null) {
          weightedSum  += (value / 100) * sig.weight;
          totalWeight  += sig.weight;
        }
        return { signal: sig, value, weightedContribution: value != null ? (value / 100) * sig.weight : 0 };
      });

      // Coverage-penalise: missing signals reduce the score
      const coverage = totalWeight > 0 ? totalWeight : 0.001;
      const missingFraction = 1 - coverage;
      const coveragePenalty = Math.pow(missingFraction, 1.5);
      const alignmentScore = totalWeight > 0
        ? (weightedSum / coverage) * (1 - coveragePenalty) * 100
        : 0;

      return { stock, alignmentScore, signalBars };
    })
    .filter(e => e.alignmentScore > 0)
    .sort((a, b) => b.alignmentScore - a.alignmentScore)
    .slice(0, topN);
}

// ── Component ─────────────────────────────────────────────────────────────

@Component({
  selector: 'bm-alpha-alignment-picks',
  standalone: true,
  imports: [DecimalPipe, SlicePipe, MatTooltipModule, MatIconModule, ScoreBadgeComponent, ScoreContributionBadgeComponent],
  templateUrl: './alpha-alignment-picks.component.html',
  styleUrl: './alpha-alignment-picks.component.scss',
})
export class AlphaAlignmentPicksComponent {
  readonly entries = input.required<AlphaAlignmentEntry[]>();
  readonly stockClick = output<string>();

  readonly signals = ALPHA_SIGNALS;
  readonly adviceClass = adviceClass;
  readonly Math = Math;

  /** Bar fill colour: green above 60, amber 40-60, red below 40. */
  barClass(value: number | null): string {
    if (value == null) return 'bar--null';
    if (value >= 60)  return 'bar--high';
    if (value >= 40)  return 'bar--mid';
    return 'bar--low';
  }

  /** Whether this signal is price-driven (show discount badge). */
  isPriceSignal(sig: AlphaSignal): boolean {
    return sig.isPriceSignal;
  }

  navigate(symbol: string, event: Event): void {
    event.stopPropagation();
    this.stockClick.emit(symbol);
  }
}
