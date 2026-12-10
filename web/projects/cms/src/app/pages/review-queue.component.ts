import { Component, OnInit, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { SessionService } from '../core/session.service';
import { Locale, QuestionSummary, TranslationStatus } from '../models';
import { StatusBadgeComponent } from '../shared/status-badge.component';

interface QueueRow { questionId: string; locale: Locale; title: string; status: TranslationStatus; revision: number }

@Component({
  selector: 'app-review-queue',
  standalone: true,
  imports: [RouterLink, StatusBadgeComponent],
  template: `
    <h1>Review queue</h1>
    <p class="muted">Translations waiting to be checked or approved.@if (!caps().review) { You can view the queue but not act on it. }</p>
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as rows) {
      @if (rows.length === 0) { <p class="empty">Nothing is waiting for review.</p> }
      @else {
        <table>
          <caption class="sr-only">Translations awaiting review</caption>
          <thead><tr><th scope="col">Title</th><th scope="col">Language</th><th scope="col">Status</th><th scope="col">Next step</th></tr></thead>
          <tbody>
          @for (r of rows; track r.questionId + r.locale) {
            <tr>
              <td>{{ r.title }}</td><td>{{ r.locale }}</td>
              <td><app-status-badge [status]="r.status" /></td>
              <td><a [routerLink]="['/questions', r.questionId]" [queryParams]="{ locale: r.locale }">
                {{ r.status === 'machine_draft' ? 'Open to check' : 'Open to approve' }}</a></td>
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class ReviewQueueComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly state = new AsyncState<QueueRow[]>();

  ngOnInit(): void {
    this.state.run(this.api.questions().pipe(map(toQueue)));
  }
}

export function toQueue(questions: QuestionSummary[]): QueueRow[] {
  return questions.flatMap((q) => q.translations
    .filter((t) => t.status !== 'approved')
    .map((t) => ({ questionId: q.id, locale: t.locale, title: t.title, status: t.status, revision: t.revision })));
}
