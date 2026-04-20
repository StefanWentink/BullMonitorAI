import { Component, input, computed, signal, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe, SlicePipe } from '@angular/common';
import { AnalystRating, StockPricePoint } from '../../../core/models/stock-detail.model';

interface PtPoint {
  weekKey: string;
  x: number;   // date-based SVG X position
  simplePt: number;
  weightedPt: number;
}

interface AnalystDot {
  x: number; y: number;
  color: string; dotR: number;
  firm: string | null; analyst: string | null;
  pt: number; prevPt: number | null;
  rating: string; date: string;
  successRate: number | null; avgReturn: number | null; action: string | null;
  isRaise: boolean | null;
  /** 0–100 analyst quality score (SR × AR combined formula). */
  qualityScore: number;
  /** Contribution weight at today — drives dot size after normalisation. */
  weight: number;
}

interface GridLine { y: number; label: string; }
interface XLabel   { x: number; label: string; }

// SVG layout (values baked in template: W=720, H=200, L=60, R=16, T=16)
const W = 720, H = 200, L = 60, R = 16, T = 16;
const TOTAL_H = T + H + 28; // 244: PT panel + x-labels

/** Map a newRating string to a 0–100 score for dot colour. */
function ratingScore(r: string): number | null {
  const s = r.toLowerCase().trim();
  if (s.includes('strong buy'))  return 90;
  if (s === 'buy' || s === 'outperform' || s === 'overweight') return 70;
  if (s === 'hold' || s === 'neutral' || s === 'equal-weight' || s === 'market perform') return 50;
  if (s === 'sell' || s === 'underperform' || s === 'underweight') return 25;
  if (s.includes('strong sell')) return 10;
  return null;
}

/** Color-code a rating score into green/amber/red. */
function ratingColor(score: number): string {
  if (score >= 70) return '#66bb6a';   // buy  → green
  if (score >= 50) return '#ffa726';   // hold → amber
  return '#ef5350';                    // sell → red
}

const CW = W - L - R;        // 644
const BOTTOM = T + H;         // 216

function ptY(price: number, minP: number, range: number): number {
  if (range === 0) return T + H / 2;
  return BOTTOM - ((price - minP) / range) * H;
}

function smoothPath(pts: { x: number; y: number }[]): string {
  if (pts.length < 2) return pts.length === 1 ? 'M' + pts[0].x + ',' + pts[0].y : '';
  let d = 'M' + pts[0].x + ',' + pts[0].y;
  for (let i = 1; i < pts.length; i++) {
    const p = pts[i - 1], c = pts[i];
    const cx = (p.x + c.x) / 2;
    d += ' C' + cx + ',' + p.y + ' ' + cx + ',' + c.y + ' ' + c.x + ',' + c.y;
  }
  return d;
}

/**
 * Computes analyst quality 0–100 from success rate (SR) and average return (AR),
 * both stored as fractions (e.g. 0.9 = 90 %, 0.15 = 15 %).
 *
 * Two independent weight components are multiplied and normalised to 0–100:
 *
 *   SR weight  = (SR + 0.05)^2.5 + 0.1
 *               → SR=0.5 → 0.32 · SR=0.75 → 0.67 · SR=0.9 → 0.98 · SR=1.0 → 1.23
 *
 *   AR weight  = (((AR/2)^0.25 + 0.1) − 0.25) × 2   [clamped to 0 for AR ≤ ~0.001]
 *               → AR=0 → 0 (negative, clamped) · AR=0.1 → 0.65 · AR=0.5 → 1.11 · AR=1.0 → 1.38 · AR=1.5 → 1.56
 *
 *   Combined   = srWeight × arWeight / 1.920 × 100
 *               (1.920 = theoretical max at SR=1.0, AR=1.5)
 *
 * Representative outputs:
 *   SR=1.0 / AR=1.0 → 88  |  SR=1.0 / AR=0.1 → 41  |  SR=1.0 / AR=0 → 0
 *   SR=0.9 / AR=1.0 → 70  |  SR=0.75 / AR=1.0 → 48  |  SR=0.5 / AR=1.0 → 23
 */
function analystQualityScore(sr: number, ar: number): number {
  const srClamped = Math.max(0, Math.min(1, sr));
  const arPos     = Math.max(0, ar);

  const srWeight = Math.pow(srClamped + 0.05, 2.5) + 0.1;
  const arWeight = Math.max(0, ((Math.pow(arPos / 2, 0.25) + 0.1) - 0.25) * 2);

  const maxCombined = 1.920;
  return Math.max(0, Math.min(100, srWeight * arWeight / maxCombined * 100));
}

/** Quality factor 0–1 used as the weight multiplier for the analyst's PT contribution. */
function qualityFactor(r: AnalystRating): number {
  return analystQualityScore(r.analystSuccessRate ?? 0.5, r.analystAvgReturn ?? 0) / 100;
}

