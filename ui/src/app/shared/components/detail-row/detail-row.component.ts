import { Component, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';

@Component({
  selector: 'bm-detail-row',
  standalone: true,
  imports: [MatTooltipModule],
  template: `
    <div class="detail-row" [matTooltip]="tooltip()" matTooltipPosition="right">
      <span class="dr-label">{{ label() }}</span>
      <span class="dr-value">
        @if (value() != null && value() !== '') {
          {{ prefix() }}{{ formatValue() }}{{ suffix() }}
        } @else {
          <span class="dr-null">–</span>
        }
      </span>
    </div>
  `,
  styles: [`
    .detail-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      padding: 6px 0;
      border-bottom: 1px solid #263238;
      font-size: 0.85rem;
      cursor: help;
      &:last-child { border-bottom: none; }
    }
    .dr-label { color: #90a4ae; }
    .dr-value  { font-weight: 500; font-variant-numeric: tabular-nums; }
    .dr-null   { color: #546e7a; }
  `],
})
export class DetailRowComponent {
  readonly label   = input('');
  readonly value   = input<unknown>(null);
  readonly tooltip = input('');
  readonly prefix  = input('');
  readonly suffix  = input('');

  formatValue(): string {
    const v = this.value();
    if (v == null) return '';
    if (typeof v === 'number') return Number(v).toLocaleString(undefined, { maximumFractionDigits: 4 });
    return String(v);
  }
}
