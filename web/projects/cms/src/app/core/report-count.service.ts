import { Injectable, inject, signal } from '@angular/core';
import { ApiClient } from './api-client';

/** Number of open reports, shown as the badge on the "Reports" nav item. Best effort: a failure just hides the badge. */
@Injectable({ providedIn: 'root' })
export class ReportCountService {
  private readonly api = inject(ApiClient);
  readonly open = signal(0);

  refresh(): void {
    this.api.reports({ status: 'open' }).subscribe({
      next: (rows) => this.open.set(rows.length),
      error: () => this.open.set(0),
    });
  }
}
