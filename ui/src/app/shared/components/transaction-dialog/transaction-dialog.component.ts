import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe, DatePipe } from '@angular/common';

import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatDividerModule } from '@angular/material/divider';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { PortfolioService } from '../../../core/services/portfolio.service';
import { RegisterTransactionRequest } from '../../../core/models/portfolio.model';

export interface TransactionDialogData {
  symbol: string;
  stockName: string;
  /** Integer stock ID — when present the by-id endpoint is used instead of symbol. */
  stockId?: number;
  /** Current price in USD — used as default. */
  currentPrice: number | null;
  /** Current USD→EUR rate — used as default. */
  usdEurRate: number | null;
  /** Shares currently owned — for sell validation. */
  netShares: number;
  /** 'buy' opens dialog in buy mode; 'sell' opens in sell mode. */
  initialSide: 'buy' | 'sell';
}

@Component({
  selector: 'bm-transaction-dialog',
  standalone: true,
  imports: [
    FormsModule, DecimalPipe, DatePipe,
    MatDialogModule, MatButtonModule, MatFormFieldModule,
    MatInputModule, MatSelectModule, MatIconModule,
    MatTooltipModule, MatDividerModule, MatProgressSpinnerModule,
  ],
  templateUrl: './transaction-dialog.component.html',
  styleUrl: './transaction-dialog.component.scss',
})
export class TransactionDialogComponent {
  readonly dialogRef = inject(MatDialogRef<TransactionDialogComponent>);
  readonly data      = inject<TransactionDialogData>(MAT_DIALOG_DATA);
  private readonly portfolioSvc = inject(PortfolioService);

  side: 'buy' | 'sell' = this.data.initialSide;

  // ── Form fields ──
  quantity: number | null     = null;
  pricePerShare: number | null = this.data.currentPrice;
  transactionDate: string      = new Date().toISOString().substring(0, 10);
  usdEurRate: number | null    = this.data.usdEurRate;
  note: string                 = '';

  saving  = false;
  saveErr: string | null = null;

  // ── Computed helpers ─────────────────────────────────────────────────────

  get maxSell(): number {
    return this.data.netShares;
  }

  get totalUsd(): number | null {
    if (this.quantity == null || this.pricePerShare == null) return null;
    return this.quantity * this.pricePerShare;
  }

  get totalEur(): number | null {
    if (this.totalUsd == null || this.usdEurRate == null) return null;
    return this.totalUsd * this.usdEurRate;
  }

  get isValid(): boolean {
    if (!this.quantity || this.quantity <= 0) return false;
    if (!this.pricePerShare || this.pricePerShare <= 0) return false;
    if (this.side === 'sell' && this.quantity > this.maxSell) return false;
    return true;
  }

  get quantityError(): string | null {
    if (this.side === 'sell' && this.quantity != null && this.quantity > this.maxSell) {
      return `Cannot sell more than ${this.maxSell} shares owned`;
    }
    return null;
  }

  // ── Actions ──────────────────────────────────────────────────────────────

  confirm(): void {
    if (!this.isValid) return;
    this.saving  = true;
    this.saveErr = null;

    const qty = this.side === 'sell' ? -(this.quantity!) : this.quantity!;
    const req: RegisterTransactionRequest = {
      quantity:        qty,
      pricePerShare:   this.pricePerShare!,
      transactionDate: new Date(this.transactionDate).toISOString(),
      usdEurRate:      this.usdEurRate,
      note:            this.note || null,
    };

    const register$ = this.data.stockId
      ? this.portfolioSvc.registerTransactionById(this.data.stockId, req)
      : this.portfolioSvc.registerTransaction(this.data.symbol, req);

    register$.subscribe({
      next: () => this.dialogRef.close(true),
      error: err => {
        this.saveErr = err?.error?.error ?? 'Failed to save transaction.';
        this.saving = false;
      },
    });
  }

  cancel(): void {
    this.dialogRef.close(false);
  }
}
