import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities, MediaAsset } from '../models';
import { MediaLibraryComponent } from './media-library.component';

const url = '/api/v1/cms/media';
const asset = (o: Partial<MediaAsset> = {}): MediaAsset => ({
  id: 'm1', hash: 'a'.repeat(64), width: 800, height: 600, format: 'png', sizeBytes: 1234, sourceType: 'placeholder', status: 'active',
  author: 'generated', licence: 'none', territory: null, expiresOn: null, agreementRef: null, createdAt: '2026-12-23T10:00:00Z', ...o,
});
const author: Capabilities = { write: true, review: false, publish: false, admin: false };
const none: Capabilities = { write: false, review: false, publish: false, admin: false };

function setup(caps: Capabilities, rows: MediaAsset[] = [asset()]) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  const f = TestBed.createComponent(MediaLibraryComponent);
  f.detectChanges();
  http.expectOne(url).flush(rows);
  f.detectChanges();
  return { http, f, el: f.nativeElement as HTMLElement };
}

describe('MediaLibraryComponent', () => {
  afterEach(() => sessionStorage.clear());

  it('lists assets and flags placeholders with the badge', () => {
    const { el } = setup(author, [asset(), asset({ id: 'm2', sourceType: 'licensed', hash: 'b'.repeat(64) })]);
    const badges = el.querySelectorAll('[data-testid="placeholder-badge"]');
    expect(badges.length).toBe(1);
    expect(badges[0].textContent).toContain('PLACEHOLDER, not for release');
    expect(el.querySelector('img')).toBeNull();
  });

  it('hides upload for roles without write', () => {
    const { el } = setup(none);
    expect(el.querySelector('form')).toBeNull();
  });

  it('creates a placeholder and reloads', () => {
    const { f, http, el } = setup(author, []);
    f.componentInstance.placeholderForm.setValue({ seed: ' sun ' });
    f.componentInstance.createPlaceholder();
    const r = http.expectOne(`${url}/placeholder`);
    expect(r.request.body).toEqual({ seed: 'sun' });
    r.flush(asset(), { status: 201, statusText: 'Created' });
    http.expectOne(url).flush([asset()]);
    f.detectChanges();
    expect(el.textContent).toContain('Placeholder created.');
  });

  it('requires rights fields for commissioned images before calling the API', () => {
    const { f, http } = setup(author);
    f.componentInstance.uploadForm.patchValue({ sourceType: 'commissioned', author: 'Ana' });
    expect(typeof f.componentInstance.buildUpload('AAAA')).toBe('string');
    f.componentInstance.uploadForm.patchValue({ licence: 'perpetual', territory: 'world', agreementRef: 'A-1', expiresOn: '' });
    expect(f.componentInstance.buildUpload('AAAA')).toEqual({
      contentBase64: 'AAAA', sourceType: 'commissioned', author: 'Ana', licence: 'perpetual', territory: 'world', expiresOn: null, agreementRef: 'A-1',
    });
    http.verify();
  });

  it('rejects a file of the wrong type without calling the API', async () => {
    const { f, http, el } = setup(author);
    f.componentInstance.file = new File(['x'], 'a.gif', { type: 'image/gif' });
    await f.componentInstance.upload();
    f.detectChanges();
    expect(el.textContent).toContain('Only PNG, JPEG or WebP');
    http.verify();
  });

  it('uploads a valid file as Base64 JSON', async () => {
    const { f, http } = setup(author);
    f.componentInstance.file = new File([new Uint8Array([1, 2, 3])], 'a.png', { type: 'image/png' });
    f.componentInstance.uploadForm.patchValue({ sourceType: 'ai_assisted' });
    const p = f.componentInstance.upload();
    const r = await nextUpload(http);
    expect(r.request.body.contentBase64).toBe('AQID');
    expect(r.request.body.sourceType).toBe('ai_assisted');
    r.flush(asset({ sourceType: 'ai_assisted' }), { status: 201, statusText: 'Created' });
    await p;
    http.expectOne(url).flush([]);
  });

  it('shows an API validation error', () => {
    const { f, http, el } = setup(author, []);
    f.componentInstance.placeholderForm.setValue({ seed: 'x' });
    f.componentInstance.createPlaceholder();
    http.expectOne(`${url}/placeholder`).flush({ detail: 'Seed is required.' }, { status: 400, statusText: 'Bad Request' });
    f.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Seed is required.');
  });
});

/** The upload reads the file asynchronously before the request is sent. */
async function nextUpload(http: HttpTestingController) {
  for (let i = 0; i < 100; i++) {
    const m = http.match((r) => r.method === 'POST' && r.url === '/api/v1/cms/media');
    if (m.length) return m[0];
    await new Promise((res) => setTimeout(res, 10));
  }
  throw new Error('no upload request');
}
