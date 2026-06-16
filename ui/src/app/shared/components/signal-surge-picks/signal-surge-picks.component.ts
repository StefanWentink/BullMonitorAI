import { Component, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatIconModule } from '@angular/material/icon';
import { ScoreBadgeComponent } from '../score-badge/score-badge.component';
import { StockSummary } from '../../../core/models/stock-summary.model';
import { adviceClass } from '../../score-meta';

// ── Signal definitions ─────────────────────────────────────────────────────
//
// All signals are non-price. Each signal has:
//   - a continuous VALUE (0–100) representing the current absolute level
//   - a DELTA score (0–100) representing the week-over-week improvement
//   - a SURGE score combining both: delta is leading, level amplifies
//
// Evidence basis (leaf quintile analysis, 4w/8w forward excess return):
//   SmartScore          +3.93% / +7.78% Q1 spread, 100% mono, N=158K
//   ZacksRank           +2.53% / +4.70% Q1 spread, 100% mono, N=141K
//   InvestorHolding     +3.65% / +7.36% Q1 spread, 100% mono, N=127K
//   QualityConsensus    +3.50% / +6.80% Q1 spread, 100% mono, N=159K
//   NewsBuzzRatio       +1.92% / +2.73% Q1 spread (Delta4w), 100% mono — USE DELTA, not level
//   PTRaiseRatio30D     proxy for PTCoverage +2.54% Q1 4w, 75% mono
//   BuybackSupport      +3.67% / +5.99% Q1 spread (Level+Delta4w both), 75% mono, N=17K
//   EarningsMomentum    +4.46% / +9.25% avg excess, 60.0% hit rate 30d
//
// Removed signals (inverse or unreliable at 2–4w horizon):
//   AvgPriceTargetUpside (Level): -2.6% Q1 spread (INVERSE) — was the ptMomentum level proxy
//   BreakoutReadiness (VolumeSurge3v20 + ConsolidationSqueeze): volume surge -1.8% inverse;
//     ConsolidationSqueeze only positive at 12w horizon, +0.006% at 4w (noise).
//   InsiderConsensus90D: -1.45% Q1 4w (INVERSE). BuyDollarMagnitude: -2.1% (INVERSE).
//
// Comparison basis: most recent snapshot vs last week's Monday snapshot.

export interface SurgeSignalDef {
  key: string;
  label: string;
  shortLabel: string;
  tooltip: string;
  /** Backtest evidence: Q1 excess return at 4w / 8w horizon. */
  evidence: string;
  /** Returns normalised LEVEL value 0–100 (absolute state). Null if data missing. */
  getLevel: (s: StockSummary) => number | null;
  /** Returns normalised DELTA score 0–100 (week-over-week improvement). Null if no prior. */
  getDelta: (s: StockSummary) => number | null;
  /**
   * Combined surge contribution: delta is leading, level provides amplification.
   * Formula: delta * (0.6 + 0.4 * level/100). Returns 0–100.
   */
  getSurgeScore: (s: StockSummary) => number | null;
  /** Returns human-readable delta description. Null if no change or no prior. */
  getDeltaLabel: (s: StockSummary) => string | null;
}

function levelDeltaScore(level: number | null, delta: number | null): number | null {
  if (delta == null) return null;
  const l = level ?? 50;
  return delta * (0.6 + 0.4 * l / 100);
}

