import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { StockPricePoint } from '../../../core/models/stock-detail.model';

// ── Layout constants ──────────────────────────────────────────────────────────
const L = 60,  R = 88,  T = 16;
const W = 800, CW = W - L - R;       // CW = 652 — chart area width

const PH           = 190;             // price area height
const PRICE_BOTTOM = T + PH;          // 206
const VOL_GAP      = 8;
const VOL_TOP      = PRICE_BOTTOM + VOL_GAP;   // 214
const VH           = 50;              // volume area height
const VOL_BOTTOM   = VOL_TOP + VH;    // 264
const BASE_H       = VOL_BOTTOM + 28; // 292 — total height before score panel

const SCORE_GAP      = 16;
const SCORE_HEADER_H = 20;
const SCORE_ROW_H    = 22;

// ── Exported types ────────────────────────────────────────────────────────────
export interface ScoreBarItem { label: string; value: number | null; }

// ── Internal types ────────────────────────────────────────────────────────────
interface GridLine { y: number; label: string; }
interface RefLine  { y: number; label: string; color: string; dashed: boolean; }
interface XLabel   { x: number; label: string; }
interface Candle   {
  cx: number; x: number; w: number;
  highY: number; lowY: number;
  bodyY: number; bodyH: number;
  color: string;
}
interface VolBar   { x: number; w: number; y: number; h: number; color: string; }
interface ChartData {
  gridLines:    GridLine[];
  refLines:     RefLine[];
  xLabels:      XLabel[];
  candles:      Candle[];
  volBars:      VolBar[];
  ptPath:       string | null;
  simplePtPath: string | null;
}

/** Input shape for a cumulative analyst PT time series (one point per trading day). */
export interface PtSeriesPoint { date: string; pt: number; }

// ── Helpers ───────────────────────────────────────────────────────────────────
function toPriceY(v: number, yMin: number, yMax: number): number {
  return T + (1 - (v - yMin) / (yMax - yMin)) * PH;
}
function toX(i: number, n: number): number {
  return L + (n <= 1 ? 0 : (i / (n - 1)) * CW);
}
function niceRange(values: number[]): [number, number] {
  if (values.length === 0) return [0, 1];
  const lo = Math.min(...values);
  const hi = Math.max(...values);
  const pad = (hi - lo) * 0.05 || lo * 0.02 || 1;
  return [lo - pad, hi + pad];
}
function fmtDate(iso: string): string {
  return new Date(iso).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
}
function smoothPath(pts: { x: number; y: number }[]): string {
  if (pts.length < 2) return pts.length === 1 ? `M${pts[0].x},${pts[0].y}` : '';
  let d = `M${pts[0].x},${pts[0].y}`;
  for (let i = 1; i < pts.length; i++) {
    const p = pts[i - 1], c = pts[i];
    const cx = (p.x + c.x) / 2;
    d += ` C${cx},${p.y} ${cx},${c.y} ${c.x},${c.y}`;
  }
  return d;
}
function scoreColor(v: number | null): string {
  if (v == null) return '#424242';
  if (v >= 75)   return '#69f0ae';
  if (v >= 60)   return '#80deea';
  if (v >= 45)   return '#ffd740';
  if (v >= 30)   return '#ff6d00';
  return '#f44336';
}

