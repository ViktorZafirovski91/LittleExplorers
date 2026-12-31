import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { errorMessage } from '../core/errors';
import { createStatusMessage } from '../core/status-message';
import { SessionService } from '../core/session.service';
import { MediaAsset, MediaSourceType, MediaUploadRequest, UPLOAD_SOURCE_TYPES } from '../models';
import { MediaInfoComponent } from '../shared/media-info.component';

export const MAX_IMAGE_BYTES = 5_000_000;
export const IMAGE_TYPES = ['image/png', 'image/jpeg', 'image/webp'] as const;
/** Rights fields the API requires for these source types (ADR-0012, F02-R6). */
export const RIGHTS_REQUIRED: readonly MediaSourceType[] = ['commissioned', 'licensed'];

/** Reads a file as Base64 (no data-URL prefix). */
export function toBase64(file: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(String(r.result).split(',', 2)[1] ?? '');
    r.onerror = () => reject(r.error);
    r.readAsDataURL(file);
  });
}

/**
 * Media library (ADR-0012 slice I3, placeholder art only). Metadata only, no image preview: GET /media/images/{hash} is
 * unauthenticated, answers 404 for an image that the latest published release does not use and needs a family entitlement for premium-only images, so it
 * cannot show every library image to a signed-in staff member.
 */
