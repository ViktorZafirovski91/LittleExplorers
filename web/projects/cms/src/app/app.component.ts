import { Component, effect, inject, untracked } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ReportCountService } from './core/report-count.service';
import { SessionService } from './core/session.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.component.html',
})
export class AppComponent {
  readonly title = 'cms';
  readonly session = inject(SessionService);
  readonly reports = inject(ReportCountService);

  constructor() {
    effect(() => {
      const signedIn = this.session.signedIn();
      untracked(() => (signedIn ? this.reports.refresh() : this.reports.reset()));
    });
  }

  /** Human-readable summary of what this account can do (from the access probes, see ApiClient.probe). */
  access(): string {
    const c = this.session.caps();
    const parts = [c.write && 'edit content', c.review && 'review and approve', c.publish && 'publish', c.admin && 'manage staff'].filter(Boolean);
    return parts.length ? parts.join(', ') : 'read only';
  }
}
