import { Component, inject, signal, computed, DestroyRef, OnInit, OnDestroy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe, DatePipe, NgClass } from '@angular/common';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MlAdminService } from '../../core/services/ml-admin.service';
import { MlModelDescriptor } from '../../core/models/ml-admin.model';

@Component({
  selector: 'bm-ml-admin',
  standalone: true,
  imports: [DecimalPipe, DatePipe, NgClass, MatTooltipModule, MatProgressSpinnerModule],
  template: `
    <div class="ml-admin-page">
      <div class="page-header">
        <h1>ML Model Admin</h1>
        <button class="btn-retrain-all" (click)="trainAll()" [disabled]="anyTraining()">
          {{ anyTraining() ? 'Training…' : 'Retrain All' }}
        </button>
      </div>

      @if (loading()) {
        <div class="loading-center">
          <mat-spinner diameter="40" />
        </div>
      }

      @for (model of models(); track model.name) {
        <div class="model-card" [class.stale]="model.isStale" [class.missing]="!model.modelExists">

          <!-- Header -->
          <div class="model-header">
            <div class="model-name-row">
              <span class="model-name">{{ model.name }}</span>
              @if (model.isStale) {
                <span class="badge stale-badge" matTooltip="Trained more than 30 days ago">Stale</span>
              }
              @if (!model.modelExists) {
                <span class="badge missing-badge">Not trained</span>
              }
            </div>
            <button class="btn-retrain"
                    (click)="train(model.name)"
                    [disabled]="trainingSet().has(model.name)">
              {{ trainingSet().has(model.name) ? 'Training…' : 'Retrain' }}
            </button>
          </div>

          <!-- Description -->
          <p class="model-desc">{{ model.description }}</p>

          @if (model.metrics; as m) {
            <!-- Metrics grid -->
            <div class="metrics-grid">
              <div class="metric">
                <span class="metric-label">AUC</span>
                <span class="metric-value" [ngClass]="aucClass(m.auc)">
                  {{ m.auc | number:'1.3-3' }}
                </span>
              </div>
              <div class="metric">
                <span class="metric-label">Accuracy</span>
                <span class="metric-value">{{ m.accuracy | number:'1.3-3' }}</span>
              </div>
              <div class="metric">
                <span class="metric-label">Rows</span>
                <span class="metric-value">{{ m.totalRows | number }}</span>
              </div>
              <div class="metric">
                <span class="metric-label">Positive %</span>
                <span class="metric-value">{{ m.positiveRatePct | number:'1.1-1' }}%</span>
              </div>
              <div class="metric">
                <span class="metric-label">Trained</span>
                <span class="metric-value">{{ m.trainedUtc | date:'dd MMM yyyy HH:mm' }} UTC</span>
              </div>
              <div class="metric">
                <span class="metric-label">Window</span>
                <span class="metric-value">{{ m.trainingFrom }} → {{ m.trainingTo }}</span>
              </div>
            </div>

            <!-- Plain-language quality card -->
            <div class="quality-card" [ngClass]="aucClass(m.auc)">
              <div class="quality-assessment">{{ model.qualityAssessment }}</div>
              <div class="quality-action">{{ model.suggestedAction }}</div>
            </div>

            <!-- AUC bar -->
            <div class="auc-bar-track"
                 matTooltip="AUC {{ m.auc | number:'1.3-3' }} — 0.5 = random, 1.0 = perfect"
                 matTooltipPosition="above">
              <div class="auc-bar-fill {{ aucClass(m.auc) }}"
                   [style.width.%]="m.auc * 100">
              </div>
              <span class="auc-bar-labels">
                <span>0.5 random</span>
                <span>0.65 good</span>
                <span>0.75 strong</span>
              </span>
            </div>

          } @else {
            <div class="no-metrics">No training metrics available. Hit Retrain to generate the first model.</div>
          }

        </div>
      }
    </div>
  `,
  styles: [`
    .ml-admin-page { padding: 24px; max-width: 960px; margin: 0 auto; color: #e0e0e0; }

    .page-header {
      display: flex; justify-content: space-between; align-items: center; margin-bottom: 24px;
    }
    h1 { font-size: 22px; font-weight: 700; margin: 0; }

    .btn-retrain-all, .btn-retrain {
      background: #69f0ae22; border: 1px solid #69f0ae66; color: #69f0ae;
      border-radius: 6px; padding: 6px 16px; cursor: pointer; font-size: 13px;
      transition: background 0.2s;
    }
    .btn-retrain-all:hover:not(:disabled), .btn-retrain:hover:not(:disabled) { background: #69f0ae44; }
    .btn-retrain-all:disabled, .btn-retrain:disabled { opacity: 0.5; cursor: default; }

    .loading-center { display: flex; justify-content: center; padding: 40px; }

    .model-card {
      background: #1e1e2e; border: 1px solid #ffffff18; border-radius: 10px;
      padding: 18px 20px; margin-bottom: 18px;
    }
    .model-card.stale  { border-color: #ffd74066; }
    .model-card.missing { border-color: #f4433666; }

    .model-header {
      display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;
    }
    .model-name-row { display: flex; align-items: center; gap: 8px; }
    .model-name { font-size: 16px; font-weight: 700; font-family: monospace; color: #80deea; }

    .badge { font-size: 11px; padding: 2px 8px; border-radius: 10px; font-weight: 600; }
    .stale-badge  { background: #ffd74033; color: #ffd740; }
    .missing-badge { background: #f4433633; color: #f44336; }

    .model-desc { font-size: 12px; color: #ffffffaa; margin: 0 0 14px; line-height: 1.5; }

    .metrics-grid {
      display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; margin-bottom: 14px;
    }
    .metric { background: #ffffff08; border-radius: 6px; padding: 8px 10px; }
    .metric-label { font-size: 10px; color: #ffffff66; display: block; margin-bottom: 3px; }
    .metric-value { font-size: 13px; font-weight: 600; }

    .quality-card {
      border-radius: 6px; padding: 10px 14px; margin-bottom: 14px;
      border-left: 3px solid currentColor;
    }
    .quality-assessment { font-size: 13px; font-weight: 600; margin-bottom: 5px; }
    .quality-action { font-size: 12px; color: #ffffffcc; line-height: 1.5; }

    .auc-bar-track {
      background: #ffffff18; border-radius: 4px; height: 10px; position: relative;
      margin-bottom: 6px; overflow: visible; cursor: default;
    }
    .auc-bar-fill { height: 100%; border-radius: 4px; transition: width 0.4s ease; }
    .auc-bar-labels {
      display: flex; justify-content: space-between; font-size: 9px;
      color: #ffffff55; margin-top: 2px; padding: 0 2px;
    }

    .no-metrics { font-size: 12px; color: #ffffff55; font-style: italic; padding: 8px 0; }

    /* AUC colour classes */
    .auc-random   { background: #f44336; color: #f44336; }
    .auc-weak     { background: #ff6d00; color: #ff6d00; }
    .auc-moderate { background: #ffd740; color: #ffd740; }
    .auc-good     { background: #80deea; color: #80deea; }
    .auc-strong   { background: #69f0ae; color: #69f0ae; }
    .auc-excellent { background: #b9f6ca; color: #b9f6ca; }
  `],
})
export class MlAdminComponent implements OnInit, OnDestroy {
  private readonly svc = inject(MlAdminService);
  private readonly destroyRef = inject(DestroyRef);
  private pollTimer: ReturnType<typeof setInterval> | null = null;

