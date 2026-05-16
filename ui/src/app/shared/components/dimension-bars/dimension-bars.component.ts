import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ScoreDimension } from '../../../core/models/stock-detail.model';

function barColor(v: number | null | undefined): string {
  if (v == null) return '#424242';
  if (v >= 75)   return '#69f0ae';
  if (v >= 60)   return '#80deea';
  if (v >= 45)   return '#ffd740';
  if (v >= 30)   return '#ff6d00';
  return '#f44336';
}

function barClass(v: number | null | undefined): string {
  if (v == null) return 'bar-null';
  if (v >= 75)   return 'bar-strong-buy';
  if (v >= 60)   return 'bar-buy';
  if (v >= 45)   return 'bar-hold';
  if (v >= 30)   return 'bar-sell';
  return 'bar-strong-sell';
}

@Component({
  selector: 'bm-dimension-bars',
  standalone: true,
  imports: [DecimalPipe, MatTooltipModule],
  template: `
    <div class="dim-card">
      <div class="dim-header"
           [matTooltip]="dimension().description"
           matTooltipPosition="above">
        <span class="dim-label">{{ dimension().label }}</span>
        <span class="dim-header-right">
          @if (dimension().coverage < 100) {
            <span class="dim-coverage"
                  [class.dim-coverage--low]="dimension().coverage < 50"
                  [matTooltip]="'Data coverage: ' + dimension().coverage + '%'"
                  matTooltipPosition="above">
              {{ dimension().coverage }}%
            </span>
          }
          <span class="dim-score" [style.color]="headerColor()">
            {{ dimension().score != null ? (dimension().score! | number:'1.0-1') : '–' }}
          </span>
        </span>
      </div>

      @if (leaves().length > 0) {
        <div class="leaves">
          @for (leaf of leaves(); track leaf.name) {
            <div class="leaf-row"
                 [matTooltip]="leaf.description"
                 matTooltipPosition="right">
              <span class="leaf-label">{{ leaf.label }}</span>
              <div class="bar-track">
                <div class="bar-fill {{ barClass(leaf.score) }}"
                     [style.width.%]="leaf.score ?? 0">
                </div>
              </div>
              <span class="leaf-value" [style.color]="barColor(leaf.score)">
                {{ leaf.score != null ? (leaf.score! | number:'1.0-0') : '–' }}
              </span>
            </div>
          }
        </div>
      } @else {
        <div class="no-leaves">No sub-scores available</div>
      }
    </div>
  `,
  styles: [`
    :host { display: block; }

    .dim-card {
      background: #1e1e2e;
      border: 1px solid #ffffff18;
      border-radius: 8px;
      padding: 10px 12px;
    }

    .dim-header {
      display: flex;
      justify-content: space-between;
      align-items: baseline;
      margin-bottom: 8px;
      cursor: default;
    }

    .dim-header-right {
      display: flex;
      align-items: baseline;
      gap: 6px;
      flex-shrink: 0;
    }

    .dim-coverage {
      font-size: 10px;
      color: #ffffff55;
      background: #ffffff12;
      border-radius: 4px;
      padding: 0 5px;

      &--low { color: #ffa726; background: #e6510022; }
    }

    .dim-label {
      font-size: 13px;
      font-weight: 600;
      color: #ffffffcc;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .dim-score {
      font-size: 14px;
      font-weight: 700;
      flex-shrink: 0;
      margin-left: 8px;
    }

    .leaves { display: flex; flex-direction: column; gap: 5px; }

    .leaf-row {
      display: grid;
      grid-template-columns: 110px 1fr 28px;
      align-items: center;
      gap: 6px;
      cursor: default;
    }

    .leaf-label {
      font-size: 11px;
      color: #ffffffaa;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .bar-track {
      background: #ffffff18;
      border-radius: 3px;
      height: 7px;
      overflow: hidden;
    }

    .bar-fill {
      height: 100%;
      border-radius: 3px;
      transition: width 0.3s ease;
    }

    .leaf-value {
      font-size: 11px;
      text-align: right;
      font-weight: 600;
    }

    .no-leaves {
      font-size: 11px;
      color: #ffffff55;
      font-style: italic;
      padding: 4px 0;
    }

    /* Bar fill colours */
    .bar-strong-buy  { background: #69f0ae; }
    .bar-buy         { background: #80deea; }
    .bar-hold        { background: #ffd740; }
    .bar-sell        { background: #ff6d00; }
    .bar-strong-sell { background: #f44336; }
    .bar-null        { background: #424242; }
  `],
})
export class DimensionBarsComponent {
  readonly dimension = input.required<ScoreDimension>();

  protected readonly leaves = computed(() =>
    [...(this.dimension().subScores ?? [])]
      .filter(sub => sub.weight > 0)
      .sort((a, b) => a.order - b.order)
  );

  protected readonly headerColor = computed(() => barColor(this.dimension().score));

  protected readonly barColor  = barColor;
  protected readonly barClass  = barClass;
}