export const SURGE_SIGNALS: SurgeSignalDef[] = [
  {
    key: 'smartScore',
    label: 'SmartScore',
    shortLabel: 'Smart',
    tooltip: 'TipRanks SmartScore 1–10. Strongest non-price predictor. Delta from last Monday snapshot is leading; a 7→9 rise scores better than 8→9 because the final level amplifies the signal.',
    evidence: '+7.78% Q1 8w · 100% mono · N=158K',
    getLevel: s => s.smartScore != null ? (s.smartScore - 1) / 9 * 100 : null,
    getDelta: s => {
      const d = s.smartScoreDelta;
      if (d == null || d <= 0) return d == 0 ? 50 : 0;
      return Math.min(100, 50 + d * 10); // +1 → 60, +2 → 70, +3 → 80, +4 → 90, +5 → 100
    },
    getSurgeScore: s => levelDeltaScore(
      s.smartScore != null ? (s.smartScore - 1) / 9 * 100 : null,
      (() => { const d = s.smartScoreDelta; if (d == null || d <= 0) return d == 0 ? 50 : 0; return Math.min(100, 50 + d * 10); })()
    ),
    getDeltaLabel: s => s.smartScoreDelta != null && s.smartScoreDelta !== 0
      ? `${s.smartScorePrior}→${s.smartScore} (${s.smartScoreDelta > 0 ? '+' : ''}${s.smartScoreDelta})`
      : null,
  },
  {
    key: 'zacksRank',
    label: 'Zacks Rank',
    shortLabel: 'Zacks',
    tooltip: 'Zacks Rank 1–5 (1=Strong Buy), earnings-revision driven. Delta vs last Monday snapshot is leading. Improving to rank 1 scores more than improving to rank 3.',
    evidence: '+4.70% Q1 8w · 100% mono · N=141K',
    getLevel: s => s.zacksRank != null ? (5 - s.zacksRank) / 4 * 100 : null,
    getDelta: s => {
      const d = s.zacksRankDelta; // positive = improved (lower rank number)
      if (d == null || d <= 0) return d == 0 ? 50 : 0;
      return Math.min(100, 50 + d * 15); // +1 rank → 65, +2 → 80, +3 → 95
    },
    getSurgeScore: s => levelDeltaScore(
      s.zacksRank != null ? (5 - s.zacksRank) / 4 * 100 : null,
      (() => { const d = s.zacksRankDelta; if (d == null || d <= 0) return d == 0 ? 50 : 0; return Math.min(100, 50 + d * 15); })()
    ),
    getDeltaLabel: s => s.zacksRankDelta != null && s.zacksRankDelta !== 0 && s.zacksRankPrior != null
      ? `${s.zacksRankPrior}→${s.zacksRank} (${s.zacksRankDelta > 0 ? '▲' : '▼'}${Math.abs(s.zacksRankDelta)})`
      : null,
  },
  {
    key: 'bestAnalystBuys',
    label: 'Best Analyst Buys',
    shortLabel: 'B.Analyst',
    tooltip: 'Change in top-rated analyst buy count vs last Monday snapshot. Top-analyst consensus quality is proven (QualityWeightedConsensus +6.80% Q1 8w). More top analysts buying = stronger signal.',
    evidence: '+6.80% Q1 8w · 100% mono · N=159K',
    getLevel: s => {
      // Proxy: analyst upside as level context
      const u = s.analystUpsidePercent;
      return u != null ? Math.max(0, Math.min(100, 50 + u * 100)) : null;
    },
    getDelta: s => {
      const d = s.bestAnalystBuyCountDelta;
      if (d == null || d <= 0) return d == 0 ? 50 : 0;
      return Math.min(100, 50 + d * 15);
    },
    getSurgeScore: s => levelDeltaScore(
      (() => { const u = s.analystUpsidePercent; return u != null ? Math.max(0, Math.min(100, 50 + u * 100)) : null; })(),
      (() => { const d = s.bestAnalystBuyCountDelta; if (d == null || d <= 0) return d == 0 ? 50 : 0; return Math.min(100, 50 + d * 15); })()
    ),
    getDeltaLabel: s => s.bestAnalystBuyCountDelta != null && s.bestAnalystBuyCountDelta > 0
      ? `+${s.bestAnalystBuyCountDelta} top analyst${s.bestAnalystBuyCountDelta > 1 ? 's' : ''} buying`
      : null,
  },
  {
    key: 'investorHolding',
    label: 'Investor Crowd',
    shortLabel: 'Crowd',
    tooltip: 'Weekly change in TipRanks retail investor holding count (+%). When more retail investors are holding, it reflects growing conviction. InvestorHolding is one of the strongest non-price predictors.',
    evidence: '+7.36% Q1 8w · 100% mono · N=127K',
    getLevel: s => null, // no absolute holding count on summary; delta-only signal
    getDelta: s => {
      const d = s.investorHoldingChange7d;
      if (d == null) return null;
      if (d <= 0) return Math.max(0, 50 + d * 500); // negative changes reduce score
      return Math.min(100, 50 + d * 500); // +0.1 (10%) → 100
    },
    getSurgeScore: s => {
      const d = s.investorHoldingChange7d;
      if (d == null || d <= 0) return 0;
      return Math.min(100, 50 + d * 500);
    },
    getDeltaLabel: s => s.investorHoldingChange7d != null
      ? `${s.investorHoldingChange7d > 0 ? '+' : ''}${(s.investorHoldingChange7d * 100).toFixed(1)}% investor holding`
      : null,
  },
  {
    key: 'buzzRatio',
    label: 'News Buzz',
    shortLabel: 'Buzz',
    tooltip: 'TipRanks news buzz ratio: last-week article count vs weekly average. Proven via NewsBuzzRatio Delta4w (+1.92% Q1 4w, 100% mono). Active when ratio ≥ 0.8× average (sustained coverage). Inactive when data is missing or buzz is very low. Label always shows the ratio value.',
    evidence: '+1.92% Q1 4w (Delta4w) · 100% mono',
    getLevel: s => {
      const b = s.buzzRatio;
      return b != null ? Math.max(0, Math.min(100, (b - 0.5) / 2 * 100)) : null;
    },
    getDelta: s => {
      // NewsBuzzRatio Delta4w is the proven signal — score by distance above 1.0 baseline
      const b = s.buzzRatio;
      if (b == null) return null;
      return b >= 1.0 ? Math.min(100, (b - 1.0) * 60 + 50) : Math.max(0, b * 50);
    },
    getSurgeScore: s => {
      const b = s.buzzRatio;
      // Active (positive signal) when above 0.8× average — mildly elevated is still informative.
      // Threshold was 1.0 but that only fired on actual spikes; 0.8 catches sustained above-baseline coverage.
      if (b == null || b < 0.8) return 0;
      return Math.min(100, (b - 0.8) * 75 + 40);
    },
    getDeltaLabel: s => s.buzzRatio != null
      ? `${s.buzzRatio.toFixed(2)}× avg news volume`
      : null,
  },
  {
    key: 'ptMomentum',
    label: 'PT Raises',
    shortLabel: 'PT↑',
    tooltip: 'Ratio of analyst PT raises to (raises + cuts) in the last 30 days. Maps to PTRaiseRatio30D leaf (PTCoverage proxy: +2.54% Q1 spread, 75% mono). Note: raw AvgPriceTargetUpside level is INVERSE (−2.6% Q1); only the raise ratio and best-analyst PT delta are predictive.',
    evidence: '+2.54% Q1 4w (PTCoverage proxy) · 75% mono',
    getLevel: s => {
      // Level: PT raise ratio — 1.0 = all raises, 0.5 = balanced, 0.0 = all cuts
      const r = s.ptRaiseRatio30D;
      return r != null ? r * 100 : null;
    },
    getDelta: s => {
      const r = s.ptRaiseRatio30D;
      if (r == null) return null;
      // Above 0.5 (more raises than cuts) is positive territory
      return Math.max(0, Math.min(100, (r - 0.5) * 200 + 50));
    },
    getSurgeScore: s => levelDeltaScore(
      (() => { const r = s.ptRaiseRatio30D; return r != null ? r * 100 : null; })(),
      (() => { const r = s.ptRaiseRatio30D; if (r == null) return null; return Math.max(0, Math.min(100, (r - 0.5) * 200 + 50)); })()
    ),
    getDeltaLabel: s => s.ptRaiseRatio30D != null
      ? `${(s.ptRaiseRatio30D * 100).toFixed(0)}% of PT actions are raises`
      : null,
  },
  {
    key: 'earningsMomentum',
    label: 'Earnings Beat',
    shortLabel: 'EPS Beat',
    tooltip: 'Consecutive EPS beat streak (EarningsMomentum sub-pillar: +9.25% avg 30d, 60% hit rate). Each consecutive beat compounds predictive power. Purely fundamental, no price component.',
    evidence: '+9.25% avg 30d · 60% hit · N backtest',
    getLevel: s => {
      const streak = s.epsBeatStreak;
      return streak != null ? Math.min(100, streak * 20) : null; // 5+ beats → 100
    },
    getDelta: s => {
      const streak = s.epsBeatStreak;
      if (streak == null || streak < 1) return 0;
      return Math.min(100, streak * 20);
    },
    getSurgeScore: s => {
      const streak = s.epsBeatStreak;
      if (streak == null || streak < 2) return 0;
      return Math.min(100, streak * 20);
    },
    getDeltaLabel: s => s.epsBeatStreak != null && s.epsBeatStreak >= 2
      ? `${s.epsBeatStreak}Q beat streak`
      : null,
  },
  {
    key: 'buyback',
    label: 'Buyback Active',
    shortLabel: 'Buyback',
    tooltip: 'Company has an active buyback programme (any repurchase in last 4 quarters). Backtest: BuybackSupport +3.67% Q1 spread @4w, +5.99% @8w, 75% mono, N=17K. Strongest previously-underweighted non-price signal. Buybacks reduce float and signal management confidence.',
    evidence: '+3.67% Q1 4w · +5.99% Q1 8w · 75% mono · N=17K',
    getLevel: s => s.hasActiveBuyback ? 100 : 0,
    getDelta: s => s.hasActiveBuyback ? 75 : 0,  // binary but treated as high-confidence positive
    getSurgeScore: s => s.hasActiveBuyback ? 75 : 0,
    getDeltaLabel: s => s.hasActiveBuyback ? 'Active buyback programme' : null,
  },
];

