import { Component, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatIconModule } from '@angular/material/icon';
import { ScoreBadgeComponent } from '../score-badge/score-badge.component';
import { StockSummary } from '../../../core/models/stock-summary.model';
import { adviceClass } from '../../score-meta';

// ── Signal definitions ─────────────────────────────────────────────────────
//
// All signals are non-price. A signal "fires" when it improved vs the prior
// weekly snapshot (i.e. since the Monday of the previous week, which is when
// backend snapshots are taken).
//
// Weights are based on leaf quintile evidence and signal independence:
//   - SmartScore  25% — strongest non-price predictor (11.8% 12w spread, N=158K)
//   - ZacksRank   20% — earnings-revision driven, independent of price (7.6% 12w)
//   - ScoreDelta  18% — overall model score velocity, cross-signal composite
//   - TopAnalyst  14% — star analyst buy/upgrade, recency-weighted
//   - HedgeFund   10% — 13F accumulation (lagging but confirming)
//   - Insider     13% — insider buy cluster (strongest non-price conviction signal)
//
// Price penalty: if 7d price return > 15%, the market has already reacted —
// discount the surge score by up to 40% to surface stocks still ahead of the move.

export interface SurgeSignalDef {
  key: string;
  label: string;
  shortLabel: string;
  tooltip: string;
  weight: number;
  /** Returns normalised current value 0-100; null if data missing. */
  getValue: (s: StockSummary) => number | null;
  /** True when the signal improved meaningfully since last week's snapshot. */
  isActive: (s: StockSummary) => boolean;
  /** Returns the raw delta string for the badge (e.g. "+2", "1→8"). Null if no prior. */
  getDeltaLabel: (s: StockSummary) => string | null;
}

export const SURGE_SIGNALS: SurgeSignalDef[] = [
  {
    key: 'smartScore',
    label: 'SmartScore',
    shortLabel: 'Smart',
    tooltip: 'TipRanks SmartScore (1–10). Fires when score rose vs prior weekly snapshot. Strongest non-price predictor: +11.8% 12w spread, N=158K, 100% monotonic.',
    weight: 0.25,
    getValue: s => s.smartScore != null ? (s.smartScore - 1) / 9 * 100 : null,
    isActive: s => s.smartScore != null && s.smartScorePrior != null && s.smartScore > s.smartScorePrior,
    getDeltaLabel: s => s.smartScore != null && s.smartScorePrior != null && s.smartScore !== s.smartScorePrior
      ? `${s.smartScorePrior}→${s.smartScore}`
      : null,
  },
  {
    key: 'zacksRank',
    label: 'Zacks Rank',
    shortLabel: 'Zacks',
    tooltip: 'Zacks Rank 1–5 (1=Strong Buy). Fires when rank improved (lower number) vs prior snapshot. Earnings-revision driven, independent of price.',
    weight: 0.20,
    getValue: s => s.zacksRank != null ? (5 - s.zacksRank) / 4 * 100 : null,
    isActive: s => s.zacksRank != null && s.zacksRankPrior != null && s.zacksRank < s.zacksRankPrior,
    getDeltaLabel: s => s.zacksRank != null && s.zacksRankPrior != null && s.zacksRank !== s.zacksRankPrior
      ? `${s.zacksRankPrior}→${s.zacksRank}`
      : null,
  },
  {
    key: 'scoreVelocity',
    label: 'Score Δ7d',
    shortLabel: 'ScoreΔ',
    tooltip: 'Overall model score velocity over 7 days. Fires when score rose > 2 points. Cross-pillar composite — captures non-price sub-pillar improvements.',
    weight: 0.18,
    getValue: s => {
      const v = s.scoreVelocity7d;
      if (v == null) return null;
      // Map [-20, +20] → [0, 100] centred at 50
      return Math.max(0, Math.min(100, 50 + v * 2.5));
    },
    isActive: s => (s.scoreVelocity7d ?? 0) > 2,
    getDeltaLabel: s => s.scoreVelocity7d != null
      ? `${s.scoreVelocity7d > 0 ? '+' : ''}${s.scoreVelocity7d.toFixed(1)}`
      : null,
  },
  {
    key: 'insider',
    label: 'Insider Buy',
    shortLabel: 'Insider',
    tooltip: 'Insider accumulation: ≥3 buy transactions, zero sells in 90 days. Binary signal — insiders buying with no offsetting sells is the strongest conviction signal available.',
    weight: 0.13,
    getValue: s => s.isInsiderAccumulating ? 85 : (s.scores.insiderBuyCount3M != null && s.scores.insiderBuyCount3M > 0 ? 40 : 0),
    isActive: s => s.isInsiderAccumulating,
    getDeltaLabel: s => s.isInsiderAccumulating && s.scores.insiderBuyCount3M != null
      ? `${s.scores.insiderBuyCount3M}× buy`
      : null,
  },
  {
    key: 'topAnalyst',
    label: 'Top Analyst',
    shortLabel: 'Analyst',
    tooltip: 'At least one top-rated analyst issued a Buy within the last 90 days. Quality-gated — only analysts with ≥60% success rate qualify.',
    weight: 0.14,
    getValue: s => s.isTopAnalystPick ? 80 : (s.scores.analystConvictionScore ?? null),
    isActive: s => s.isTopAnalystPick,
    getDeltaLabel: s => s.isTopAnalystPick ? '★ active' : null,
  },
  {
    key: 'hedgeFund',
    label: 'HF Accu.',
    shortLabel: 'HedgeF',
    tooltip: 'Hedge funds net accumulating (13F-based holder count rising). Lagging by ~45 days but confirms institutional conviction.',
    weight: 0.10,
    getValue: s => s.scores.investmentProfile.hedgeFundAccumulating ? 70 : 30,
    isActive: s => s.scores.investmentProfile.hedgeFundAccumulating,
    getDeltaLabel: s => s.scores.investmentProfile.hedgeFundAccumulating ? '▲ accu.' : null,
  },
];

