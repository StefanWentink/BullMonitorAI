import { Component } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatDividerModule } from '@angular/material/divider';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'bm-guide',
  standalone: true,
  imports: [MatCardModule, MatDividerModule, MatChipsModule, MatIconModule],
  templateUrl: './guide.component.html',
  styleUrl: './guide.component.scss',
})
export class GuideComponent {
  readonly lastUpdated = '2026-06-02';
  readonly engineVersion = 'v2 (June 2026)';
}
