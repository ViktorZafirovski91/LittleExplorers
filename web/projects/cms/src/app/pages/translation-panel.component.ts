import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { ApiClient } from '../core/api-client';
import { CHECKS_UNACKNOWLEDGED_MESSAGE, CONFLICT_MESSAGE, errorMessage, isChecksUnacknowledged, isConflict } from '../core/errors';
import { ACK_NOTE_MIN, Capabilities, FINDING_SEVERITIES, Finding, FindingSeverity, Locale, QuizItem, QuizKind, Revision, SOURCE_LOCALE, Translation, TranslationChecks, TranslationMethod, TranslationRequest } from '../models';
import { validateQuiz } from '../shared/quiz';
import { StatusBadgeComponent } from '../shared/status-badge.component';

type QuizGroup = FormGroup<{
  kind: FormControl<QuizKind>;
  prompt: FormControl<string>;
  options: FormArray<FormControl<string>>;
  correctIndex: FormControl<number>;
  layer: FormControl<number>;
}>;

export const LAYER_STEPS = ['The simple story', 'A bit deeper', 'The big picture'] as const;
export const PREVIEW_BANDS = [{ layers: 1, label: 'Ages 5-7' }, { layers: 2, label: 'Ages 8-10' }, { layers: 3, label: 'Ages 11-12' }] as const;

const SEVERITY_VIEW: Record<FindingSeverity, { icon: string; heading: string; label: string }> = {
  error: { icon: '✖', heading: 'Errors', label: 'Error' },
  warning: { icon: '⚠', heading: 'Warnings', label: 'Warning' },
  info: { icon: 'ℹ', heading: 'Notes', label: 'Note' },
};

const TRUE_FALSE_DEFAULTS: Record<Locale, [string, string]> = { mk: ['Точно', 'Неточно'], en: ['True', 'False'] };

