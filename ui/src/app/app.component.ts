import { Component } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule],
  template: `
    <mat-toolbar color="primary" class="app-toolbar">
      <a routerLink="/dashboard" style="color:inherit;text-decoration:none;font-weight:700;letter-spacing:.05em;margin-right:24px">
        🐂 BullMonitor
      </a>
      <a mat-button routerLink="/dashboard" routerLinkActive="nav-active">
        <mat-icon>dashboard</mat-icon> Dashboard
      </a>
      <a mat-button routerLink="/stocks" routerLinkActive="nav-active">
        <mat-icon>list</mat-icon> Stocks
      </a>
      <a mat-button routerLink="/portfolio/actions" routerLinkActive="nav-active">
        <mat-icon>account_balance_wallet</mat-icon> Portfolio
      </a>
      <a mat-button routerLink="/track-record" routerLinkActive="nav-active">
        <mat-icon>analytics</mat-icon> Track Record
      </a>
      <a mat-button routerLink="/guide" routerLinkActive="nav-active">
        <mat-icon>menu_book</mat-icon> Guide
      </a>
      <span style="flex:1"></span>
      <a mat-button routerLink="/admin/ml" routerLinkActive="nav-active">
        <mat-icon>psychology</mat-icon> ML Admin
      </a>
    </mat-toolbar>
    <main>
      <router-outlet />
    </main>
  `,
  styles: [`
    main { padding: 16px 24px; }
    .app-toolbar a[mat-button] { opacity: 0.75; transition: opacity 0.15s; }
    .app-toolbar a[mat-button]:hover,
    .app-toolbar a[mat-button].nav-active { opacity: 1; }
    .app-toolbar mat-icon { vertical-align: middle; margin-right: 4px; font-size: 18px; }
  `],
})
export class AppComponent {}
