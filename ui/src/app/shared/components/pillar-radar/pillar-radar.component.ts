import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { FourPillarResult } from '../../../core/models/stock-detail.model';

/** A single axis on a radar chart. */
interface RadarAxis {
  label: string;
  shortLabel: string;
  value: number | null;
  tooltip: string;
}

/** Pre-computed SVG coordinates for one axis. */
interface RadarPoint {
  axis: RadarAxis;
  /** Structural (100%) position */
  mx: number; my: number;
  /** Score-scaled position (polygon vertex) */
  sx: number; sy: number;
  /** Label position */
  lx: number; ly: number;
  anchor: string;
  color: string;
}

const CX = 150, CY = 150, R = 110, LABEL_R = 135;

function toRad(deg: number) { return deg * Math.PI / 180; }

function pt(cx: number, cy: number, r: number, deg: number) {
  return { x: cx + r * Math.cos(toRad(deg - 90)), y: cy + r * Math.sin(toRad(deg - 90)) };
}

function scoreColor(v: number | null): string {
  if (v == null) return '#546e7a';
  if (v >= 75) return '#69f0ae';
  if (v >= 60) return '#80deea';
  if (v >= 45) return '#ffd740';
  if (v >= 30) return '#ff6d00';
  return '#ef5350';
}

function fillColor(v: number | null): string {
  if (v == null) return '#546e7a';
  if (v >= 70) return '#00e676';
  if (v >= 50) return '#29b6f6';
  if (v >= 35) return '#ffa726';
  return '#ef5350';
}

@Component({
  selector: 'bm-pillar-radar',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './pillar-radar.component.html',
  styleUrl: './pillar-radar.component.scss',
})
export class PillarRadarComponent {
  readonly fourPillar = input.required<FourPillarResult | null>();

  // ── Main radar: 4 pillars ──────────────────────────────────────────────────

  readonly mainAxes = computed<RadarAxis[]>(() => {
    const fp = this.fourPillar();
    return [
      { label: 'Foundation', shortLabel: 'FND', value: fp?.foundationScore ?? null, tooltip: 'Business quality floor — profitability, financial health, competitive position, quarterly momentum' },
      { label: 'Trajectory', shortLabel: 'TRJ', value: fp?.trajectoryScore ?? null, tooltip: 'Recognition engine — estimate revisions, earnings proof, institutional recognition, smart money' },
      { label: 'Timing', shortLabel: 'TMG', value: fp?.timingScore ?? null, tooltip: 'Fresh catalyst window — fresh catalysts, sentiment shift, price lag detection' },
      { label: 'Environment', shortLabel: 'ENV', value: fp?.environmentScore ?? null, tooltip: 'Market structure support — trend health, volume dynamics, risk level' },
    ];
  });

  readonly mainPoints = computed(() => this.computePoints(this.mainAxes()));
  readonly mainPolygon = computed(() => this.polygonString(this.mainPoints()));
  readonly mainFillColor = computed(() => fillColor(this.fourPillar()?.convictionScore ?? null));

  // ── Foundation breakdown radar (4 sub-pillars) ─────────────────────────────

  readonly foundationAxes = computed<RadarAxis[]>(() => {
    const fp = this.fourPillar();
    return [
      { label: 'Profitability', shortLabel: 'PRF', value: fp?.profitabilityScore ?? null, tooltip: 'Gross margin, net margin, ROE, operating margin' },
      { label: 'Financial Health', shortLabel: 'FIN', value: fp?.financialHealthScore ?? null, tooltip: 'Piotroski F-Score, debt trend, current ratio, interest coverage' },
      { label: 'Competitive Pos.', shortLabel: 'CMP', value: fp?.competitivePositionScore ?? null, tooltip: 'Gross margin trend, R&D intensity, SGA leverage, dilution rate' },
      { label: 'Quarterly Mom.', shortLabel: 'QTR', value: fp?.quarterlyMomentumScore ?? null, tooltip: 'Net margin slope, FCF trend, ROE trend, revenue growth acceleration' },
    ];
  });

  readonly foundationPoints = computed(() => this.computePoints(this.foundationAxes()));
  readonly foundationPolygon = computed(() => this.polygonString(this.foundationPoints()));
  readonly foundationColor = computed(() => fillColor(this.fourPillar()?.foundationScore ?? null));

  // ── Trajectory breakdown radar (4 sub-pillars) ─────────────────────────────

