import { Injectable, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { ApiClient } from './api-client';

/** Number of open reports, shown as the badge on the "Reports" nav item. Best effort: a failure just hides the badge. */
@Injectable({ providedIn: 'root' })
export class ReportCountService {
  private readonly api = inject(ApiClient);
  readonly open = signal(0);
  private current: Subscription | null = null;

  /** A newer refresh cancels the previous one, so a slow earlier response cannot overwrite the count. */
  refresh(): void {
    this.current?.unsubscribe();
    this.current = this.api.reports({ status: 'open' }).subscribe({
      next: (rows) => this.open.set(rows.length),
      error: () => this.open.set(0),
    });
  }

  /** Sign-out: drop the in-flight request and the count of the previous account. */
  reset(): void {
    this.current?.unsubscribe();
    this.current = null;
    this.open.set(0);
  }
}
