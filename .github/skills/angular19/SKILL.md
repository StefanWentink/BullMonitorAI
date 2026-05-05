---
name: angular19
description: >-
  Angular 19 signals, standalone components, Material 3, SCSS conventions
---

# Angular 19 — BullMonitor Frontend Reference

## Core principles

- **Standalone components only** — `standalone: true` on every component, directive, and pipe.
- **Signals for all state** — `signal()`, `computed()`, `effect()`. No `BehaviorSubject` for local state.
- **`@for` / `@if` control flow** — never `*ngFor` / `*ngIf` structural directives.
- **Inject via `inject()`** — not constructor injection in standalone components.
- **`takeUntilDestroyed(destroyRef)`** — mandatory for all Observable subscriptions.

---

## Signal patterns

```typescript
// ✅ Reactive state with signals
readonly stocks = signal<StockSummary[]>([]);
readonly loading = signal(false);
readonly error = signal<string | null>(null);

// ✅ Derived state with computed
readonly bestPick = computed(() => this.stocks()[0] ?? null);
readonly hasData = computed(() => this.stocks().length > 0);

// ✅ Effect for side-effects triggered by signal changes
constructor() {
  effect(() => {
    if (this.selectedStockId()) this.loadStockDetail();
  });
}

// ❌ Never BehaviorSubject for component state
private _stocks = new BehaviorSubject<StockSummary[]>([]);
readonly stocks$ = this._stocks.asObservable();
```

---

## Component anatomy

```typescript
@Component({
  selector: 'bm-my-feature',
  standalone: true,
  imports: [
    // Only import what this component uses
    MatCardModule, MatButtonModule, MatTooltipModule,
    DecimalPipe, DatePipe,
  ],
  templateUrl: './my-feature.component.html',
  styleUrl: './my-feature.component.scss',
})
export class MyFeatureComponent implements OnInit {
  // Injected services
  private readonly svc   = inject(MyService);
  private readonly destroyRef = inject(DestroyRef);

  // Public signals (template access)
  readonly data    = signal<MyData | null>(null);
  readonly loading = signal(false);

  // Computed values
  readonly title = computed(() => this.data()?.name ?? 'Loading...');

  ngOnInit(): void {
    this.loadData();
  }

  loadData(): void {
    this.loading.set(true);
    this.svc.getData()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: d  => { this.data.set(d); this.loading.set(false); },
        error: () => { this.loading.set(false); },
      });
  }
}
```

---

## Template control flow

```html
<!-- ✅ @if / @else -->
@if (loading()) {
  <mat-spinner diameter="40" />
} @else if (data()) {
  <div>{{ data()!.name }}</div>
} @else {
  <span class="empty">No data</span>
}

<!-- ✅ @for with track -->
@for (item of stocks(); track item.stockId) {
  <tr><td>{{ item.symbol }}</td></tr>
}

<!-- ❌ Never structural directives -->
<div *ngIf="!loading()">...</div>
<tr *ngFor="let item of stocks()">...</tr>
```

---

## Service pattern

```typescript
@Injectable({ providedIn: 'root' })
export class StockAnalysisService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/analysis';

  getRankedStocks(page: number, pageSize: number): Observable<PagedResult<StockSummary>> {
    return this.http.get<PagedResult<StockSummary>>(
      `${this.base}/ranked`, { params: { page, pageSize } });
  }

  getStats(): Observable<AnalysisStats> {
    return this.http.get<AnalysisStats>(`${this.base}/stats`);
  }
}
```

- Services are `providedIn: 'root'` by default.
- Return `Observable<T>` from service methods — never subscribe inside a service.
- Use `inject(HttpClient)` — never constructor inject in services.

---

## TypeScript model conventions

Location: `ui/src/app/core/models/`

```typescript
// Mirror the API response shape exactly
// Use camelCase (Angular HTTP client auto-converts from camelCase JSON)

export interface StockSummary {
  stockId: number;         // always integer ID, never rely on symbol alone
  symbol: string;
  name: string;
  currentPrice: number | null;
  scores: StockScores;
}

export interface StockScores {
  overallScore: number | null;
  analystConvictionScore: number | null;
  momentumScore: number | null;
  // ... mirror all backend fields
}
```

Rules:
- **Always include `stockId: number`** on models that represent a stock.
- Use `number | null` not `number | undefined` — JSON null round-trips cleanly; undefined does not.
- Dates from the API are `string` (ISO format) — parse with `new Date(str)` or `DatePipe` when displaying.

---

## Angular Material usage

Always import individual Material modules, never `MaterialModule` (tree-shaking).

```typescript
imports: [
  MatCardModule,        // mat-card
  MatButtonModule,      // mat-button, mat-icon-button
  MatIconModule,        // mat-icon
  MatTableModule,       // mat-table, mat-header-cell, etc.
  MatTooltipModule,     // matTooltip
  MatProgressSpinnerModule, // mat-spinner
  MatTabsModule,        // mat-tab-group, mat-tab
  MatChipsModule,       // mat-chip-listbox
]
```

Tooltip best practices:
- Multi-line tooltips: add `matTooltipClass="multiline-tooltip"` and `::ng-deep .multiline-tooltip { white-space: pre-line; }`.
- Make tooltips **contextual** — not just a repetition of the label. Explain what the value means.

---

## SCSS conventions

```scss
// Component-scoped variables via CSS custom properties
.stat-card {
  --card-accent: #37474f;  // overridden per card type

  &--best-pick { --card-accent: #69f0ae; }
  &--score     { --card-accent: #00bcd4; }
}

// Anatomy classes for reusable card structure
.sc-accent  { height: 3px; background: var(--card-accent); }
.sc-header  { display: flex; align-items: center; gap: 8px; }
.sc-body    { padding: 12px 16px 16px; }
.sc-primary { font-size: 1.5rem; font-weight: 700; }
.sc-sub     { font-size: 0.75rem; color: rgba(255,255,255,.5); }

// ::ng-deep only for Material overlay panels (tooltips, dialogs, menus)
// Never use ::ng-deep for component-internal styles — use component SCSS directly
::ng-deep .multiline-tooltip { white-space: pre-line; }
```

---

## Lazy loading pattern (tabs / routes)

```typescript
// Tab lazy loading — only load data when tab is first activated
onTabChange(index: number): void {
  if (index === 1 && !this.riserDataLoaded()) {
    this.riserDataLoaded.set(true);
    this.loadRisers();
  }
}

// Route lazy loading
const routes: Routes = [
  {
    path: 'stocks/:symbol',
    loadComponent: () => import('./features/stock-detail/stock-detail.component')
      .then(m => m.StockDetailComponent),
  },
];
```

---

## Error handling in components

```typescript
// ✅ Always handle errors in subscribe — never leave error callback empty if meaningful
this.svc.getStats()
  .pipe(takeUntilDestroyed(this.destroyRef))
  .subscribe({
    next:  s  => this.stats.set(s),
    error: e  => { this.statsError.set('Failed to load stats'); console.error(e); },
  });
```

---

## References
- [Angular signals guide](https://angular.dev/guide/signals)
- [Angular standalone components](https://angular.dev/guide/components/importing)
- [Angular control flow](https://angular.dev/guide/templates/control-flow)
- [Angular Material components](https://material.angular.io/components/categories)

