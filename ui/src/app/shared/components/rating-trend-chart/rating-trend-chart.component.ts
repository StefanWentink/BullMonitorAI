import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RatingHistoryPoint } from '../../../core/models/stock-detail.model';

interface Dot { x: number; y: number; value: number; date: string; }

const W = 400, H = 120, PL = 32, PR = 8, PT = 8, PB = 20;
const CW = W - PL - PR;
const CH = H - PT - PB;

@Component({
  selector: 'bm-rating-trend-chart',
  standalone: true,
  imports: [CommonModule, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="rtc-wrap">
      @if (chartData().dots.length > 1) {
        <svg [attr.viewBox]="'0 0 ' + svgW + ' ' + svgH" class="rtc-svg" preserveAspectRatio="xMidYMid meet">
          <!-- grid lines -->
          @for (g of chartData().gridLines; track g.y) {
            <line [attr.x1]="pl" [attr.x2]="svgW - pr" [attr.y1]="g.y" [attr.y2]="g.y"
                  stroke="rgba(255,255,255,.06)" stroke-width="1"/>
            <text [attr.x]="pl - 4" [attr.y]="g.y + 3" text-anchor="end"
                  fill="rgba(255,255,255,.3)" font-size="9">{{ g.label }}</text>
          }
          <!-- reference line -->
          @if (chartData().refLine; as ref) {
            <line [attr.x1]="pl" [attr.x2]="svgW - pr" [attr.y1]="ref.y" [attr.y2]="ref.y"
                  stroke="rgba(255,215,64,.4)" stroke-width="1" stroke-dasharray="4,3"/>
            <text [attr.x]="svgW - pr" [attr.y]="ref.y - 3" text-anchor="end"
                  fill="rgba(255,215,64,.6)" font-size="8">{{ ref.label }}</text>
          }
          @if (chartData().refLine2; as ref2) {
            <line [attr.x1]="pl" [attr.x2]="svgW - pr" [attr.y1]="ref2.y" [attr.y2]="ref2.y"
                  stroke="rgba(128,222,234,.4)" stroke-width="1" stroke-dasharray="3,4"/>
            <text [attr.x]="pl + 4" [attr.y]="ref2.y - 3" text-anchor="start"
                  fill="rgba(128,222,234,.6)" font-size="8">{{ ref2.label }}</text>
          }
          <!-- area -->
          <path [attr.d]="chartData().areaD" [attr.fill]="areaColor()" opacity=".15"/>
          <!-- line -->
          <path [attr.d]="chartData().lineD" [attr.stroke]="lineColor()" stroke-width="1.8"
                fill="none" stroke-linejoin="round"/>
          <!-- dots -->
          @for (dot of chartData().dots; track dot.date) {
            <circle [attr.cx]="dot.x" [attr.cy]="dot.y" r="3"
                    [attr.fill]="lineColor()"
                    [matTooltip]="dot.date + ': ' + dot.value"
                    matTooltipPosition="above"/>
          }
          <!-- latest value label -->
          @if (chartData().lastDot; as ld) {
            <text [attr.x]="ld.x + 5" [attr.y]="ld.y + 4"
                  [attr.fill]="lineColor()" font-size="10" font-weight="700">
              {{ ld.value | number:'1.0-1' }}
            </text>
          }
          <!-- x-axis labels -->
          @for (xl of chartData().xLabels; track xl.x) {
            <text [attr.x]="xl.x" [attr.y]="svgH - 4" text-anchor="middle"
                  fill="rgba(255,255,255,.3)" font-size="8">{{ xl.label }}</text>
          }
        </svg>
      } @else {
        <div class="rtc-empty">No data</div>
      }
    </div>
  `,
  styles: [`
    .rtc-wrap { width: 100%; }
    .rtc-svg  { width: 100%; display: block; overflow: visible; }
    .rtc-empty { font-size: 0.72rem; color: #546e7a; padding: 8px 0; }
  `],
})
export class RatingTrendChartComponent {
  readonly points  = input.required<RatingHistoryPoint[]>();
  readonly minVal  = input<number>(1);
  readonly maxVal  = input<number>(10);
  /** When true, lower values are "better" (e.g. Zacks rank). Used only for color tinting. */
  readonly invertColors = input<boolean>(false);
  /** When true, invert the Y-axis so lower values appear at the top (e.g. Zacks 1=top, 5=bottom). */
  readonly invertY = input<boolean>(false);
  /** Optional reference line value (e.g. market average P/E of 22). */
  readonly referenceValue = input<number | null>(null);
  /** Label for the reference line. */
  readonly referenceLabel = input<string | null>(null);
  /** Optional second reference line (e.g. sector average). */
  readonly referenceValue2 = input<number | null>(null);
  /** Label for the second reference line. */
  readonly referenceLabel2 = input<string | null>(null);

  readonly svgW = W;
  readonly svgH = H;
  readonly pl = PL;
  readonly pr = PR;

  readonly chartData = computed(() => {
    const pts = this.points().filter(p => p.value != null);
    if (pts.length < 2) return { dots: [], lineD: '', areaD: '', gridLines: [], xLabels: [], lastDot: null, refLine: null, refLine2: null };

    const lo = this.minVal(), hi = this.maxVal();
    const range = hi - lo || 1;
    const invert = this.invertY();

    const toX = (i: number) => PL + (i / (pts.length - 1)) * CW;
    const toY = (v: number) => invert
      ? PT + ((v - lo) / range) * CH   // inverted: low value = top
      : PT + CH - ((v - lo) / range) * CH;

    const dots: Dot[] = pts.map((p, i) => ({
      x: toX(i),
      y: toY(p.value!),
      value: p.value!,
      date: p.date.slice(0, 10),
    }));

    // smooth bezier path
    let lineD = `M${dots[0].x},${dots[0].y}`;
    for (let i = 1; i < dots.length; i++) {
      const cx = (dots[i - 1].x + dots[i].x) / 2;
      lineD += ` C${cx},${dots[i-1].y} ${cx},${dots[i].y} ${dots[i].x},${dots[i].y}`;
    }
    const bottom = PT + CH;
    const areaD = `${lineD} L${dots[dots.length-1].x},${bottom} L${dots[0].x},${bottom} Z`;

    // grid lines at min, mid, max
    const mid = (lo + hi) / 2;
    const gridLines = [
      { y: toY(hi),  label: hi.toFixed(0) },
      { y: toY(mid), label: mid.toFixed(0) },
      { y: toY(lo),  label: lo.toFixed(0) },
    ];

    // x-axis: pick ~3-4 evenly spaced labels
    const step = Math.max(1, Math.floor(dots.length / 4));
    const xLabels = dots
      .filter((_, i) => i === 0 || i === dots.length - 1 || i % step === 0)
      .map(d => ({ x: d.x, label: d.date.slice(5) }));  // MM-DD

    const lastDot = dots[dots.length - 1];

    // Reference line (e.g. market average P/E)
    const refVal = this.referenceValue();
    const refLabel = this.referenceLabel();
    const refLine = refVal != null && refVal >= lo && refVal <= hi
      ? { y: toY(refVal), label: `${refLabel ?? ''} ${refVal}` }
      : null;

    // Second reference line (e.g. sector average)
    const refVal2 = this.referenceValue2();
    const refLabel2 = this.referenceLabel2();
    const refLine2 = refVal2 != null && refVal2 >= lo && refVal2 <= hi
      ? { y: toY(refVal2), label: `${refLabel2 ?? ''} ${refVal2}` }
      : null;

    return { dots, lineD, areaD, gridLines, xLabels, lastDot, refLine, refLine2 };
  });

  readonly lineColor = computed(() => {
    const pts = this.points().filter(p => p.value != null);
    if (pts.length < 2) return '#546e7a';
    const first = pts[0].value!, last = pts[pts.length - 1].value!;
    const improved = this.invertColors() ? last < first : last > first;
    return improved ? '#66bb6a' : last === first ? '#90a4ae' : '#ef5350';
  });

  readonly areaColor = computed(() => this.lineColor());
}
