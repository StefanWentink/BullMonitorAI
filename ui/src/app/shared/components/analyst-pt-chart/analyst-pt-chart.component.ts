import { Component, input, computed, signal, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe, SlicePipe } from '@angular/common';
import { AnalystRating, AnalystPtSeriesPoint, StockPricePoint } from '../../../core/models/stock-detail.model';

interface PtPoint {
  weekKey: string;
  x: number;   // date-based SVG X position
  rawPt: number;
  weightedPt: number;
  topAnalystPt: number | null;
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

/** Maps a pre-computed 0–100 rating score to a CSS colour (presentation only). */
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
  readonly ptSeries     = input<AnalystPtSeriesPoint[]>([]);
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

  /** Fixed 90-day display window ending today — earlier PT data is used only for consensus seeding. */
  private readonly dateRange = computed(() => {
    const todayT = Date.now();
    const ninetyDaysMs = 90 * 24 * 60 * 60 * 1000;
    const minT = todayT - ninetyDaysMs;
    const pad = ninetyDaysMs * 0.02;
    return { min: minT - pad, span: ninetyDaysMs + pad };
  });

  private dateToX(dateStr: string): number {
    const dr = this.dateRange();
    return L + ((new Date(dateStr).getTime() - dr.min) / dr.span) * CW;
  }

  /**
   * Maps the backend-computed weekly PT series to SVG x-coordinates.
   * Points outside the 90-day display window are discarded — they were loaded
   * only to seed the consensus line from day one of the visible range.
   */
  private readonly series = computed<PtPoint[]>(() => {
    const dr = this.dateRange();
    const windowStart = dr.min;
    return this.ptSeries()
      .filter(p => new Date(p.weekStart).getTime() >= windowStart)
      .map(p => ({
        weekKey:    p.weekStart,
        x:          L + ((new Date(p.weekStart).getTime() - dr.min) / dr.span) * CW,
        rawPt:      p.snapshot.rawPt,
        weightedPt: p.snapshot.weightedPt,
        topAnalystPt: p.snapshot.topAnalystPt,
      }));
  });

  private readonly priceRange = computed(() => {
    const pts = this.series();
    const dotPts = this.ratings().filter(r => r.priceTarget != null).map(r => r.priceTarget!);
    if (pts.length === 0 && dotPts.length === 0) return { min: 0, range: 1 };
    const p = this.price();
    const priceCloses = this.priceHistory().map(h => h.close);
    const all = [...pts.flatMap(pt => [pt.rawPt, pt.weightedPt, ...(pt.topAnalystPt != null ? [pt.topAnalystPt] : [])]), ...dotPts, ...priceCloses];
    if (p != null) all.push(p);
    const mn = Math.min(...all) * 0.95;
    const mx = Math.max(...all) * 1.05;
    return { min: mn, range: mx - mn };
  });

  /**
   * Individual analyst event dots — each rating with a PT becomes one circle.
   * Dot size is normalised against the dataset max so the most-influential analysts
   * have the largest circles (sqrt scale keeps small differences visible).
   * All domain values (qualityScore, qualityWeight, isPtRaise, ratingScore) come
   * pre-computed from the backend; this computed only handles SVG geometry and
   * dataset-relative normalisation.
   */
  readonly dots = computed<AnalystDot[]>(() => {
    const { min, range } = this.priceRange();
    const windowStart = this.dateRange().min;
    const ratingsWith = this.ratings().filter(
      r => r.priceTarget != null && r.ratingDate &&
           new Date(r.ratingDate).getTime() >= windowStart);

    // Normalise weights against this dataset's max (presentation concern — dataset-relative).
    const maxW = Math.max(...ratingsWith.map(r => r.qualityWeight), 0.001);

    return ratingsWith.map(r => {
      const normW = Math.sqrt(r.qualityWeight / maxW);
      return {
        x:            this.dateToX(r.ratingDate),
        y:            ptY(r.priceTarget!, min, range),
        color:        ratingColor(r.ratingScore ?? 50),
        dotR:         3.5 + normW * 6.5,
        firm:         r.analystFirm ?? null,
        analyst:      r.analystName ?? null,
        pt:           r.priceTarget!,
        prevPt:       r.previousPriceTarget ?? null,
        rating:       r.newRating,
        date:         r.ratingDate,
        successRate:  r.successRate ?? null,
        avgReturn:    r.avgReturn ?? null,
        action:       r.action ?? null,
        isRaise:      r.isPtRaise ?? null,
        qualityScore: r.qualityScore,
        weight:       r.qualityWeight,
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

  readonly rawLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    return smoothPath(pts.map(pt => ({ x: pt.x, y: ptY(pt.rawPt, min, range) })));
  });

  readonly weightedLine = computed(() => {
    const pts = this.series();
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    return smoothPath(pts.map(pt => ({ x: pt.x, y: ptY(pt.weightedPt, min, range) })));
  });

  readonly topAnalystLine = computed(() => {
    const pts = this.series().filter(pt => pt.topAnalystPt != null);
    if (pts.length < 2) return null;
    const { min, range } = this.priceRange();
    return smoothPath(pts.map(pt => ({ x: pt.x, y: ptY(pt.topAnalystPt!, min, range) })));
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