@Component({
  selector: 'bm-price-chart',
  standalone: true,
  imports: [DecimalPipe],
  template: `
    @if (chart().candles.length > 0) {
      <svg [attr.viewBox]="'0 0 800 ' + viewH()" xmlns="http://www.w3.org/2000/svg" class="chart">
        <defs>
          <clipPath id="bmChartClip">
            <rect x="60" y="16" width="652" height="190"/>
          </clipPath>
          <clipPath id="bmVolClip">
            <rect x="60" y="214" width="652" height="50"/>
          </clipPath>
        </defs>

        <!-- ── Price grid lines ── -->
        @for (g of chart().gridLines; track g.y) {
          <line [attr.x1]="60" [attr.y1]="g.y" [attr.x2]="712" [attr.y2]="g.y"
                stroke="#2e2e2e" stroke-width="1"/>
          <text [attr.x]="54" [attr.y]="g.y + 4" text-anchor="end" font-size="10" fill="#78909c">
            {{ g.label }}
          </text>
        }

        <!-- ── Reference lines (SMAs, target, expected) ── -->
        @for (r of chart().refLines; track r.label) {
          <line [attr.x1]="60" [attr.y1]="r.y" [attr.x2]="712" [attr.y2]="r.y"
                [attr.stroke]="r.color" stroke-width="1.5"
                [attr.stroke-dasharray]="r.dashed ? '6,4' : ''"
                opacity="0.9"/>
          <text [attr.x]="718" [attr.y]="r.y + 4" [attr.fill]="r.color"
                font-size="9.5" font-weight="600">{{ r.label }}</text>
        }

        <!-- ── Candlestick wicks ── -->
        @for (c of chart().candles; track c.cx) {
          <line [attr.x1]="c.cx" [attr.y1]="c.highY" [attr.x2]="c.cx" [attr.y2]="c.lowY"
                [attr.stroke]="c.color" stroke-width="1" clip-path="url(#bmChartClip)"/>
        }

        <!-- ── Candlestick bodies ── -->
        @for (c of chart().candles; track c.cx) {
          <rect [attr.x]="c.x" [attr.y]="c.bodyY" [attr.width]="c.w" [attr.height]="c.bodyH"
                [attr.fill]="c.color" clip-path="url(#bmChartClip)"/>
        }

        <!-- ── Simple (unweighted) analyst PT line — dashed purple ── -->
        @if (chart().simplePtPath) {
          <path [attr.d]="chart().simplePtPath" fill="none" stroke="#ce93d8" stroke-width="1.5"
                stroke-dasharray="5 3" opacity="0.55" clip-path="url(#bmChartClip)"/>
        }

        <!-- ── Weighted analyst PT line — solid cyan ── -->
        @if (chart().ptPath) {
          <path [attr.d]="chart().ptPath" fill="none" stroke="#80deea" stroke-width="2"
                opacity="0.85" clip-path="url(#bmChartClip)"/>
        }

        <!-- ── Price axes ── -->
        <line x1="60" y1="16" x2="60" y2="206" stroke="#424242" stroke-width="1"/>
        <line x1="60" y1="206" x2="712" y2="206" stroke="#424242" stroke-width="1"/>

        <!-- ── Volume area ── -->
        <line x1="60" y1="214" x2="60" y2="264" stroke="#424242" stroke-width="1"/>
        <line x1="60" y1="264" x2="712" y2="264" stroke="#424242" stroke-width="1"/>
        <text x="54" y="244" text-anchor="end" font-size="9" fill="#546e7a">Vol</text>

        @for (v of chart().volBars; track v.x) {
          <rect [attr.x]="v.x" [attr.y]="v.y" [attr.width]="v.w" [attr.height]="v.h"
                [attr.fill]="v.color" opacity="0.45" clip-path="url(#bmVolClip)"/>
        }

        <!-- ── X-axis date labels ── -->
        @for (xl of chart().xLabels; track xl.x) {
          <text [attr.x]="xl.x" y="282" text-anchor="middle" font-size="10" fill="#78909c">
            {{ xl.label }}
          </text>
        }

        <!-- ── Score panel ── -->
        @if (showScores() && scores().length > 0) {
          <line x1="60" y1="298" x2="712" y2="298" stroke="#2e2e2e" stroke-width="1"/>
          <text x="60" y="316" font-size="11" fill="#78909c" font-weight="600" letter-spacing="0.5">SCORES</text>
          @for (item of scores(); track item.label; let i = $index) {
            <rect x="60" [attr.y]="339 + i * 22 - 13" width="652" height="18"
                  fill="#252525" rx="2"/>
            <text x="62" [attr.y]="339 + i * 22"
                  font-size="10" fill="#90a4ae">{{ item.label }}</text>
            <rect [attr.x]="164" [attr.y]="339 + i * 22 - 9" width="544" height="16"
                  fill="#1a1a1a" rx="3"/>
            @if (item.value != null) {
              <rect [attr.x]="164" [attr.y]="339 + i * 22 - 9"
                    [attr.width]="(item.value / 100) * 544"
                    height="16"
                    [attr.fill]="scoreColor(item.value)"
                    rx="3" opacity="0.85"/>
            }
            <text [attr.x]="714" [attr.y]="339 + i * 22"
                  [attr.fill]="scoreColor(item.value)"
                  font-size="10" font-weight="600" text-anchor="start">
              {{ item.value != null ? (item.value | number:'1.0-1') : '–' }}
            </text>
          }
        }

        <!-- ── Legend ── -->
        <rect x="62" y="18" width="10" height="3" fill="#69f0ae" rx="1"/>
        <text x="76" y="24" font-size="9" fill="#78909c">Close ▲</text>
        <rect x="114" y="18" width="10" height="3" fill="#f44336" rx="1"/>
        <text x="128" y="24" font-size="9" fill="#78909c">Close ▼</text>
        @if (sma21() != null) {
          <line x1="170" y1="20" x2="180" y2="20" stroke="#69f0ae" stroke-width="1.5" stroke-dasharray="4,3"/>
          <text x="184" y="24" font-size="9" fill="#78909c">SMA21</text>
        }
        @if (sma50() != null) {
          <line x1="226" y1="20" x2="236" y2="20" stroke="#ffd740" stroke-width="1.5" stroke-dasharray="4,3"/>
          <text x="240" y="24" font-size="9" fill="#78909c">SMA50</text>
        }
        @if (sma200() != null) {
          <line x1="282" y1="20" x2="292" y2="20" stroke="#ff6d00" stroke-width="1.5" stroke-dasharray="4,3"/>
          <text x="296" y="24" font-size="9" fill="#78909c">SMA200</text>
        }
        @if (chart().simplePtPath) {
          <line x1="342" y1="20" x2="352" y2="20" stroke="#ce93d8" stroke-width="1.5" stroke-dasharray="4,3"/>
          <text x="356" y="24" font-size="9" fill="#78909c">Avg PT</text>
        }
        @if (chart().ptPath) {
          <line x1="398" y1="20" x2="408" y2="20" stroke="#80deea" stroke-width="2"/>
          <text x="412" y="24" font-size="9" fill="#78909c">Wtd PT</text>
        }
      </svg>
    } @else {
      <div class="no-data">No price history available</div>
    }
  `,
  styles: [
    `:host { display: block; }`,
    `.chart { width: 100%; height: auto; display: block; }`,
    `.no-data { text-align: center; color: #78909c; padding: 2rem 0; font-size: 0.9rem; }`,
  ],
})
export class PriceChartComponent {
  readonly prices        = input<StockPricePoint[]>([]);
  readonly sma21         = input<number | null>(null);
  readonly sma50         = input<number | null>(null);
  readonly sma200        = input<number | null>(null);
  /**
   * Cumulative quality-weighted analyst PT series aligned to the price history.
   * One entry per trading day; replaces the old static allPt / bestPt lines.
   */
  readonly ptSeries       = input<PtSeriesPoint[]>([]);
  readonly simplePtSeries = input<PtSeriesPoint[]>([]);
  readonly scores         = input<ScoreBarItem[]>([]);
  readonly showScores    = input(false);

