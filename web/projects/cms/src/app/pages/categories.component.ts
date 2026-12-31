import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { errorMessage } from '../core/errors';
import { createStatusMessage } from '../core/status-message';
import { SessionService } from '../core/session.service';
import { Category, LOCALES, Locale, MediaAsset } from '../models';
import { MediaPickerComponent } from '../shared/media-picker.component';

@Component({
  selector: 'app-categories',
  standalone: true,
  imports: [ReactiveFormsModule, MediaPickerComponent],
  template: `
    <h1>Categories</h1>
    @if (caps().review) {
      <form [formGroup]="createForm" (ngSubmit)="create()" class="row filters">
        <label>Slug <input formControlName="slug" maxlength="64" pattern="[a-z0-9\\-]+" required aria-describedby="slug-help"></label>
        <label>Sort order <input type="number" formControlName="sortOrder"></label>
        <button type="submit">Create category</button>
      </form>
      <p id="slug-help" class="muted">Slug: lower-case letters, digits and hyphens. Names are set below after creating.</p>
    } @else { <p class="muted">Creating and renaming categories needs the Reviewer or Admin role.</p> }
    @if (message()) { <p [class]="messageIsError() ? 'error' : 'ok'" [attr.role]="messageIsError() ? 'alert' : 'status'">{{ message() }}</p> }
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as cats) {
      @if (cats.length === 0) { <p class="empty">No categories yet.</p> }
      @else {
        <table>
          <caption class="sr-only">Categories</caption>
          <thead><tr><th scope="col">Slug</th><th scope="col">Order</th><th scope="col">Name (mk)</th><th scope="col">Name (en)</th><th scope="col">Alt text (mk)</th><th scope="col">Alt text (en)</th><th scope="col">Cover image</th><th scope="col"><span class="sr-only">Actions</span></th></tr></thead>
          <tbody>
          @for (c of cats; track c.id) {
            <tr>
              <td>{{ c.slug }}</td><td>{{ c.sortOrder }}</td>
              @for (l of locales; track l) {
                <td><input [attr.aria-label]="'Name (' + l + ') for ' + c.slug" [value]="c.names[l] ?? ''" [disabled]="!caps().review"
                           maxlength="100" (input)="edit(c.id, l, $any($event.target).value)"></td>
              }
              @for (l of locales; track l) {
                <td><input [attr.aria-label]="'Cover alt text (' + l + ') for ' + c.slug" [value]="c.imageAlts?.[l] ?? ''" [disabled]="!caps().review"
                           maxlength="200" (input)="editAlt(c.id, l, $any($event.target).value)"></td>
              }
              <td><app-media-picker [assets]="media()" [current]="assetOf(c.coverMediaId)" [editable]="caps().review" [busy]="busy()"
                                    label="Cover" missing="No cover" (chosen)="setCover(c, $event)" (cleared)="setCover(c, null)" /></td>
              <td>@if (caps().review) { <button type="button" (click)="saveNames(c)">Save names and alt text</button> }</td>
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class CategoriesComponent implements OnInit {
  private readonly api = inject(ApiClient);
  readonly caps = inject(SessionService).caps;
  readonly locales = LOCALES;
  readonly state = new AsyncState<Category[]>();
  private readonly status = createStatusMessage();
  readonly message = this.status.message;
  readonly messageIsError = this.status.messageIsError;
  private readonly say = this.status.say;
  readonly media = signal<MediaAsset[]>([]);
  readonly busy = signal(false);
  private readonly edits = new Map<string, Partial<Record<Locale, string>>>();
  private readonly altEdits = new Map<string, Partial<Record<Locale, string>>>();
  readonly createForm = inject(FormBuilder).nonNullable.group({
    slug: ['', [Validators.required, Validators.pattern(/^[a-z0-9-]{1,64}$/)]],
    sortOrder: [0],
  });

  ngOnInit(): void { this.reload(); }

  edit(id: string, locale: Locale, value: string): void {
    this.edits.set(id, { ...this.edits.get(id), [locale]: value });
  }

  editAlt(id: string, locale: Locale, value: string): void {
    this.altEdits.set(id, { ...this.altEdits.get(id), [locale]: value });
  }

  assetOf(id: string | null | undefined): MediaAsset | null { return this.media().find((a) => a.id === id) ?? null; }

  setCover(c: Category, mediaId: string | null): void {
    this.busy.set(true);
    this.api.setCategoryCover(c.id, mediaId || null).subscribe({
      next: () => { this.busy.set(false); this.say(mediaId ? `Cover set for ${c.slug}.` : `Cover removed for ${c.slug}.`, false); this.reload(); },
      error: (e: unknown) => { this.busy.set(false); this.say(errorMessage(e), true); },
    });
  }

  create(): void {
    if (this.createForm.invalid) { this.createForm.markAllAsTouched(); this.say('Slug must be 1-64 lower-case letters, digits or hyphens.', true); return; }
    this.api.createCategory(this.createForm.getRawValue()).subscribe({
      next: () => { this.say('Category created.', false); this.createForm.reset({ slug: '', sortOrder: 0 }); this.reload(); },
      error: (e: unknown) => this.say(errorMessage(e), true),
    });
  }

  saveNames(c: Category): void {
    const changes = this.edits.get(c.id) ?? {};
    const alts = this.altEdits.get(c.id) ?? {};
    // A language needs a name to be saved; an edited alt text is sent with it (empty clears it).
    const calls = LOCALES.filter((l) => {
      const name = (changes[l] ?? c.names[l] ?? '').trim();
      const nameChanged = !!changes[l]?.trim() && name !== c.names[l];
      const altChanged = alts[l] !== undefined && alts[l]!.trim() !== (c.imageAlts?.[l] ?? '');
      return !!name && (nameChanged || altChanged);
    }).map((l) => this.api.setCategoryName(c.id, l, (changes[l] ?? c.names[l] ?? '').trim(), alts[l] === undefined ? undefined : alts[l]!.trim()));
    if (calls.length === 0) { this.say('No changes to save.', false); return; }
    forkJoin(calls).subscribe({
      next: () => { this.edits.delete(c.id); this.altEdits.delete(c.id); this.say(`Names saved for ${c.slug}.`, false); this.reload(); },
      error: (e: unknown) => this.say(errorMessage(e), true),
    });
  }

  private reload(): void {
    this.state.run(this.api.categories());
    this.api.mediaList().subscribe({ next: (m) => this.media.set(m), error: () => this.media.set([]) });
  }
}