/** One language of a question: text, quiz, save / check / approve and revision history. */
@Component({
  selector: 'app-translation-panel',
  standalone: true,
  imports: [ReactiveFormsModule, DatePipe, StatusBadgeComponent],
  template: `
    <div class="row">
      <h3>Text ({{ locale() }})</h3>
      @if (translation(); as t) {
        <app-status-badge [status]="t.status" /> <span class="muted">revision {{ t.revision }}@if (t.authorName) { , author {{ t.authorName }} }</span>
      } @else { <span class="muted">Not written yet</span> }
    </div>
    <form [formGroup]="form" (ngSubmit)="save()" class="stack">
      <label>Title <input formControlName="title" maxlength="200" required></label>
      <label>Short answer <textarea formControlName="shortAnswer" rows="2" maxlength="500" required></textarea></label>
      <label>Layer 1, ages 5-7: the simple story <textarea formControlName="level5To7" rows="4" maxlength="2000" required></textarea></label>
      <small class="muted" aria-live="polite">{{ form.controls.level5To7.value.length }} / 2000</small>
      <label>Layer 2, ages 8-10: adds to layer 1, do not repeat it <textarea formControlName="level8To10" rows="4" maxlength="2000" required></textarea></label>
      <small class="muted" aria-live="polite">{{ form.controls.level8To10.value.length }} / 2000</small>
      <label>Layer 3, ages 11-12: adds to layers 1 and 2 <textarea formControlName="level11To12" rows="4" maxlength="2000" required></textarea></label>
      <small class="muted" aria-live="polite">{{ form.controls.level11To12.value.length }} / 2000</small>
      <label>Learning objective <input formControlName="learningObjective" maxlength="500"></label>
      <label>Image alt text (describes the hero image; needed to publish a question with an image) <input formControlName="imageAlt" maxlength="200"></label>
      <label>Image caption (optional) <input formControlName="imageCaption" maxlength="300"></label>
      <div class="row filters">
        <label>Method
          <select formControlName="method">
            @for (m of methods(); track m) { <option [value]="m">{{ m }}</option> }
          </select></label>
        <label>Engine <input formControlName="engine" maxlength="64" placeholder="e.g. engine name"></label>
      </div>

      <fieldset><legend>Quiz</legend>
        @for (q of quiz.controls; track q; let qi = $index) {
          <div class="card" [formGroup]="q">
            <div class="row filters">
              <label>Type
                <select formControlName="kind" (change)="kindChanged(q)">
                  <option value="true_false">True / false</option>
                  <option value="multiple_choice">Multiple choice</option>
                </select></label>
              <label>Layer
                <select formControlName="layer" [attr.aria-label]="'Layer of quiz item ' + (qi + 1)">
                  <option [ngValue]="1">1</option><option [ngValue]="2">2</option><option [ngValue]="3">3</option>
                </select></label>
              <button type="button" class="link" (click)="removeQuiz(qi)">Remove item {{ qi + 1 }}</button>
            </div>
            <label>Question {{ qi + 1 }} <input formControlName="prompt" maxlength="300"></label>
            <fieldset><legend>Options (select the correct one)</legend>
              @for (o of q.controls.options.controls; track o; let oi = $index) {
                <div class="row">
                  <input type="radio" [name]="locale() + '-correct-' + qi" [checked]="q.controls.correctIndex.value === oi"
                         [attr.aria-label]="'Option ' + (oi + 1) + ' is correct'" (change)="setCorrect(q, oi)">
                  <input [formControl]="o" [attr.aria-label]="'Option ' + (oi + 1) + ' of question ' + (qi + 1)" maxlength="200">
                  @if (q.controls.kind.value === 'multiple_choice' && q.controls.options.length > 2) {
                    <button type="button" class="link" (click)="removeOption(q, oi)">Remove option {{ oi + 1 }}</button>
                  }
                </div>
              }
              @if (q.controls.kind.value === 'multiple_choice' && q.controls.options.length < 4) {
                <button type="button" (click)="addOption(q)">Add option</button>
              }
            </fieldset>
          </div>
        }
        <button type="button" (click)="addQuiz()">Add quiz item</button>
      </fieldset>

      <section class="card" aria-labelledby="preview-h">
        <h4 id="preview-h">Preview as</h4>
        <div class="row" role="group" aria-label="Preview as">
          @for (b of bands; track b.layers) {
            <button type="button" [attr.aria-pressed]="previewLayers() === b.layers" (click)="previewLayers.set(b.layers)">{{ b.label }}</button>
          }
        </div>
        <div class="preview" data-testid="preview">
          <p class="preview-short">{{ form.controls.shortAnswer.value }}</p>
          @for (l of previewTexts(); track $index) {
            <h5>{{ steps[$index] }}</h5>
            <p class="preview-layer">{{ l }}</p>
          }
          <p class="muted preview-quiz">{{ previewQuizCount() }} quiz {{ previewQuizCount() === 1 ? 'item' : 'items' }} for this age group</p>
        </div>
      </section>

      @for (e of problems(); track e) { <p class="error" role="alert">{{ e }}</p> }
      @if (notice()) { <p class="ok" role="status">{{ notice() }}</p> }
      @if (conflict()) { <button type="button" (click)="reloadRequested.emit()">Reload latest version</button> }

      <div class="row">
        @if (caps().write) { <button type="submit" [disabled]="busy()">Save draft</button> }
        @if (caps().review && translation(); as t) {
          <button type="button" (click)="check()" [disabled]="busy() || form.dirty || t.status !== 'machine_draft' || needsAck()" [attr.aria-describedby]="needsAck() ? 'ack-hint-' + locale() : null">Check</button>
          <button type="button" (click)="approve()" [disabled]="busy() || form.dirty || t.status !== 'founder_checked' || needsAck()" [attr.aria-describedby]="needsAck() ? 'ack-hint-' + locale() : null">Approve</button>
        }
      </div>
      @if (form.dirty && translation()) { <p class="muted">Save your changes before checking or approving.</p> }
      @if (needsAck()) { <p class="muted" [id]="'ack-hint-' + locale()">Acknowledge the automatic check findings below to enable Check and Approve.</p> }
      @if (!caps().write) { <p class="muted">Editing needs the Author, Reviewer or Admin role.</p> }
    </form>

    @if (translation()) {
      <section [attr.aria-labelledby]="'checks-h-' + locale()">
        <h4 [id]="'checks-h-' + locale()">Automatic checks</h4>
        @if (checksError()) { <p class="error" role="alert">{{ checksError() }}</p> }
        @if (checks(); as c) {
          @if (c.findings.length === 0) { <p class="ok">✔ No findings.</p> }
          @for (g of groups(); track g.severity) {
            <h5>{{ g.view.icon }} {{ g.view.heading }} ({{ g.items.length }})</h5>
            <ul class="findings">
              @for (f of g.items; track $index) {
                <li><strong>{{ g.view.label }}:</strong> {{ f.message }}
                  <small class="muted">({{ f.field }})</small>
                  <dl class="excerpts">
                    <dt>Macedonian (source)</dt><dd lang="mk">{{ f.sourceExcerpt }}</dd>
                    <dt>This translation</dt><dd [lang]="locale()">{{ f.targetExcerpt }}</dd>
                  </dl></li>
              }
            </ul>
          }
          @if (c.acknowledgement; as a) {
            <p class="ok" role="status">✔ Acknowledged by {{ a.by }} on {{ a.at | date: 'medium' }}: {{ a.note }}</p>
          }
          @if (c.requiresAcknowledgement) {
            @if (caps().review) {
              <form (ngSubmit)="acknowledge()" class="stack">
                <label>Acknowledgement note (at least {{ ackMin }} characters)
                  <textarea [formControl]="ackNote" rows="2" maxlength="500" aria-describedby="ack-help"></textarea></label>
                <p id="ack-help" class="muted">Say why these findings are acceptable. Your name and the time are recorded.</p>
                @if (ackProblem()) { <p class="error" role="alert">{{ ackProblem() }}</p> }
                <div><button type="submit" [disabled]="busy() || form.dirty">Acknowledge findings</button></div>
              </form>
            } @else { <p class="muted">A Reviewer or Admin must acknowledge these findings before this text can be checked or approved.</p> }
          }
        } @else if (!checksError()) { <p aria-live="polite" class="muted">Loading checks…</p> }
      </section>
      <details (toggle)="toggleHistory($any($event.target).open)">
        <summary>Revision history</summary>
        @if (history() === null) { <p aria-live="polite">Loading…</p> }
        @else if (history()!.length === 0) { <p class="empty">No revisions.</p> }
        @else {
          <table><thead><tr><th scope="col">Rev</th><th scope="col">Action</th><th scope="col">Who</th><th scope="col">When</th></tr></thead>
            <tbody>@for (r of history(); track $index) {
              <tr><td>{{ r.revision }}</td><td>{{ r.action }}</td><td>{{ r.actorName }}</td><td>{{ r.at | date: 'medium' }}</td></tr>
            }</tbody></table>
        }
      </details>
    }`,
})
export class TranslationPanelComponent {
  private readonly api = inject(ApiClient);
  private readonly fb = inject(FormBuilder).nonNullable;