  readonly scoreColor = scoreColor;

  readonly viewH = computed(() => {
    if (!this.showScores() || this.scores().length === 0) return BASE_H;
    return BASE_H + SCORE_GAP + SCORE_HEADER_H + this.scores().length * SCORE_ROW_H + 10;
  });

  readonly chart = computed<ChartData>(() => {
    const pts = this.prices();
    const n = pts.length;

    if (n === 0) {
      return { gridLines: [], refLines: [], xLabels: [], candles: [], volBars: [], ptPath: null, simplePtPath: null };
    }

    // Price Y range: include OHLC extremes, SMAs, and both PT series
    const ptMap = new Map(this.ptSeries().map(p => [p.date, p.pt]));
    const simplePtMap = new Map(this.simplePtSeries().map(p => [p.date, p.pt]));
    const ptNumbers = pts.map(p => ptMap.get(p.date)).filter((v): v is number => v != null);
    const simplePtNumbers = pts.map(p => simplePtMap.get(p.date)).filter((v): v is number => v != null);
    const refVals = [this.sma21(), this.sma50(), this.sma200(), ...ptNumbers, ...simplePtNumbers]
      .filter((v): v is number => v != null);
    const [yMin, yMax] = niceRange([...pts.flatMap(p => [p.high, p.low]), ...refVals]);

    const spacing = CW / n;
    const bodyW = Math.min(Math.max(spacing * 0.7, 2), 16);

    // Candlesticks
    const candles: Candle[] = pts.map((p, i) => {
      const cx     = toX(i, n);
      const highY  = toPriceY(p.high,  yMin, yMax);
      const lowY   = toPriceY(p.low,   yMin, yMax);
      const openY  = toPriceY(p.open,  yMin, yMax);
      const closeY = toPriceY(p.close, yMin, yMax);
      const bull   = p.close >= p.open;
      return {
        cx, x: cx - bodyW / 2, w: bodyW,
        highY, lowY,
        bodyY: Math.min(openY, closeY),
        bodyH: Math.max(Math.abs(closeY - openY), 1),
        color: bull ? '#69f0ae' : '#f44336',
      };
    });

    // Volume bars
    const maxVol = Math.max(...pts.map(p => p.volume ?? 0), 1);
    const volBars: VolBar[] = pts
      .map((p, i): VolBar | null => {
        if ((p.volume ?? 0) <= 0) return null;
        const cx   = toX(i, n);
        const barH = Math.max(((p.volume ?? 0) / maxVol) * VH, 1);
        return {
          x: cx - bodyW / 2, w: bodyW,
          y: VOL_BOTTOM - barH, h: barH,
          color: p.close >= p.open ? '#69f0ae' : '#f44336',
        };
      })
      .filter((v): v is VolBar => v !== null);

    // 5 horizontal price grid lines
    const gridLines: GridLine[] = Array.from({ length: 5 }, (_, i) => {
      const frac = i / 4;
      return {
        y:     +(T + (1 - frac) * PH).toFixed(1),
        label: (yMin + frac * (yMax - yMin)).toFixed(2),
      };
    });

    // Reference lines: SMAs only (PT is now a dynamic line, not a horizontal)
    const refLines: RefLine[] = (
      [
        { v: this.sma200(), label: 'SMA200', color: '#ff6d00', dashed: true },
        { v: this.sma50(),  label: 'SMA50',  color: '#ffd740', dashed: true },
        { v: this.sma21(),  label: 'SMA21',  color: '#69f0ae', dashed: true },
      ] as { v: number | null; label: string; color: string; dashed: boolean }[]
    )
      .filter(r => r.v != null && r.v >= yMin && r.v <= yMax)
      .map(r => ({
        y:     +toPriceY(r.v!, yMin, yMax).toFixed(1),
        label: r.label,
        color: r.color,
        dashed: r.dashed,
      }));

    // Weighted analyst PT path
    const ptPoints: { x: number; y: number }[] = [];
    pts.forEach((p, i) => {
      const v = ptMap.get(p.date);
      if (v != null) ptPoints.push({ x: toX(i, n), y: toPriceY(v, yMin, yMax) });
    });
    const ptPath = ptPoints.length >= 2 ? smoothPath(ptPoints) : null;

    // Simple (unweighted) analyst PT path
    const simplePtPoints: { x: number; y: number }[] = [];
    pts.forEach((p, i) => {
      const v = simplePtMap.get(p.date);
      if (v != null) simplePtPoints.push({ x: toX(i, n), y: toPriceY(v, yMin, yMax) });
    });
    const simplePtPath = simplePtPoints.length >= 2 ? smoothPath(simplePtPoints) : null;

    // 6 evenly-spaced date labels
    const labelCount = Math.min(6, n);
    const xLabels: XLabel[] = Array.from({ length: labelCount }, (_, i) => {
      const idx = Math.round((i / Math.max(labelCount - 1, 1)) * (n - 1));
      return { x: +toX(idx, n).toFixed(1), label: fmtDate(pts[idx].date) };
    });

    return { gridLines, refLines, xLabels, candles, volBars, ptPath, simplePtPath };
  });
}