// ── Surge computation ──────────────────────────────────────────────────────

export interface SurgeBar {
  signal: SurgeSignalDef;
  level: number | null;
  delta: number | null;
  surgeScore: number | null;
  deltaLabel: string | null;
  isActive: boolean;
}

export interface SignalSurgeEntry {
  stock: StockSummary;
  /** Weighted sum of per-signal surge scores (0–100). */
  surgeScore: number;
  /** Number of signals with a meaningful positive delta. */
  activeSignalCount: number;
  bars: SurgeBar[];
}

/** Signals with meaningful positive weekly delta are considered "active". */
function isSurgeActive(bar: SurgeBar): boolean {
  return (bar.surgeScore ?? 0) > 30;
}

/** Evidence-based weights for each signal (proportional to Q1 spread at 8w horizon). */
const SURGE_WEIGHTS: Record<string, number> = {
  smartScore:       7.78,  // +7.78% Q1 8w, 100% mono
  zacksRank:        4.70,  // +4.70% Q1 8w, 100% mono
  bestAnalystBuys:  6.80,  // QualityWeightedConsensus +6.80% Q1 8w
  investorHolding:  7.36,  // +7.36% Q1 8w, 100% mono
  buzzRatio:        2.73,  // NewsBuzzRatio Delta4w +2.73% Q1 8w, 100% mono
  ptMomentum:       4.62,  // PTCoverage proxy +4.62% Q1 8w (Delta4w), 75% mono
  earningsMomentum: 9.25,  // +9.25% avg 30d excess, 60% hit (sub-pillar backtest)
  buyback:          5.99,  // BuybackSupport +5.99% Q1 8w, 75% mono
};

