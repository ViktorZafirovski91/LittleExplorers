import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities } from '../models';
import { CategoriesComponent } from './categories.component';
import { QuestionListComponent } from './question-list.component';
import { ReleasesComponent, } from './releases.component';
import { ReviewQueueComponent, toQueue } from './review-queue.component';

function signInWith(caps: Capabilities) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  return TestBed.inject(HttpTestingController);
}
const none: Capabilities = { write: false, review: false, publish: false, admin: false };
const release = { language: 'mk', version: 1, checksum: 'abc', createdAt: '2026-12-09T00:00:00Z', createdByName: 'Ann' };

describe('role-based visibility', () => {
  afterEach(() => sessionStorage.clear());

  it('New question is shown only to users who can write', () => {
    for (const write of [false, true]) {
      TestBed.resetTestingModule();
      const http = signInWith({ ...none, write });
      const f = TestBed.createComponent(QuestionListComponent);
      f.detectChanges();
      http.expectOne((r) => r.url === '/api/v1/cms/questions').flush([]);
      http.expectOne('/api/v1/cms/categories').flush([]);
      f.detectChanges();
      expect(!!(f.nativeElement as HTMLElement).querySelector('a[href="/questions/new"]')).toBe(write);
      expect((f.nativeElement as HTMLElement).textContent).toContain('No questions match');
    }
  });

  it('Publish buttons are shown only to publishers, and publishing refreshes the list', () => {
    for (const publish of [false, true]) {
      TestBed.resetTestingModule();
      const http = signInWith({ ...none, publish });
      const f = TestBed.createComponent(ReleasesComponent);
      f.detectChanges();
      http.expectOne('/api/v1/cms/releases').flush([release]);
      f.detectChanges();
      const el = f.nativeElement as HTMLElement;
      const buttons = Array.from(el.querySelectorAll('button')).map((b) => b.textContent!.trim());
      expect(buttons).toEqual(publish ? ['Publish mk', 'Publish en'] : []);
      expect(el.textContent).toContain('abc');
      if (publish) {
        (el.querySelector('button') as HTMLButtonElement).click();
        http.expectNone('/api/v1/cms/releases/mk'); // first click only asks for confirmation
        f.detectChanges();
        Array.from(el.querySelectorAll('button')).find((b) => b.textContent!.trim() === 'Confirm publish mk')!.click();
        http.expectOne('/api/v1/cms/releases/mk').flush({ ...release, version: 2 });
        http.expectOne('/api/v1/cms/releases').flush([release, { ...release, version: 2 }]);
        f.detectChanges();
        expect(el.textContent).toContain('Published mk version 2');
      }
    }
  });

  it('shows a publish error from the server', () => {
    const http = signInWith({ ...none, publish: true });
    const f = TestBed.createComponent(ReleasesComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/releases').flush([]);
    f.detectChanges();
    (f.nativeElement as HTMLElement).querySelector('button')!.click();
    f.detectChanges();
    Array.from((f.nativeElement as HTMLElement).querySelectorAll('button')).find((b) => b.textContent!.trim() === 'Confirm publish mk')!.click();
    http.expectOne('/api/v1/cms/releases/mk').flush({ detail: 'Nothing to publish.' }, { status: 409, statusText: 'x' });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).querySelector('[role=alert]')?.textContent).toContain('Nothing to publish.');
  });

  it('category creation form is hidden without the review capability', () => {
    for (const review of [false, true]) {
      TestBed.resetTestingModule();
      const http = signInWith({ ...none, review });
      const f = TestBed.createComponent(CategoriesComponent);
      f.detectChanges();
      http.expectOne('/api/v1/cms/categories').flush([{ id: 'c', slug: 'space', sortOrder: 1, names: { en: 'Space' } }]);
      http.expectOne('/api/v1/cms/media').flush([]);
      f.detectChanges();
      expect(!!(f.nativeElement as HTMLElement).querySelector('form')).toBe(review);
    }
  });

  it('review queue sorts flagged translations first (errors, warnings, acknowledged, clean)', () => {
    const tr = (title: string, checks?: { errors: number; warnings: number; acknowledged: boolean }) =>
      ({ locale: 'en' as const, status: 'machine_draft' as const, title, revision: 1, checks });
    const q = (id: string, t: ReturnType<typeof tr>) => ({ id, categoryId: 'c', tags: [], ageBands: ['5-7' as const], isFree: false, archived: false, translations: [t] });
    const rows = toQueue([
      q('clean', tr('A')), q('ack', tr('B', { errors: 1, warnings: 0, acknowledged: true })),
      q('warn', tr('C', { errors: 0, warnings: 1, acknowledged: false })), q('err', tr('D', { errors: 2, warnings: 0, acknowledged: false })),
      q('clean2', tr('E', { errors: 0, warnings: 0, acknowledged: false })),
    ]);
    expect(rows.map((r) => r.questionId)).toEqual(['err', 'warn', 'ack', 'clean', 'clean2']);
  });

  it('review queue lists only non-approved translations and shows empty state', () => {
    const rows = toQueue([
      { id: 'q1', categoryId: 'c', tags: [], ageBands: ['5-7'], isFree: false, archived: false,
        translations: [{ locale: 'mk', status: 'approved', title: 'A', revision: 1 }, { locale: 'en', status: 'machine_draft', title: 'B', revision: 2 }] },
    ]);
    expect(rows.map((r) => `${r.questionId}:${r.locale}:${r.status}`)).toEqual(['q1:en:machine_draft']);
    const http = signInWith(none);
    const f = TestBed.createComponent(ReviewQueueComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/questions').flush([]);
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Nothing is waiting for review');
  });

  it('shows an error state when loading fails', () => {
    const http = signInWith(none);
    const f = TestBed.createComponent(ReviewQueueComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/questions').flush(null, { status: 500, statusText: 'x' });
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).querySelector('[role=alert]')?.textContent).toContain('failed');
  });

  it('cancelling the publish confirmation sends nothing', () => {
    const http = signInWith({ ...none, publish: true });
    const f = TestBed.createComponent(ReleasesComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/releases').flush([]);
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    el.querySelector('button')!.click();
    f.detectChanges();
    Array.from(el.querySelectorAll('button')).find((b) => b.textContent!.trim() === 'Cancel')!.click();
    f.detectChanges();
    expect(el.textContent).toContain('Publish mk');
    expect(el.textContent).not.toContain('Confirm publish');
    http.expectNone('/api/v1/cms/releases/mk');
  });

  it('a slow earlier question list response cannot overwrite the newer filter', () => {
    const http = signInWith(none);
    const f = TestBed.createComponent(QuestionListComponent);
    f.detectChanges();
    const first = http.expectOne((r) => r.url === '/api/v1/cms/questions');
    const firstCats = http.expectOne('/api/v1/cms/categories');
    f.componentInstance.setStatus('approved');
    const second = http.match((r) => r.url === '/api/v1/cms/questions');
    expect(first.cancelled).toBeTrue();
    expect(firstCats.cancelled).toBeTrue();
    expect(second.length).toBe(1);
    const q = (title: string) => ({ id: 'x', categoryId: 'c', ageBands: [], isFree: false, translations: [{ locale: 'mk', title, status: 'approved' }] });
    second[0].flush([q('NEW')]);
    http.expectOne('/api/v1/cms/categories').flush([]);
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('NEW');
  });
});