// ── Surge computation ──────────────────────────────────────────────────────

export interface SurgeBar {
  signal: SurgeSignalDef;
  value: number | null;
  isActive: boolean;
  deltaLabel: string | null;
  /** Weighted contribution to surge score (0–weight). */
  contribution: number;
}

export interface SignalSurgeEntry {
  stock: StockSummary;
  surgeScore: number;
  activeSignalCount: number;
  pricePenaltyPct: number;
  bars: SurgeBar[];
}

export function computeSignalSurge(stocks: StockSummary[], topN = 20): SignalSurgeEntry[] {
  return stocks
    .map(stock => {
      const bars: SurgeBar[] = SURGE_SIGNALS.map(sig => {
        const value = sig.getValue(stock);
        const active = sig.isActive(stock);
        const contribution = active && value != null ? (value / 100) * sig.weight : 0;
        return {
          signal: sig,
          value,
          isActive: active,
          deltaLabel: sig.getDeltaLabel(stock),
          contribution,
        };
      });

      const activeCount  = bars.filter(b => b.isActive).length;
      const rawSurge     = bars.reduce((acc, b) => acc + b.contribution, 0);

      // Price penalty: market has already moved → discount signals that may be stale
      const p7d = stock.priceReturn7d ?? 0;
      const penaltyPct = p7d > 15 ? Math.min(0.40, (p7d - 15) * 0.02) : 0;
      const surgeScore  = rawSurge * (1 - penaltyPct) * 100;

      return { stock, surgeScore, activeSignalCount: activeCount, pricePenaltyPct: penaltyPct, bars };
    })
    .filter(e => e.activeSignalCount >= 2 && e.surgeScore > 0)
    .sort((a, b) => b.surgeScore - a.surgeScore)
    .slice(0, topN);
}

// ── Component ──────────────────────────────────────────────────────────────

@Component({
  selector: 'bm-signal-surge-picks',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule, MatIconModule, ScoreBadgeComponent],
  templateUrl: './signal-surge-picks.component.html',
  styleUrl: './signal-surge-picks.component.scss',
})
export class SignalSurgePicksComponent {
  readonly entries   = input.required<SignalSurgeEntry[]>();
  readonly stockClick = output<string>();

  readonly adviceClass = adviceClass;

  barClass(value: number | null, active: boolean): string {
    if (value == null) return 'bar--null';
    if (!active)       return 'bar--inactive';
    if (value >= 70)   return 'bar--high';
    if (value >= 45)   return 'bar--mid';
    return 'bar--low';
  }

  surgeScoreTooltip(entry: SignalSurgeEntry): string {
    let t = `Signal Surge Score — ${entry.activeSignalCount} of ${entry.bars.length} non-price signals fired this week`;
    if (entry.pricePenaltyPct > 0) {
      t += ` · price already moved, penalty applied (${Math.round(entry.pricePenaltyPct * 100)}%)`;
    }
    return t;
  }

  barTooltip(bar: SurgeBar): string {
    let t = bar.signal.tooltip;
    if (bar.deltaLabel != null) t += `\n\nChange: ${bar.deltaLabel}`;
    if (bar.value != null)      t += `\nCurrent: ${Math.round(bar.value)}/100`;
    return t;
  }

  navigate(symbol: string, event: Event): void {
    event.stopPropagation();
    this.stockClick.emit(symbol);
  }
}