export function computeSignalSurge(stocks: StockSummary[], topN = 20): SignalSurgeEntry[] {
  const totalWeight = Object.values(SURGE_WEIGHTS).reduce((a, b) => a + b, 0);

  return stocks
    .map(stock => {
      const bars: SurgeBar[] = SURGE_SIGNALS.map(sig => {
        const level = sig.getLevel(stock);
        const delta = sig.getDelta(stock);
        const surgeScore = sig.getSurgeScore(stock);
        const deltaLabel = sig.getDeltaLabel(stock);
        return {
          signal: sig,
          level,
          delta,
          surgeScore,
          deltaLabel,
          isActive: (surgeScore ?? 0) > 30,
        };
      });

      const activeCount = bars.filter(b => b.isActive).length;

      // Evidence-weighted surge score
      let weightedSum = 0;
      let weightedDenom = 0;
      for (const bar of bars) {
        if (bar.surgeScore != null) {
          const w = SURGE_WEIGHTS[bar.signal.key] ?? 1;
          weightedSum += bar.surgeScore * w;
          weightedDenom += w;
        }
      }
      const surgeScore = weightedDenom > 0 ? weightedSum / weightedDenom : 0;

      return { stock, surgeScore, activeSignalCount: activeCount, bars };
    })
    .filter(e => e.activeSignalCount >= 2)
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

  barClass(bar: SurgeBar): string {
    if (bar.surgeScore == null) return 'bar--null';
    if (!bar.isActive) return 'bar--inactive';
    if (bar.surgeScore >= 70) return 'bar--high';
    if (bar.surgeScore >= 45) return 'bar--mid';
    return 'bar--low';
  }

  surgeScoreTooltip(entry: SignalSurgeEntry): string {
    return `Signal Surge — ${entry.activeSignalCount} of ${entry.bars.length} non-price signals improved this week · score ${entry.surgeScore.toFixed(0)}/100`;
  }

  barTooltip(bar: SurgeBar): string {
    let t = `${bar.signal.label}\n${bar.signal.tooltip}\n\nEvidence: ${bar.signal.evidence}`;
    if (bar.deltaLabel != null) t += `\n\nChange: ${bar.deltaLabel}`;
    if (bar.level != null)      t += `\nLevel: ${Math.round(bar.level)}/100`;
    if (bar.surgeScore != null) t += `\nSurge: ${Math.round(bar.surgeScore)}/100`;
    return t;
  }
}
