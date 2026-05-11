import { Component, input, computed, ChangeDetectionStrategy } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { FourPillarResult, ScoreDimension } from '../../../core/models/stock-detail.model';

/** A single axis on a radar chart. */
interface RadarAxis {
  label: string;
  shortLabel: string;
  value: number | null;
  tooltip: string;
}

/** Pre-computed breakdown for one pillar's sub-pillar radar. */
interface PillarBreakdown {
  title: string;
  score: number | null;
  color: string;
  axes: RadarAxis[];
  points: RadarPoint[];
  polygon: string;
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

/** Generate a 3-letter short label from a dimension label (e.g. "Trend Health" → "TRD"). */
function toShortLabel(label: string): string {
  const words = label.split(/\s+/);
  if (words.length >= 2) return (words[0].substring(0, 2) + words[1][0]).toUpperCase();
  return label.substring(0, 3).toUpperCase();
}

/** Convert a ScoreDimension tree into RadarAxis[] from its sub-scores. Returns empty if null. */
function dimensionToAxes(dimension: ScoreDimension | null): RadarAxis[] {
  if (!dimension?.subScores?.length) return [];
  return dimension.subScores
    .sort((a, b) => a.order - b.order)
    .map(sub => ({
      label: sub.label,
      shortLabel: toShortLabel(sub.label),
      value: sub.score,
      tooltip: sub.description || sub.label,
    }));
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

  // ── Dynamic pillar breakdowns (driven by ScoreDimension trees) ─────────────

  readonly breakdowns = computed<PillarBreakdown[]>(() => {
    const fp = this.fourPillar();
    if (!fp) return [];

    const panels: { title: string; score: number | null; dimension: ScoreDimension | null }[] = [
      { title: 'Foundation',  score: fp.foundationScore,  dimension: fp.foundationDimension },
      { title: 'Trajectory',  score: fp.trajectoryScore,  dimension: fp.trajectoryDimension },
      { title: 'Timing',      score: fp.timingScore,      dimension: fp.timingDimension },
      { title: 'Environment', score: fp.environmentScore, dimension: fp.environmentDimension },
    ];

    return panels.map(p => {
      const axes = dimensionToAxes(p.dimension);
      const points = this.computePoints(axes);
      return {
        title: p.title,
        score: p.score,
        color: fillColor(p.score),
        axes,
        points,
        polygon: this.polygonString(points),
      };
    });
  });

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
