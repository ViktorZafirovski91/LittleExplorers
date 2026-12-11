import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { SessionService } from '../core/session.service';
import { Category, LOCALES, Locale, QuestionSummary, TranslationStatus } from '../models';
import { ChecksBadgeComponent } from '../shared/checks-badge.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';

interface ListData { questions: QuestionSummary[]; categories: Category[] }

@Component({
  selector: 'app-question-list',
  standalone: true,
  imports: [RouterLink, StatusBadgeComponent, ChecksBadgeComponent],
  template: `
    <div class="row"><h1>Questions</h1>
      @if (caps().write) { <a class="button" routerLink="/questions/new">New question</a> }
    </div>
    <div class="row filters">
      <label>Language
        <select (change)="setLocale($any($event.target).value)">
          <option value="">All</option>
          @for (l of locales; track l) { <option [value]="l">{{ l }}</option> }
        </select></label>
      <label>Status
        <select (change)="setStatus($any($event.target).value)">
          <option value="">All</option>
          <option value="machine_draft">Machine draft</option>
          <option value="founder_checked">Checked</option>
          <option value="approved">Approved</option>
        </select></label>
      <label class="inline"><input type="checkbox" (change)="setIncludeArchived($any($event.target).checked)"> Show archived</label>
    </div>
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as d) {
      @if (d.questions.length === 0) { <p class="empty">No questions match.</p> }
      @else {
        <table>
          <caption class="sr-only">Questions</caption>
          <thead><tr><th scope="col">Title</th><th scope="col">Category</th><th scope="col">Ages</th><th scope="col">Translations</th></tr></thead>
          <tbody>
          @for (q of d.questions; track q.id) {
            <tr>
              <td><a [routerLink]="['/questions', q.id]">{{ titleOf(q) }}</a>@if (q.isFree) { <span class="tag">free</span> }@if (q.archived) { <span class="tag">archived</span> }</td>
              <td>{{ categoryName(d.categories, q.categoryId) }}</td>
              <td>{{ q.ageBands.join(', ') }}</td>
              <td>@for (t of q.translations; track t.locale) { <app-status-badge [status]="t.status" [locale]="t.locale" /><app-checks-badge [checks]="t.checks" /> }
                  @if (q.translations.length === 0) { <span class="muted">none yet</span> }</td>
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class QuestionListComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly locales = LOCALES;
  readonly state = new AsyncState<ListData>();
  private readonly locale = signal<Locale | ''>('');
  private readonly status = signal<TranslationStatus | ''>('');
  private readonly includeArchived = signal(false);
  readonly filter = computed(() => ({ locale: this.locale(), status: this.status(), includeArchived: this.includeArchived() }));

  ngOnInit(): void { this.load(); }
  setLocale(v: Locale | ''): void { this.locale.set(v); this.load(); }
  setIncludeArchived(v: boolean): void { this.includeArchived.set(v); this.load(); }
  setStatus(v: TranslationStatus | ''): void { this.status.set(v); this.load(); }

  private load(): void {
    this.state.run(forkJoin({ questions: this.api.questions(this.filter()), categories: this.api.categories() }));
  }
  titleOf(q: QuestionSummary): string {
    return (q.translations.find((t) => t.locale === 'mk') ?? q.translations[0])?.title || '(untitled)';
  }
  categoryName(cats: Category[], id: string): string {
    const c = cats.find((x) => x.id === id);
    return c ? c.names.en || c.names.mk || c.slug : '—';
  }
}