describe('image publish errors and category covers (ADR-0012)', () => {
  afterEach(() => sessionStorage.clear());

  it('shows the API reason when publishing is refused with 409 (placeholder or missing alt)', () => {
    const http = signInWith({ ...none, publish: true });
    const f = TestBed.createComponent(ReleasesComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/releases').flush([]);
    f.detectChanges();
    f.componentInstance.publish('en');
    http.expectOne('/api/v1/cms/releases/en').flush({ detail: 'Question X has a placeholder image.' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    const alert = (f.nativeElement as HTMLElement).querySelector('p.error[role="alert"]');
    expect(alert?.textContent).toContain('Not published: Question X has a placeholder image.');
  });

  it('sets and clears a category cover and saves alt text with the name', () => {
    const http = signInWith({ ...none, review: true });
    const f = TestBed.createComponent(CategoriesComponent);
    f.detectChanges();
    const cat = { id: 'c1', slug: 'space', sortOrder: 1, names: { en: 'Space' }, coverMediaId: null, imageAlts: {} };
    http.expectOne('/api/v1/cms/categories').flush([cat]);
    http.expectOne('/api/v1/cms/media').flush([]);
    f.componentInstance.setCover(cat, 'm1');
    const r = http.expectOne('/api/v1/cms/categories/c1/cover-media');
    expect(r.request.method).toBe('PUT');
    expect(r.request.body).toEqual({ mediaId: 'm1' });
    r.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/cms/categories').flush([cat]);
    http.expectOne('/api/v1/cms/media').flush([]);
    f.componentInstance.setCover(cat, null);
    const clear = http.expectOne('/api/v1/cms/categories/c1/cover-media');
    expect(clear.request.body).toEqual({ mediaId: null });
    clear.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/cms/categories').flush([cat]);
    http.expectOne('/api/v1/cms/media').flush([]);
    f.componentInstance.editAlt('c1', 'en', ' A rocket ');
    f.componentInstance.saveNames(cat);
    const put = http.expectOne('/api/v1/cms/categories/c1/translations/en');
    expect(put.request.body).toEqual({ name: 'Space', imageAlt: 'A rocket' });
    put.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/cms/categories').flush([cat]);
    http.expectOne('/api/v1/cms/media').flush([]);
  });
});
