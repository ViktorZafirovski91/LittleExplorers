import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, forkJoin, of } from 'rxjs';
import { ApiClient } from '../core/api-client';
import { CONFLICT_MESSAGE, errorMessage, isConflict } from '../core/errors';
import { SessionService } from '../core/session.service';
import { AGE_BANDS, AgeBand, Capabilities, Category, LOCALES, Locale, MediaAsset, Question, QuestionRequest } from '../models';
import { MediaPickerComponent } from '../shared/media-picker.component';
import { TranslationPanelComponent } from './translation-panel.component';

@Component({
  selector: 'app-question-editor',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, TranslationPanelComponent, MediaPickerComponent],
  template: `
    <p><a routerLink="/questions">Back to questions</a></p>
    <h1>{{ id() ? 'Edit question' : 'New question' }}</h1>
    @if (loading()) { <p aria-live="polite">Loading…</p> }
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (conflict()) { <button type="button" (click)="load()">Reload latest version</button> }
    @if (!loading()) {
      @if (question(); as aq) {
        @if (aq.archived) {
          <p class="notice" role="status">This question is archived. It is left out of new releases and cannot be edited until it is restored.</p>
        }
        @if (caps().review) {
          @if (confirmingArchive()) {
            <span role="group" aria-label="Confirm archive or restore">
              {{ aq.archived ? 'Restore this question so it can be edited and published again?' : 'Archive this question? It is left out of future releases; nothing is deleted.' }}
              <button type="button" (click)="toggleArchive(aq)" [disabled]="busy()">{{ aq.archived ? 'Confirm restore' : 'Confirm archive' }}</button>
              <button type="button" class="link" (click)="confirmingArchive.set(false)">Cancel</button></span>
          } @else {
            <button type="button" (click)="confirmingArchive.set(true)" [disabled]="busy()">{{ aq.archived ? 'Restore question' : 'Archive question' }}</button>
          }
          @if (archiveError()) { <p class="error" role="alert">{{ archiveError() }}</p> }
        }
      }
      <section aria-labelledby="meta-h">
        <h2 id="meta-h">Details</h2>
        <p class="muted">Changing the details or sources sends checked and approved translations back to draft for review.</p>
        <form [formGroup]="meta" (ngSubmit)="saveMeta()" class="stack narrow">
          <label>Category
            <select formControlName="categoryId" required>
              <option value="" disabled>Choose a category</option>
              @for (c of categories(); track c.id) { <option [value]="c.id">{{ c.names.en || c.names.mk || c.slug }}</option> }
            </select></label>
          <label>Tags (comma separated, up to 10) <input formControlName="tags"></label>
          <fieldset><legend>Age bands</legend>
            @for (b of ageBands; track b) {
              <label class="inline"><input type="checkbox" [checked]="meta.controls.ageBands.value.includes(b)" (change)="toggleBand(b)"> {{ b }}</label>
            }</fieldset>
          <label class="inline"><input type="checkbox" formControlName="isFree"> Free tier</label>
          @if (metaError()) { <p class="error" role="alert">{{ metaError() }}</p> }
          @if (editCaps().write) { <button type="submit" [disabled]="busy()">{{ id() ? 'Save details' : 'Create question' }}</button> }
        </form>
      </section>

      @if (question(); as q) {
        <section aria-labelledby="img-h">
          <h2 id="img-h">Hero image</h2>
          <p class="muted">Attaching or removing the image sends checked and approved translations back to draft. Alt text and caption are set per language below. No image preview is shown here (metadata only).</p>
          <app-media-picker [assets]="media()" [current]="assetOf(q.heroMediaId)" [editable]="editCaps().write" [busy]="busy()" label="Hero image"
                            missing="No hero image." (chosen)="setHero($event)" (cleared)="setHero(null)" />
          @if (imageError()) { <p class="error" role="alert">{{ imageError() }}</p> }
        </section>

        <section aria-labelledby="src-h">
          <h2 id="src-h">Sources</h2>
          @if (q.sources.length === 0) { <p class="empty">No sources yet. At least one is needed before a translation can be checked.</p> }
          <ul>
            @for (s of q.sources; track s.id) {
              <li>{{ s.citation }}@if (s.url) { (<a [href]="s.url" rel="noopener noreferrer" target="_blank">link</a>) } , checked {{ s.dateChecked }}
                @if (editCaps().write) { <button type="button" class="link" (click)="removeSource(s.id)">Remove source</button> }</li>
            }
          </ul>
          @if (editCaps().write) {
            <form [formGroup]="sourceForm" (ngSubmit)="addSource()" class="stack narrow">
              <label>Citation <input formControlName="citation" maxlength="500" required></label>
              <label>URL (optional) <input type="url" formControlName="url" maxlength="500" placeholder="https://"></label>
              <label>Date checked <input type="date" formControlName="dateChecked" required></label>
              @if (sourceError()) { <p class="error" role="alert">{{ sourceError() }}</p> }
              <button type="submit" [disabled]="busy()">Add source</button>
            </form>
          }
        </section>

        <section aria-labelledby="tr-h">
          <h2 id="tr-h">Translations</h2>
          <div role="tablist" aria-label="Language" class="tabs">
            @for (l of locales; track l) {
              <button type="button" role="tab" [id]="'tab-' + l" [attr.aria-selected]="locale() === l" [attr.aria-controls]="'panel-' + l"
                      [tabindex]="locale() === l ? 0 : -1" (click)="locale.set(l)" (keydown.arrowright)="locale.set(other(l))" (keydown.arrowleft)="locale.set(other(l))">
                {{ l === 'mk' ? 'Macedonian (mk)' : 'English (en)' }}</button>
            }
          </div>
          @for (l of locales; track l) {
            <div role="tabpanel" [id]="'panel-' + l" [attr.aria-labelledby]="'tab-' + l" [hidden]="locale() !== l">
              <app-translation-panel [questionId]="q.id" [locale]="l" [translation]="translationOf(q, l)" [caps]="editCaps()"
                                     (changed)="load(false)" (reloadRequested)="load()" />
            </div>
          }
        </section>
      } @else if (!id()) { <p class="muted">Save the question first; then add sources and translations.</p> }
    }`,
})
export class QuestionEditorComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly caps = inject(SessionService).caps;
  /** Archived questions cannot be edited or re-reviewed, so the edit and review controls are hidden until restored. */
  readonly editCaps = computed<Capabilities>(() => this.question()?.archived ? { ...this.caps(), write: false, review: false } : this.caps());

  readonly ageBands = AGE_BANDS;
  readonly locales = LOCALES;
  readonly id = signal<string | null>(null);
  readonly question = signal<Question | null>(null);
  readonly categories = signal<Category[]>([]);
  readonly locale = signal<Locale>('mk');
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly conflict = signal(false);
  readonly metaError = signal('');
  readonly sourceError = signal('');
  readonly archiveError = signal('');
  readonly imageError = signal('');
  readonly media = signal<MediaAsset[]>([]);
  readonly confirmingArchive = signal(false);

  readonly meta = this.fb.group({
    categoryId: ['', Validators.required],
    tags: [''],
    ageBands: [[] as AgeBand[]],
    isFree: [false],
  });
  readonly sourceForm = this.fb.group({
    citation: ['', [Validators.required, Validators.maxLength(500)]],
    url: ['', Validators.pattern(/^$|^https?:\/\/\S+$/)],
    dateChecked: [new Date().toISOString().slice(0, 10), Validators.required],
  });

  ngOnInit(): void {
    this.id.set(this.route.snapshot.paramMap.get('id'));
    const wanted = this.route.snapshot.queryParamMap.get('locale');
    if (wanted === 'mk' || wanted === 'en') this.locale.set(wanted);
    this.load();
  }

  other(l: Locale): Locale { return l === 'mk' ? 'en' : 'mk'; }
  translationOf(q: Question, l: Locale) { return q.translations.find((t) => t.locale === l) ?? null; }

  /** Loads categories and (when editing) the question. `showSpinner=false` refreshes in place so open tabs keep their state. */
  load(showSpinner = true): void {
    if (showSpinner) this.loading.set(true);
    this.error.set(null);
    this.conflict.set(false);
    const id = this.id();
    // The media list is a convenience: the editor still works when it cannot be loaded.
    const media = this.api.mediaList().pipe(catchError(() => of([] as MediaAsset[])));
    forkJoin({ categories: this.api.categories(), question: id ? this.api.question(id) : [null], media }).subscribe({
      next: ({ categories, question, media }) => {
        this.categories.set(categories);
        this.media.set(media);
        this.question.set(question);
        if (question) this.meta.reset({ categoryId: question.categoryId, tags: question.tags.join(', '), ageBands: question.ageBands, isFree: question.isFree });
        this.loading.set(false);
      },
      error: (e: unknown) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  assetOf(id: string | null | undefined): MediaAsset | null { return this.media().find((a) => a.id === id) ?? null; }

  setHero(mediaId: string | null): void {
    const id = this.id();
    if (!id) return;
    this.imageError.set('');
    this.busy.set(true);
    this.api.setQuestionHero(id, mediaId || null).subscribe({
      next: () => { this.busy.set(false); this.load(false); },
      error: (e: unknown) => this.fail(e, this.imageError),
    });
  }

  toggleBand(b: AgeBand): void {
    const cur = this.meta.controls.ageBands.value;
    this.meta.controls.ageBands.setValue(cur.includes(b) ? cur.filter((x) => x !== b) : AGE_BANDS.filter((x) => x === b || cur.includes(x)));
    this.meta.markAsDirty();
  }

  saveMeta(): void {
    const v = this.meta.getRawValue();
    const tags = v.tags.split(',').map((t) => t.trim()).filter(Boolean);
    if (!v.categoryId) { this.metaError.set('Choose a category.'); return; }
    if (v.ageBands.length === 0) { this.metaError.set('Choose at least one age band.'); return; }
    if (tags.length > 10 || tags.some((t) => t.length > 32)) { this.metaError.set('At most 10 tags, each up to 32 characters.'); return; }
    this.metaError.set('');
    const req: QuestionRequest = { categoryId: v.categoryId, tags, ageBands: v.ageBands, isFree: v.isFree };
    const id = this.id();
    this.busy.set(true);
    if (id === null) {
      this.api.createQuestion(req).subscribe({
        next: (r) => { this.busy.set(false); void this.router.navigate(['/questions', r.id]); },
        error: (e: unknown) => { this.busy.set(false); this.metaError.set(errorMessage(e)); },
      });
    } else {
      this.api.updateQuestion(id, req).subscribe({
        next: () => { this.busy.set(false); this.load(false); },
        error: (e: unknown) => this.fail(e, this.metaError),
      });
    }
  }

  addSource(): void {
    const id = this.id();
    if (!id) return;
    if (this.sourceForm.invalid) { this.sourceForm.markAllAsTouched(); this.sourceError.set('A citation, a valid http(s) URL (optional) and a date are required.'); return; }
    this.sourceError.set('');
    const v = this.sourceForm.getRawValue();
    this.busy.set(true);
    this.api.addSource(id, { citation: v.citation.trim(), url: v.url.trim() || null, dateChecked: v.dateChecked }).subscribe({
      next: () => { this.busy.set(false); this.sourceForm.controls.citation.reset(''); this.sourceForm.controls.url.reset(''); this.load(false); },
      error: (e: unknown) => this.fail(e, this.sourceError),
    });
  }

  removeSource(sourceId: string): void {
    const id = this.id();
    if (!id) return;
    this.busy.set(true);
    this.api.removeSource(id, sourceId).subscribe({
      next: () => { this.busy.set(false); this.load(false); },
      error: (e: unknown) => this.fail(e, this.sourceError),
    });
  }

  toggleArchive(q: Question): void {
    this.busy.set(true);
    this.archiveError.set('');
    (q.archived ? this.api.restoreQuestion(q.id) : this.api.archiveQuestion(q.id)).subscribe({
      next: () => { this.busy.set(false); this.confirmingArchive.set(false); this.load(false); },
      error: (e: unknown) => { this.confirmingArchive.set(false); this.fail(e, this.archiveError); },
    });
  }

  private fail(e: unknown, target: { set(v: string): void }): void {
    this.busy.set(false);
    if (isConflict(e)) { this.conflict.set(true); target.set(`${CONFLICT_MESSAGE} (${errorMessage(e)})`); }
    else target.set(errorMessage(e));
  }
}