/** Analyst weight = quality factor × exponential time decay (6-month halflife). */
function analystWeight(r: AnalystRating, refDate: Date): number {
  const ms = refDate.getTime() - new Date(r.ratingDate).getTime();
  const monthsOld = Math.max(0, ms / (1000 * 60 * 60 * 24 * 30.44));
  return qualityFactor(r) * Math.exp(-monthsOld / 6);
}

@Component({
  selector: 'bm-analyst-pt-chart',
  standalone: true,
  imports: [DecimalPipe, SlicePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './analyst-pt-chart.component.html',
  styleUrl: './analyst-pt-chart.component.scss',
})
export class AnalystPtChartComponent {
  readonly ratings      = input<AnalystRating[]>([]);
  readonly price        = input<number | null>(null);
  readonly priceHistory = input<StockPricePoint[]>([]);

  readonly svgWidth  = W;
  readonly svgHeight = TOTAL_H; // 382: PT panel + rating panel + labels

  readonly hasData = computed(() => this.ratings().filter(r => r.priceTarget != null).length >= 2);

  /** Hover state for the tooltip: dot + fixed-position pixel coords. */
  readonly hovered = signal<{ dot: AnalystDot; left: number; top: number } | null>(null);

  onDotEnter(dot: AnalystDot, event: MouseEvent): void {
    this.hovered.set({ dot, left: (event as MouseEvent).clientX + 14, top: (event as MouseEvent).clientY - 10 });
  }
  onDotLeave(): void { this.hovered.set(null); }

  /** Date range across all ratings, always extended to today for correct line terminus. */
  private readonly dateRange = computed(() => {
    const rs = this.ratings().filter(r => r.ratingDate);
    const todayT = Date.now();
    if (rs.length === 0) return { min: todayT - 1, span: 1 };
    const times = rs.map(r => new Date(r.ratingDate).getTime());
    const minT = Math.min(...times);
    // max is always today so the line always reaches the right edge
    const span = Math.max(todayT - minT, 1);
    // Pad 2 % on the left so the oldest dot isn't glued to the Y axis
    const pad = span * 0.02;
    return { min: minT - pad, span: span + pad };
  });

  private dateToX(dateStr: string): number {
    const dr = this.dateRange();
    return L + ((new Date(dateStr).getTime() - dr.min) / dr.span) * CW;
  }

  private readonly series = computed<PtPoint[]>(() => {
    const allRatings = this.ratings().filter(r => r.ratingDate);
    if (allRatings.length === 0) return [];

    const HARD_EXPIRY_MS = 548 * 24 * 60 * 60 * 1000; // 18 months

    /** ISO date of the Sunday starting the week that contains `d`. */
    const weekOf = (d: Date): string => {
      const dt = new Date(d); dt.setHours(0, 0, 0, 0);
      dt.setDate(dt.getDate() - dt.getDay());
      return dt.toISOString().slice(0, 10);
    };

    // Collect all week keys from the earliest rating through today.
    const today = new Date(); today.setHours(0, 0, 0, 0);
    const earliest = allRatings.reduce<Date>((m, r) => {
      const d = new Date(r.ratingDate); return d < m ? d : m;
    }, new Date(allRatings[0].ratingDate));

    const weeks: string[] = [];
    const cursor = new Date(weekOf(earliest));
    const todayWeek = weekOf(today);
    while (cursor.toISOString().slice(0, 10) <= todayWeek) {
      weeks.push(cursor.toISOString().slice(0, 10));
      cursor.setDate(cursor.getDate() + 7);
    }

    return weeks.map(wk => {
      // Reference point = Wednesday of this week (mid-week proxy for the weekly consensus)
      const wkRef = new Date(wk + 'T00:00:00');
      wkRef.setDate(wkRef.getDate() + 3);
      const wkEndMs = wkRef.getTime();
      const wkHardExpiryMs = wkEndMs - HARD_EXPIRY_MS;

      // Ratings that existed at this week and have not yet hard-expired AT this week.
      // This is the key fix: weights are computed relative to wkRef, not today,
      // so early weeks show PTs at their then-current weighted value — not decayed to today.
      const ptRatings = allRatings.filter(r =>
        r.priceTarget != null &&
        new Date(r.ratingDate).getTime() <= wkEndMs &&
        new Date(r.ratingDate).getTime() >= wkHardExpiryMs
      );
      if (ptRatings.length === 0) return null;

      const simple = ptRatings.reduce((s, r) => s + r.priceTarget!, 0) / ptRatings.length;
      const totalW = ptRatings.reduce((s, r) => s + analystWeight(r, wkRef), 0);
      const weighted = totalW > 0
        ? ptRatings.reduce((s, r) => s + r.priceTarget! * analystWeight(r, wkRef), 0) / totalW
        : simple;

      const x = this.dateToX(wk);
      return { weekKey: wk, x, simplePt: simple, weightedPt: weighted };
    }).filter((p): p is PtPoint => p !== null);
  });

  private readonly priceRange = computed(() => {
    const pts = this.series();
    const dotPts = this.ratings().filter(r => r.priceTarget != null).map(r => r.priceTarget!);
    if (pts.length === 0 && dotPts.length === 0) return { min: 0, range: 1 };
    const p = this.price();
    const priceCloses = this.priceHistory().map(h => h.close);
    const all = [...pts.flatMap(pt => [pt.simplePt, pt.weightedPt]), ...dotPts, ...priceCloses];
    if (p != null) all.push(p);
    const mn = Math.min(...all) * 0.95;
    const mx = Math.max(...all) * 1.05;
    return { min: mn, range: mx - mn };
  });

  /** Individual analyst event dots — each rating with a PT becomes one circle.
   *  Dot size = normalised analystWeight(today) so the currently-most-influential
   *  analysts have the biggest circles.  Sqrt scale keeps small differences visible.
   */
  readonly dots = computed<AnalystDot[]>(() => {
    const today = new Date();
    const { min, range } = this.priceRange();
    const ratingsWith = this.ratings().filter(r => r.priceTarget != null && r.ratingDate);

    // Compute today's weight for every dot so we can normalise dot size.
    const weights = ratingsWith.map(r => analystWeight(r, today));
    const maxW = Math.max(...weights, 0.001);

    return ratingsWith.map((r, i) => {
      const x = this.dateToX(r.ratingDate);
      const y = ptY(r.priceTarget!, min, range);
      const score = ratingScore(r.newRating) ?? 50;
      const color = ratingColor(score);
      const isRaise = r.previousPriceTarget != null
        ? r.priceTarget! > r.previousPriceTarget
        : null;

      // Sqrt-normalised weight → radius in [3.5, 10].
      // Sqrt keeps high-quality recent analysts noticeably larger than old/low-quality ones
      // without the top end completely dwarfing the rest.
      const normW = Math.sqrt(weights[i] / maxW);
      const dotR = 3.5 + normW * 6.5;

      return {
        x, y, color, dotR,
        firm: r.analystFirm ?? null,
        analyst: r.analystName ?? null,
        pt: r.priceTarget!,
        prevPt: r.previousPriceTarget ?? null,
        rating: r.newRating,
        date: r.ratingDate,
        successRate: r.analystSuccessRate ?? null,
        avgReturn: r.analystAvgReturn ?? null,
        action: r.action ?? null,
        isRaise,
        qualityScore: Math.round(analystQualityScore(r.analystSuccessRate ?? 0.5, r.analystAvgReturn ?? 0)),
        weight: weights[i],
      };
    });
  });

  readonly gridLines = computed<GridLine[]>(() => {
    const { min, range } = this.priceRange();
    const max = min + range;
    const step = Math.ceil((max - min) / 5 / 10) * 10 || 1;
    const start = Math.floor(min / step) * step;
    const lines: GridLine[] = [];
    for (let v = start; v <= max + step; v += step) {
      lines.push({ y: ptY(v, min, range), label: String(Math.round(v)) });
    }
    return lines;
  });

  readonly simpleLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    return smoothPath(pts.map(pt => ({ x: pt.x, y: ptY(pt.simplePt, min, range) })));
  });

  readonly weightedLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    return smoothPath(pts.map(pt => ({ x: pt.x, y: ptY(pt.weightedPt, min, range) })));
  });

  readonly currentPriceY = computed<number | null>(() => {
    const p = this.price();
    if (p == null) return null;
    const { min, range } = this.priceRange();
    return ptY(p, min, range);
  });

  /** Smooth path through priceHistory closes, mapped onto the analyst-chart date/price axes. */
  readonly priceLine = computed<string | null>(() => {
    const history = this.priceHistory();
    if (history.length < 2) return null;
    const { min, range } = this.priceRange();
    const pts = history.map(h => ({ x: this.dateToX(h.date), y: ptY(h.close, min, range) }));
    return smoothPath(pts);
  });

  readonly xLabels = computed<XLabel[]>(() => {
    const pts = this.series();
    if (pts.length === 0) return [];
    const n = pts.length;
    const step7 = Math.max(1, Math.floor(n / 6));
    const labels = pts
      .map((pt, i) => ({ pt, i }))
      .filter(({ i }) => i % step7 === 0)
      .map(({ pt }) => ({ x: pt.x, label: pt.weekKey.slice(5) }));
    // Always show today's date at the right edge
    const todayLabel = new Date().toISOString().slice(5, 10);
    const rightX = L + CW;
    if (!labels.some(l => l.label === todayLabel)) {
      labels.push({ x: rightX, label: todayLabel });
    }
    return labels;
  });
}
