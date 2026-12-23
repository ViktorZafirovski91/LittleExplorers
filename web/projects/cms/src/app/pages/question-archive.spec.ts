import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities, Question } from '../models';
import { QuestionEditorComponent } from './question-editor.component';
import { QuestionListComponent } from './question-list.component';

const none: Capabilities = { write: false, review: false, publish: false, admin: false };
const question = (archived: boolean): Question => ({
  id: 'q1', categoryId: 'c1', tags: [], ageBands: ['5-7'], isFree: true, archived, createdAt: '2026-12-09T00:00:00Z', translations: [], sources: [],
});

function setup(caps: Capabilities) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 'q1' }), queryParamMap: convertToParamMap({}) } } }],
  });
  return TestBed.inject(HttpTestingController);
}
const buttons = (el: HTMLElement) => Array.from(el.querySelectorAll('button')).map((b) => b.textContent!.trim());
const click = (el: HTMLElement, label: string) => Array.from(el.querySelectorAll('button')).find((b) => b.textContent!.trim() === label)!.click();

function open(http: HttpTestingController, archived: boolean) {
  const f = TestBed.createComponent(QuestionEditorComponent);
  f.detectChanges();
  http.expectOne('/api/v1/cms/categories').flush([]);
  http.expectOne('/api/v1/cms/media').flush([]);
  http.expectOne('/api/v1/cms/questions/q1').flush(question(archived));
  f.detectChanges();
  return f;
}

describe('question archive', () => {
  afterEach(() => sessionStorage.clear());

  it('archive and restore buttons are shown only to reviewers', () => {
    for (const review of [false, true]) {
      TestBed.resetTestingModule();
      const http = setup({ ...none, write: true, review });
      const el = open(http, false).nativeElement as HTMLElement;
      expect(buttons(el).includes('Archive question')).toBe(review);
    }
  });

  it('archives only after confirmation, then reloads', () => {
    const http = setup({ ...none, write: true, review: true });
    const f = open(http, false);
    const el = f.nativeElement as HTMLElement;
    click(el, 'Archive question');
    http.expectNone('/api/v1/cms/questions/q1/archive');
    f.detectChanges();
    click(el, 'Confirm archive');
    http.expectOne('/api/v1/cms/questions/q1/archive').flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/cms/categories').flush([]);
    http.expectOne('/api/v1/cms/media').flush([]);
    http.expectOne('/api/v1/cms/questions/q1').flush(question(true));
    f.detectChanges();
    expect(el.textContent).toContain('This question is archived');
    expect(buttons(el)).toContain('Restore question');
    expect(buttons(el)).not.toContain('Save details');
  });

  it('restores after confirmation and shows a server refusal', () => {
    const http = setup({ ...none, write: true, review: true });
    const f = open(http, true);
    const el = f.nativeElement as HTMLElement;
    click(el, 'Restore question');
    f.detectChanges();
    click(el, 'Confirm restore');
    http.expectOne('/api/v1/cms/questions/q1/restore').flush({ detail: 'Only a Reviewer or Admin can restore a question.' }, { status: 403, statusText: 'Forbidden' });
    f.detectChanges();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('Reviewer or Admin');
  });

  it('the list asks for archived questions only when the box is ticked and labels them', () => {
    const http = setup({ ...none });
    const f = TestBed.createComponent(QuestionListComponent);
    f.detectChanges();
    const first = http.expectOne((r) => r.url === '/api/v1/cms/questions');
    expect(first.request.params.has('includeArchived')).toBe(false);
    first.flush([]);
    http.expectOne('/api/v1/cms/categories').flush([]);
    (f.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    const second = http.expectOne((r) => r.url === '/api/v1/cms/questions');
    expect(second.request.params.get('includeArchived')).toBe('true');
    second.flush([{ id: 'q1', categoryId: 'c1', tags: [], ageBands: ['5-7'], isFree: false, archived: true, translations: [] }]);
    http.expectOne('/api/v1/cms/categories').flush([]);
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('archived');
  });
});

describe('question hero image', () => {
  afterEach(() => sessionStorage.clear());
  const asset = { id: 'm1', hash: 'a'.repeat(64), width: 800, height: 600, format: 'png', sizeBytes: 1, sourceType: 'placeholder', status: 'active', author: null, licence: null,
    territory: null, expiresOn: null, agreementRef: null, createdAt: '2026-12-23T00:00:00Z' };

  it('shows the placeholder badge, attaches and detaches the hero image', () => {
    const http = setup({ ...none, write: true });
    const f = TestBed.createComponent(QuestionEditorComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/categories').flush([]);
    http.expectOne('/api/v1/cms/media').flush([asset]);
    http.expectOne('/api/v1/cms/questions/q1').flush({ ...question(false), heroMediaId: 'm1' });
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="placeholder-badge"]')?.textContent).toContain('PLACEHOLDER, not for release');
    expect(el.querySelector('img')).toBeNull();
    click(el, 'Remove image');
    const r = http.expectOne('/api/v1/cms/questions/q1/hero-media');
    expect(r.request.method).toBe('PUT');
    expect(r.request.body).toEqual({ mediaId: null });
    r.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/cms/categories').flush([]);
    http.expectOne('/api/v1/cms/media').flush([asset]);
    http.expectOne('/api/v1/cms/questions/q1').flush(question(false));
    f.detectChanges();
    const sel = el.querySelector('app-media-picker select') as HTMLSelectElement;
    sel.value = 'm1';
    sel.dispatchEvent(new Event('change'));
    f.detectChanges();
    click(el, 'Attach');
    expect(http.expectOne('/api/v1/cms/questions/q1/hero-media').request.body).toEqual({ mediaId: 'm1' });
  });
});
