import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { errorMessage } from '../core/errors';
import { createStatusMessage } from '../core/status-message';
import { SessionService } from '../core/session.service';
import { GlossaryMatchMode, GlossaryRequest, GlossaryTerm } from '../models';

/** Splits "a; b" / "a, b" / one per line into trimmed, non-empty renderings. */
export function parseAccepted(text: string): string[] {
  return text.split(/[;,\n]/).map((x) => x.trim()).filter(Boolean);
}

/** F02-R4 glossary: Macedonian terms and their accepted English renderings. Reviewer/Admin edit; everyone else reads. */
@Component({
  selector: 'app-glossary',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <h1>Glossary</h1>
    <p class="muted">When a Macedonian text contains a term below, the English must contain one of its accepted renderings, otherwise the automatic check raises a warning.@if (!caps().review) { Editing needs the Reviewer or Admin role. }</p>
    @if (caps().review) {
      <form [formGroup]="form" (ngSubmit)="save()" class="stack" aria-labelledby="gl-form-h">
        <h2 id="gl-form-h">{{ editingId() ? 'Edit term' : 'Add a term' }}</h2>
        <label>Macedonian term <input formControlName="mkTerm" maxlength="100" required lang="mk"></label>
        <label>Accepted English renderings <input formControlName="enAccepted" maxlength="300" required aria-describedby="gl-acc-help"></label>
        <p id="gl-acc-help" class="muted">Separate several renderings with a semicolon.</p>
        <label>Match
          <select formControlName="matchMode">
            <option value="exact">Exact word</option>
            <option value="prefix">Word start (for inflected forms)</option>
          </select></label>
        <label>Note (optional) <input formControlName="note" maxlength="300"></label>
        <label class="inline"><input type="checkbox" formControlName="active"> Active</label>
        <div class="row">
          <button type="submit" [disabled]="busy()">{{ editingId() ? 'Save term' : 'Add term' }}</button>
          @if (editingId()) { <button type="button" (click)="cancel()">Cancel</button> }
        </div>
      </form>
    }
    @if (message()) { <p [class]="messageIsError() ? 'error' : 'ok'" [attr.role]="messageIsError() ? 'alert' : 'status'">{{ message() }}</p> }
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as terms) {
      @if (terms.length === 0) { <p class="empty">The glossary is empty. Terms are added by a Reviewer or Admin.</p> }
      @else {
        <table>
          <caption class="sr-only">Glossary terms</caption>
          <thead><tr><th scope="col">Macedonian</th><th scope="col">Accepted English</th><th scope="col">Match</th><th scope="col">Note</th><th scope="col">State</th>
            @if (caps().review) { <th scope="col"><span class="sr-only">Actions</span></th> }</tr></thead>
          <tbody>
          @for (t of terms; track t.id) {
            <tr>
              <td lang="mk">{{ t.mkTerm }}</td><td>{{ t.enAccepted.join('; ') }}</td>
              <td>{{ t.matchMode === 'prefix' ? 'Word start' : 'Exact' }}</td><td>{{ t.note }}</td>
              <td>{{ t.active ? 'Active' : 'Inactive' }}</td>
              @if (caps().review) {
                <td><button type="button" (click)="edit(t)" [attr.aria-label]="'Edit ' + t.mkTerm">Edit</button>
                  @if (t.active) { <button type="button" (click)="deactivate(t)" [attr.aria-label]="'Deactivate ' + t.mkTerm">Deactivate</button> }</td>
              }
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class GlossaryComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly state = new AsyncState<GlossaryTerm[]>();
  private readonly status = createStatusMessage();
  readonly message = this.status.message;
  readonly messageIsError = this.status.messageIsError;
  private readonly say = this.status.say;
  readonly busy = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    mkTerm: [''], enAccepted: [''], matchMode: ['exact' as GlossaryMatchMode], note: [''], active: [true],
  });

  ngOnInit(): void { this.reload(); }

  edit(t: GlossaryTerm): void {
    this.editingId.set(t.id);
    this.form.reset({ mkTerm: t.mkTerm, enAccepted: t.enAccepted.join('; '), matchMode: t.matchMode, note: t.note ?? '', active: t.active });
  }
  cancel(): void { this.editingId.set(null); this.form.reset({ mkTerm: '', enAccepted: '', matchMode: 'exact', note: '', active: true }); }

  save(): void {
    const v = this.form.getRawValue();
    const req: GlossaryRequest = { mkTerm: v.mkTerm.trim(), enAccepted: parseAccepted(v.enAccepted), matchMode: v.matchMode, note: v.note.trim() || null, active: v.active };
    if (!req.mkTerm || req.enAccepted.length === 0) { this.say('Enter the Macedonian term and at least one accepted English rendering.', true); return; }
    const id = this.editingId();
    this.busy.set(true);
    (id ? this.api.updateGlossaryTerm(id, req) : this.api.createGlossaryTerm(req)).subscribe({
      next: () => { this.busy.set(false); this.say(id ? 'Term saved.' : 'Term added.', false); this.cancel(); this.reload(); },
      error: (e: unknown) => { this.busy.set(false); this.say(errorMessage(e), true); },
    });
  }

  deactivate(t: GlossaryTerm): void {
    this.api.deactivateGlossaryTerm(t.id).subscribe({
      next: () => { this.say(`${t.mkTerm} deactivated.`, false); this.reload(); },
      error: (e: unknown) => this.say(errorMessage(e), true),
    });
  }

  private reload(): void { this.state.run(this.api.glossary()); }
}
