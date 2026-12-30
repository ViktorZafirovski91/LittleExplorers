import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { errorMessage, isConflict } from '../core/errors';
import { SessionService } from '../core/session.service';
import { LOCALES, Locale, Release } from '../models';

@Component({
  selector: 'app-releases',
  standalone: true,
  imports: [DatePipe],
  template: `
    <h1>Releases</h1>
    <p class="muted">A release is an immutable snapshot of all approved questions in one language.</p>
    <p class="muted">Publishing is refused (409) while an image is a placeholder or has no alt text in this language; the reason is shown here. Fix the image in the media library or the question, then publish again.</p>
    @if (message()) { <p [class]="isError() ? 'error' : 'ok'" [attr.role]="isError() ? 'alert' : 'status'">{{ message() }}</p> }
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as all) {
      @for (l of locales; track l) {
        <section>
          <div class="row"><h2>{{ l === 'mk' ? 'Macedonian (mk)' : 'English (en)' }}</h2>
            @if (caps().publish) {
              @if (confirming() === l) {
                <span role="group" [attr.aria-label]="'Confirm publishing ' + l">Publish all approved {{ l }} questions as a new immutable version?
                  <button type="button" (click)="publish(l)" [disabled]="publishing()">Confirm publish {{ l }}</button>
                  <button type="button" class="link" (click)="confirming.set(null)">Cancel</button></span>
              } @else {
                <button type="button" (click)="confirming.set(l)" [disabled]="publishing()">Publish {{ l }}</button>
              }
            }</div>
          @if (forLocale(all, l).length === 0) { <p class="empty">No releases yet.</p> }
          @else {
            <table>
              <caption class="sr-only">Releases for {{ l }}</caption>
              <thead><tr><th scope="col">Version</th><th scope="col">Checksum (SHA-256)</th><th scope="col">Published</th><th scope="col">By</th></tr></thead>
              <tbody>
              @for (r of forLocale(all, l); track r.version) {
                <tr><td>{{ r.version }}</td><td><code>{{ r.checksum }}</code></td><td>{{ r.createdAt | date: 'medium' }}</td><td>{{ r.createdByName }}</td></tr>
              }
              </tbody>
            </table>
          }
        </section>
      }
    }
    @if (!caps().publish) { <p class="muted">Publishing needs the Publisher or Admin role.</p> }`,
})
export class ReleasesComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly locales = LOCALES;
  readonly state = new AsyncState<Release[]>();
  readonly message = signal('');
  readonly isError = signal(false);
  readonly publishing = signal(false);
  readonly confirming = signal<Locale | null>(null);

  ngOnInit(): void { this.state.run(this.api.releases()); }

  forLocale(all: Release[], l: Locale): Release[] { return all.filter((r) => r.language === l).sort((a, b) => b.version - a.version); }

  publish(l: Locale): void {
    this.confirming.set(null);
    this.publishing.set(true);
    this.api.publish(l).subscribe({
      next: (r) => {
        this.publishing.set(false);
        this.isError.set(false);
        this.message.set(`Published ${l} version ${r.version} (checksum ${r.checksum.slice(0, 12)}…).`);
        this.state.run(this.api.releases());
      },
      error: (e: unknown) => { this.publishing.set(false); this.isError.set(true); this.message.set(isConflict(e) ? `Not published: ${errorMessage(e)}` : errorMessage(e)); },
    });
  }
}
