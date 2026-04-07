import { Component } from '@angular/core';
import { RouterOutlet, RouterLink } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, MatToolbarModule],
  template: `
    <mat-toolbar color="primary">
      <a routerLink="/stocks" style="color:inherit;text-decoration:none;font-weight:700;letter-spacing:.05em">
        🐂 BullMonitor
      </a>
    </mat-toolbar>
    <main>
      <router-outlet />
    </main>
  `,
  styles: [`
    main { padding: 16px 24px; }
  `],
})
export class AppComponent {}