@Component({
  selector: 'app-media-library',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DatePipe, MediaInfoComponent],
  template: `
    <h1>Media library</h1>
    <p class="muted">Images for questions and categories. Placeholder art is generated, never real art, and a release containing it is refused for production. Image previews are not shown here (metadata only). <a routerLink="/media/rights-review">Rights review (expired and expiring images)</a></p>
    @if (message()) { <p [class]="messageIsError() ? 'error' : 'ok'" [attr.role]="messageIsError() ? 'alert' : 'status'">{{ message() }}</p> }
    @if (caps().write) {
      <section aria-labelledby="ph-h">
        <h2 id="ph-h">Create placeholder</h2>
        <form [formGroup]="placeholderForm" (ngSubmit)="createPlaceholder()" class="row filters">
          <label>Seed (any word; same seed gives the same picture) <input formControlName="seed" maxlength="100" required></label>
          <button type="submit" [disabled]="busy()">Create placeholder</button>
        </form>
      </section>
      <section aria-labelledby="up-h">
        <h2 id="up-h">Upload an image</h2>
        <form [formGroup]="uploadForm" (ngSubmit)="upload()" class="stack narrow">
          <label>File (PNG, JPEG or WebP, up to 5 MB) <input type="file" accept="image/png,image/jpeg,image/webp" (change)="pick($event)"></label>
          <label>Source type
            <select formControlName="sourceType">
              @for (t of sourceTypes; track t) { <option [value]="t">{{ t }}</option> }
            </select></label>
          <p class="muted">{{ rightsRequired() ? 'Author, licence, territory and agreement reference are required for this source type.' : 'Rights fields are optional for this source type.' }}</p>
          <label>Author <input formControlName="author" maxlength="200"></label>
          <label>Licence <input formControlName="licence" maxlength="200"></label>
          <label>Territory <input formControlName="territory" maxlength="100"></label>
          <label>Expires on (optional) <input type="date" formControlName="expiresOn"></label>
          <label>Agreement reference <input formControlName="agreementRef" maxlength="200"></label>
          <button type="submit" [disabled]="busy()">Upload</button>
        </form>
      </section>
    } @else { <p class="muted">Uploading needs the Author, Reviewer or Admin role.</p> }
    @if (state.loading()) { <p aria-live="polite">Loading…</p> }
    @if (state.error()) { <p class="error" role="alert">{{ state.error() }}</p> }
    @if (state.data(); as all) {
      @if (all.length === 0) { <p class="empty">No images yet.</p> }
      @else {
        <table>
          <caption class="sr-only">Media assets</caption>
          <thead><tr><th scope="col">Image</th><th scope="col">Size</th><th scope="col">Rights</th><th scope="col">Added</th></tr></thead>
          <tbody>
          @for (a of all; track a.id) {
            <tr>
              <td><app-media-info [asset]="a" /></td>
              <td>{{ a.sizeBytes }} bytes</td>
              <td>{{ a.author ?? '-' }} / {{ a.licence ?? '-' }} / {{ a.territory ?? '-' }}@if (a.expiresOn) { , expires {{ a.expiresOn }} }@if (a.agreementRef) { , ref {{ a.agreementRef }} }</td>
              <td>{{ a.createdAt | date: 'medium' }}</td>
            </tr>
          }
          </tbody>
        </table>
      }
    }`,
})
export class MediaLibraryComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly caps = inject(SessionService).caps;
  readonly sourceTypes = UPLOAD_SOURCE_TYPES;
  readonly state = new AsyncState<MediaAsset[]>();
  private readonly status = createStatusMessage();
  readonly message = this.status.message;
  readonly messageIsError = this.status.messageIsError;
  private readonly say = this.status.say;
  readonly busy = signal(false);
  file: File | null = null;

  readonly placeholderForm = this.fb.group({ seed: [''] });
  readonly uploadForm = this.fb.group({
    sourceType: ['commissioned' as MediaSourceType],
    author: [''], licence: [''], territory: [''], expiresOn: [''], agreementRef: [''],
  });

  ngOnInit(): void { this.reload(); }

  rightsRequired(): boolean { return RIGHTS_REQUIRED.includes(this.uploadForm.controls.sourceType.value); }

  pick(ev: Event): void { this.file = (ev.target as HTMLInputElement).files?.[0] ?? null; }

  createPlaceholder(): void {
    const seed = this.placeholderForm.controls.seed.value.trim();
    if (!seed) { this.say('Enter a seed for the placeholder.', true); return; }
    this.busy.set(true);
    this.api.createPlaceholder(seed).subscribe({
      next: () => this.done('Placeholder created.'),
      error: (e: unknown) => this.failed(e),
    });
  }

  /** Client-side checks mirror the API's, which still decides. Returns the request, or the problem text. */
  buildUpload(base64: string): MediaUploadRequest | string {
    const v = this.uploadForm.getRawValue();
    const t = (s: string) => s.trim() || null;
    const req: MediaUploadRequest = {
      contentBase64: base64, sourceType: v.sourceType, author: t(v.author), licence: t(v.licence), territory: t(v.territory),
      expiresOn: v.expiresOn || null, agreementRef: t(v.agreementRef),
    };
    if (this.rightsRequired() && (!req.author || !req.licence || !req.territory || !req.agreementRef))
      return 'Author, licence, territory and agreement reference are required for commissioned or licensed images.';
    return req;
  }

  async upload(): Promise<void> {
    const f = this.file;
    if (!f) { this.say('Choose an image file first.', true); return; }
    if (!(IMAGE_TYPES as readonly string[]).includes(f.type)) { this.say('Only PNG, JPEG or WebP images are accepted.', true); return; }
    if (f.size > MAX_IMAGE_BYTES) { this.say('The file is larger than 5 MB.', true); return; }
    let req: MediaUploadRequest | string;
    try { req = this.buildUpload(await toBase64(f)); } catch { this.say('The file could not be read.', true); return; }
    if (typeof req === 'string') { this.say(req, true); return; }
    this.busy.set(true);
    this.api.uploadMedia(req).subscribe({
      next: () => { this.file = null; this.done('Image uploaded.'); },
      error: (e: unknown) => this.failed(e),
    });
  }

  private done(text: string): void { this.busy.set(false); this.say(text, false); this.reload(); }
  private failed(e: unknown): void { this.busy.set(false); this.say(errorMessage(e), true); }
  private reload(): void { this.state.run(this.api.mediaList()); }
}
