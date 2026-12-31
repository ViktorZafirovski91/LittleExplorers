import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { errorMessage } from '../core/errors';
import { createStatusMessage } from '../core/status-message';
import { SessionService } from '../core/session.service';
import { RightsReview, RightsReviewItem } from '../models';

export const REVIEW_WINDOWS = [30, 60, 90] as const;

/** Rights and expiry review of the media register (F02-R6, ADR-0012): expired and soon-expiring images, and incomplete rights data. */
@Component({
  selector: 'app-rights-review',
  standalone: true,
  imports: [RouterLink],
  template: `
    <h1>Rights review</h1>
    <p class="muted">Images whose rights have expired or expire soon, and commissioned or licensed images with missing rights data. Withdraw an image to stop it being served and published. <a routerLink="/media">Back to the media library</a></p>
    <label>Expiring within
      <select (change)="setWindow($event)" data-testid="window">
        @for (d of windows; track d) { <option [value]="d" [selected]="d === days()">{{ d }} days</option> }
      </select></label>
    @if (message()) { <p [class]="messageIsError() ? 'error' : 'ok'" [attr.role]="messageIsError() ? 'alert' : 'status'">{{ message() }}</p> }
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as r) {
      @if (r.truncated) { <p class="error" role="status">Only the first {{ r.items.length }} images are shown; withdraw or fix some and reload.</p> }
      @if (r.items.length === 0) { <p class="empty">Nothing expires within {{ r.withinDays }} days and no rights data is missing.</p> }
      @else {
        <table>
          <caption class="sr-only">Images needing a rights review, soonest expiry first</caption>
          <thead><tr><th scope="col">Image</th><th scope="col">Status</th><th scope="col">Expires on</th><th scope="col">Days left</th><th scope="col">Author</th><th scope="col">Licence</th><th scope="col">Territory</th><th scope="col">Agreement ref</th>@if (caps().write) { <th scope="col">Action</th> }</tr></thead>
          <tbody>
          @for (i of r.items; track i.id) {
            <tr [attr.data-flag]="i.flag">
              <th scope="row"><code>{{ i.hash.slice(0, 12) }}</code>, {{ i.sourceType }}</th>
              <td [class.error]="i.flag !== 'expiring_soon'"><strong>{{ label(i) }}</strong></td>
              <td>{{ i.expiresOn ?? '-' }}</td>
              <td>{{ daysText(i) }}</td>
              <td>{{ i.author ?? '-' }}</td><td>{{ i.licence ?? '-' }}</td><td>{{ i.territory ?? '-' }}</td><td>{{ i.agreementRef ?? '-' }}</td>
              @if (caps().write) { <td>@if (confirming() === i.id) {
                <span role="group" [attr.aria-label]="'Confirm withdrawing ' + i.hash.slice(0, 12)">Withdraw {{ i.hash.slice(0, 12) }} {{ i.sourceType }}? It stops being served and releases that carry it will be refused. This cannot be undone.
                  <button type="button" [disabled]="busy()" (click)="withdraw(i)">Confirm withdraw</button>
                  <button type="button" class="link" (click)="confirming.set(null)">Cancel</button></span>
              } @else {
                <button type="button" [disabled]="busy()" (click)="confirming.set(i.id)" [attr.aria-label]="'Withdraw image ' + i.hash.slice(0, 12)">Withdraw</button>
              }</td> }
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class RightsReviewComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly windows = REVIEW_WINDOWS;
  readonly days = signal<number>(60);
  readonly state = new AsyncState<RightsReview>();
  private readonly status = createStatusMessage();
  readonly message = this.status.message;
  readonly messageIsError = this.status.messageIsError;
  private readonly say = this.status.say;
  readonly busy = signal(false);
  readonly confirming = signal<string | null>(null);

  ngOnInit(): void { this.reload(); }

  setWindow(ev: Event): void { this.days.set(Number((ev.target as HTMLSelectElement).value)); this.reload(); }

  /** Text, not colour alone: the status is spelled out and styled with the error class when expired. */
  label(i: RightsReviewItem): string {
    const missing = i.missingFields.length > 0 ? `; rights data missing: ${i.missingFields.join(', ')}` : '';
    if (i.flag === 'expired') return `EXPIRED${missing}`;
    if (i.flag === 'expiring_soon') return `Expiring soon${missing}`;
    return i.missingFields.length > 0 ? `Rights data missing: ${i.missingFields.join(', ')}` : 'Rights data incomplete';
  }

  daysText(i: RightsReviewItem): string {
    if (i.daysLeft === null) return '-';
    return i.daysLeft < 0 ? `${-i.daysLeft} days ago` : `${i.daysLeft}`;
  }

  withdraw(i: RightsReviewItem): void {
    this.confirming.set(null);
    this.busy.set(true);
    this.api.withdrawMedia(i.id).subscribe({
      next: () => { this.busy.set(false); this.say('Image withdrawn.', false); this.reload(); },
      error: (e: unknown) => { this.busy.set(false); this.say(errorMessage(e), true); },
    });
  }

  private reload(): void { this.state.run(this.api.mediaRightsReview(this.days())); }
}
