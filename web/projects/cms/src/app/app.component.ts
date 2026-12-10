import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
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

  /** Human-readable summary of what this account can do (from the access probes, see ApiClient.probe). */
  access(): string {
    const c = this.session.caps();
    const parts = [c.write && 'edit content', c.review && 'review and approve', c.publish && 'publish', c.admin && 'manage staff'].filter(Boolean);
    return parts.length ? parts.join(', ') : 'read only';
  }
}