  readonly questionId = input.required<string>();
  readonly locale = input.required<Locale>();
  readonly translation = input<Translation | null>(null);
  readonly caps = input.required<Capabilities>();
  /** Something changed on the server (save/check/approve): parent should reload the question. */
  readonly changed = output<void>();
  readonly reloadRequested = output<void>();

  readonly methods = computed<TranslationMethod[]>(() => (this.locale() === SOURCE_LOCALE ? ['original'] : ['machine', 'machine_edited']));
  readonly form = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    shortAnswer: ['', [Validators.required, Validators.maxLength(500)]],
    level5To7: ['', [Validators.required, Validators.maxLength(2000)]],
    level8To10: ['', [Validators.required, Validators.maxLength(2000)]],
    level11To12: ['', [Validators.required, Validators.maxLength(2000)]],
    learningObjective: ['', Validators.maxLength(500)],
    imageAlt: ['', Validators.maxLength(200)],
    imageCaption: ['', Validators.maxLength(300)],
    method: ['original' as TranslationMethod],
    engine: [''],
    quiz: this.fb.array<QuizGroup>([]),
  });
  readonly steps = LAYER_STEPS;
  readonly bands = PREVIEW_BANDS;
  readonly previewLayers = signal(1);
  readonly busy = signal(false);
  readonly problems = signal<string[]>([]);
  readonly notice = signal('');
  readonly conflict = signal(false);
  readonly history = signal<Revision[] | null>(null);
  readonly checks = signal<TranslationChecks | null>(null);
  readonly checksError = signal('');
  readonly ackProblem = signal('');
  readonly ackNote = new FormControl('', { nonNullable: true });
  readonly ackMin = ACK_NOTE_MIN;
  /** Findings exist that need an acknowledgement before Check/Approve (the API enforces it too). */
  readonly needsAck = computed(() => this.checks()?.requiresAcknowledgement === true);
  readonly groups = computed(() => {
    const items = this.checks()?.findings ?? [];
    return FINDING_SEVERITIES.map((severity) => ({ severity, view: SEVERITY_VIEW[severity], items: items.filter((f: Finding) => f.severity === severity) }))
      .filter((g) => g.items.length > 0);
  });

  /** Layer texts (simplest first) a child of the previewed band sees. */
  previewTexts(): string[] {
    const v = this.form.getRawValue();
    return [v.level5To7, v.level8To10, v.level11To12].slice(0, this.previewLayers());
  }
  previewQuizCount(): number { return this.quiz.controls.filter((q) => q.controls.layer.value <= this.previewLayers()).length; }

  constructor() {
    effect(() => {
      const t = this.translation();
      const locale = this.locale();
      untracked(() => {
        // A reload that did not change this locale (e.g. a source was added, or another locale was checked) must not wipe
        // unsaved edits: reset only when the server copy really changed (revision/updatedAt) or there is nothing to lose.
        const key = `${locale}|${t?.revision ?? ''}|${t?.updatedAt ?? ''}`;
        const changed = key !== this.loadedKey;
        if (changed || this.form.pristine) {
          this.loadedKey = key;
          this.reset(t, locale);
        }
      });
    });
    effect(() => {
      const t = this.translation();
      const key = `${this.questionId()}|${this.locale()}|${t?.revision ?? ''}|${t?.updatedAt ?? ''}`;
      untracked(() => {
        if (key === this.checksKey) return;
        this.checksKey = key;
        this.ackNote.reset('');
        this.ackProblem.set('');
        if (t) this.loadChecks(); else this.checks.set(null);
      });
    });
  }
  private loadedKey: string | null = null;
  private checksKey: string | null = null;

  get quiz(): FormArray<QuizGroup> { return this.form.controls.quiz; }

  private reset(t: Translation | null, locale: Locale): void {
    this.quiz.clear();
    (t?.quiz ?? []).forEach((q) => this.quiz.push(this.quizGroup(q)));
    this.form.reset({
      title: t?.title ?? '', shortAnswer: t?.shortAnswer ?? '', level5To7: t?.level5To7 ?? '', level8To10: t?.level8To10 ?? '',
      level11To12: t?.level11To12 ?? '', learningObjective: t?.learningObjective ?? '', imageAlt: t?.imageAlt ?? '', imageCaption: t?.imageCaption ?? '',
      method: t?.method ?? (locale === SOURCE_LOCALE ? 'original' : 'machine'), engine: t?.engine ?? '',
    });
    this.history.set(null);
  }

  private quizGroup(q: QuizItem): QuizGroup {
    return this.fb.group({
      kind: [q.kind], prompt: [q.prompt],
      options: this.fb.array(q.options.map((o) => this.fb.control(o))),
      correctIndex: [q.correctIndex],
      layer: [q.layer ?? 1],
    });
  }

  addQuiz(): void {
    this.quiz.push(this.quizGroup({ kind: 'true_false', prompt: '', options: [...TRUE_FALSE_DEFAULTS[this.locale()]], correctIndex: 0, layer: 1 }));
    this.quiz.markAsDirty();
  }
  removeQuiz(i: number): void { this.quiz.removeAt(i); this.quiz.markAsDirty(); }
  addOption(q: QuizGroup): void { q.controls.options.push(this.fb.control('')); this.quiz.markAsDirty(); }
  removeOption(q: QuizGroup, i: number): void {
    q.controls.options.removeAt(i);
    const c = q.controls.correctIndex;
    if (c.value >= q.controls.options.length || c.value === i) c.setValue(0);
    this.quiz.markAsDirty();
  }
  setCorrect(q: QuizGroup, i: number): void { q.controls.correctIndex.setValue(i); this.quiz.markAsDirty(); }
  kindChanged(q: QuizGroup): void {
    const opts = q.controls.options;
    if (q.controls.kind.value === 'true_false') {
      opts.clear();
      TRUE_FALSE_DEFAULTS[this.locale()].forEach((o) => opts.push(this.fb.control(o)));
    }
    q.controls.correctIndex.setValue(0);
    this.quiz.markAsDirty();
  }

  /** Current form content as the API request (also used by tests). */
  payload(): TranslationRequest {
    const v = this.form.getRawValue();
    return {
      title: v.title, shortAnswer: v.shortAnswer, level5To7: v.level5To7, level8To10: v.level8To10, level11To12: v.level11To12,
      learningObjective: v.learningObjective, imageAlt: v.imageAlt.trim(), imageCaption: v.imageCaption.trim(), method: v.method, engine: v.engine.trim() || null,
      quiz: v.quiz.map((q) => ({ kind: q.kind, prompt: q.prompt, options: q.options, correctIndex: q.correctIndex, layer: q.layer })),
    };
  }

  save(): void {
    this.notice.set('');
    this.conflict.set(false);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.problems.set(['Fill in the title, short answer and all three explanations (within the length limits).']);
      return;
    }
    const req = this.payload();
    const quizErrors = validateQuiz(req.quiz);
    if (quizErrors.length) { this.problems.set(quizErrors); return; }
    this.problems.set([]);
    this.run(this.api.saveTranslation(this.questionId(), this.locale(), req),
      (t) => `Saved as revision ${t.revision}. It is a machine draft again and needs checking.`);
  }

  check(): void { this.run(this.api.checkTranslation(this.questionId(), this.locale()), () => 'Marked as checked.'); }
  approve(): void { this.run(this.api.approveTranslation(this.questionId(), this.locale()), () => 'Approved.'); }

  private loadChecks(): void {
    this.checksError.set('');
    this.api.translationChecks(this.questionId(), this.locale()).subscribe({
      next: (c) => this.checks.set(c),
      error: (e: unknown) => { this.checks.set(null); this.checksError.set(errorMessage(e)); },
    });
  }

  acknowledge(): void {
    const note = this.ackNote.value.trim();
    if (note.length < ACK_NOTE_MIN) { this.ackProblem.set(`Write at least ${ACK_NOTE_MIN} characters explaining why the findings are acceptable.`); return; }
    this.ackProblem.set('');
    this.busy.set(true);
    this.api.acknowledgeChecks(this.questionId(), this.locale(), note).subscribe({
      next: () => { this.busy.set(false); this.ackNote.reset(''); this.notice.set('Findings acknowledged.'); this.loadChecks(); this.changed.emit(); },
      error: (e: unknown) => {
        this.busy.set(false);
        this.ackProblem.set(isConflict(e) ? `${CONFLICT_MESSAGE} (${errorMessage(e)})` : errorMessage(e));
        if (isConflict(e)) this.conflict.set(true);
      },
    });
  }

  private run(call: Observable<Translation>, success: (t: Translation) => string): void {
    this.busy.set(true);
    this.notice.set('');
    this.problems.set([]);
    this.conflict.set(false);
    call.subscribe({
      next: (t) => { this.busy.set(false); this.notice.set(success(t)); this.changed.emit(); },
      error: (e: unknown) => {
        this.busy.set(false);
        if (isChecksUnacknowledged(e)) { this.problems.set([CHECKS_UNACKNOWLEDGED_MESSAGE]); this.loadChecks(); }
        else if (isConflict(e)) { this.conflict.set(true); this.problems.set([`${CONFLICT_MESSAGE} (${errorMessage(e)})`]); }
        else this.problems.set([errorMessage(e)]);
      },
    });
  }

  toggleHistory(open: boolean): void {
    if (!open || this.history() !== null) return;
    this.api.revisions(this.questionId(), this.locale()).subscribe({
      next: (r) => this.history.set(r),
      error: (e: unknown) => { this.history.set([]); this.problems.set([errorMessage(e)]); },
    });
  }
}