  readonly models      = signal<MlModelDescriptor[]>([]);
  readonly loading     = signal(true);
  readonly trainingSet = signal<Set<string>>(new Set());
  readonly anyTraining = computed(() => this.trainingSet().size > 0);

  /** Snapshot of trainedUtc per model taken when training was kicked off — used to detect completion. */
  private readonly trainedAtSnapshot = new Map<string, string | null>();

  ngOnInit(): void { this.loadModels(); }

  ngOnDestroy(): void { this.stopPolling(); }

  loadModels(): void {
    this.loading.set(true);
    this.svc.getModels()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: models => {
          this.models.set(models);
          this.loading.set(false);
          this.checkTrainingCompleted(models);
        },
        error: () => this.loading.set(false),
      });
  }

  train(modelName: string): void {
    // Snapshot current trainedUtc so we can detect when it changes (= training finished)
    const current = this.models().find(m => m.name === modelName);
    this.trainedAtSnapshot.set(modelName, current?.metrics?.trainedUtc ?? null);

    this.trainingSet.update(s => new Set([...s, modelName]));
    this.svc.trainModel(modelName)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.startPolling(),
        error: () => this.trainingSet.update(s => { const n = new Set(s); n.delete(modelName); return n; }),
      });
  }

  trainAll(): void {
    const allNames = this.models().map(m => m.name);
    allNames.forEach(name => {
      const current = this.models().find(m => m.name === name);
      this.trainedAtSnapshot.set(name, current?.metrics?.trainedUtc ?? null);
    });
    this.trainingSet.update(() => new Set(allNames));

    this.svc.trainAll()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.startPolling(),
        error: () => this.trainingSet.set(new Set()),
      });
  }

  aucClass(auc: number): string {
    if (auc < 0.52) return 'auc-random';
    if (auc < 0.57) return 'auc-weak';
    if (auc < 0.62) return 'auc-moderate';
    if (auc < 0.67) return 'auc-good';
    if (auc < 0.73) return 'auc-strong';
    return 'auc-excellent';
  }

  private startPolling(): void {
    if (this.pollTimer) return; // already polling
    // Poll every 15 seconds while any model is training
    this.pollTimer = setInterval(() => this.loadModels(), 15_000);
  }

  private stopPolling(): void {
    if (this.pollTimer) { clearInterval(this.pollTimer); this.pollTimer = null; }
  }

  private checkTrainingCompleted(models: MlModelDescriptor[]): void {
    const stillTraining = new Set<string>();
    for (const name of this.trainingSet()) {
      const model   = models.find(m => m.name === name);
      const before  = this.trainedAtSnapshot.get(name) ?? null;
      const after   = model?.metrics?.trainedUtc ?? null;
      // Training complete when the timestamp changed (or model now exists)
      if (after !== null && after !== before) {
        this.trainedAtSnapshot.delete(name);
      } else {
        stillTraining.add(name);
      }
    }
    this.trainingSet.set(stillTraining);
    if (stillTraining.size === 0) this.stopPolling();
  }
}