  readonly trajectoryAxes = computed<RadarAxis[]>(() => {
    const fp = this.fourPillar();
    return [
      { label: 'Estimate Rev.', shortLabel: 'EST', value: fp?.estimateRevisionsScore ?? null, tooltip: 'Zacks rank direction, EPS estimate revision, PT revision velocity' },
      { label: 'Earnings Proof', shortLabel: 'EPS', value: fp?.earningsProofScore ?? null, tooltip: 'EPS beat streak, revenue beat streak, surprise magnitude' },
      { label: 'Institutional', shortLabel: 'INS', value: fp?.institutionalRecognitionScore ?? null, tooltip: 'Hedge fund accumulation, institutional ownership change, investor flow' },
      { label: 'Smart Money', shortLabel: 'SMT', value: fp?.smartMoneyPositioningScore ?? null, tooltip: 'Best analyst ratio, insider cluster signal, options flow, short covering' },
    ];
  });

  readonly trajectoryPoints = computed(() => this.computePoints(this.trajectoryAxes()));
  readonly trajectoryPolygon = computed(() => this.polygonString(this.trajectoryPoints()));
  readonly trajectoryColor = computed(() => fillColor(this.fourPillar()?.trajectoryScore ?? null));

  // ── Timing breakdown radar (3 sub-pillars) ─────────────────────────────────

  readonly timingAxes = computed<RadarAxis[]>(() => {
    const fp = this.fourPillar();
    return [
      { label: 'Fresh Catalysts', shortLabel: 'CAT', value: fp?.freshCatalystsScore ?? null, tooltip: 'PT revision burst, recent insider buy, consensus drift acceleration, post-earnings surprise' },
      { label: 'Sentiment Shift', shortLabel: 'SNT', value: fp?.sentimentShiftScore ?? null, tooltip: 'News sentiment, blogger sentiment rising, SmartScore jump, analyst upgrade' },
      { label: 'Price Lag', shortLabel: 'LAG', value: fp?.priceLagDetectionScore ?? null, tooltip: 'Price vs PT gap widening, analyst upside expanding, institutional buying but price flat' },
    ];
  });

  readonly timingPoints = computed(() => this.computePoints(this.timingAxes()));
  readonly timingPolygon = computed(() => this.polygonString(this.timingPoints()));
  readonly timingColor = computed(() => fillColor(this.fourPillar()?.timingScore ?? null));

  // ── Environment breakdown radar (3 sub-pillars) ────────────────────────────

  readonly environmentAxes = computed<RadarAxis[]>(() => {
    const fp = this.fourPillar();
    return [
      { label: 'Trend Health', shortLabel: 'TRD', value: fp?.trendHealthScore ?? null, tooltip: 'RS Rating, SMA alignment, multi-frame return, 52W high proximity' },
      { label: 'Volume Dynamics', shortLabel: 'VOL', value: fp?.volumeDynamicsScore ?? null, tooltip: 'Relative volume on up days, distribution day count, short volume trend' },
      { label: 'Risk Level', shortLabel: 'RSK', value: fp?.riskLevelScore ?? null, tooltip: 'RSI zone scoring, overextension signals, proximity to 52W high, volatility regime' },
    ];
  });

  readonly environmentPoints = computed(() => this.computePoints(this.environmentAxes()));
  readonly environmentPolygon = computed(() => this.polygonString(this.environmentPoints()));
  readonly environmentColor = computed(() => fillColor(this.fourPillar()?.environmentScore ?? null));

  // ── Shared constants for template ──────────────────────────────────────────
  readonly cx = CX;
  readonly cy = CY;
  readonly bgRings = [R * 0.25, R * 0.5, R * 0.75, R];

  // ── Helpers ────────────────────────────────────────────────────────────────

  private computePoints(axes: RadarAxis[]): RadarPoint[] {
    const n = axes.length;
    const step = 360 / n;
    return axes.map((axis, i) => {
      const deg = i * step;
      const m = pt(CX, CY, R, deg);
      const scoreFraction = (axis.value ?? 0) / 100;
      const s = pt(CX, CY, Math.max(R * scoreFraction, 3), deg);
      const l = pt(CX, CY, LABEL_R, deg);
      const cos = Math.cos(toRad(deg - 90));
      const anchor = Math.abs(cos) < 0.15 ? 'middle' : cos > 0 ? 'start' : 'end';
      return { axis, mx: m.x, my: m.y, sx: s.x, sy: s.y, lx: l.x, ly: l.y, anchor, color: scoreColor(axis.value) };
    });
  }

  private polygonString(points: RadarPoint[]): string {
    return points.map(p => `${p.sx.toFixed(1)},${p.sy.toFixed(1)}`).join(' ');
  }
}
