import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiClient, ProbeError } from './api-client';

describe('ApiClient', () => {
  let api: ApiClient;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ApiClient);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('logs in and refreshes with the documented bodies', () => {
    api.login('a@x.test', 'pw').subscribe();
    const l = http.expectOne('/api/v1/auth/login');
    expect(l.request.method).toBe('POST');
    expect(l.request.body).toEqual({ email: 'a@x.test', password: 'pw' });
    api.refresh('rt').subscribe();
    expect(http.expectOne('/api/v1/auth/refresh').request.body).toEqual({ refreshToken: 'rt' });
  });

  it('lists questions with locale and status query parameters only when set', () => {
    api.questions({ locale: 'mk', status: 'approved' }).subscribe();
    const r = http.expectOne((x) => x.url === '/api/v1/cms/questions');
    expect(r.request.params.get('locale')).toBe('mk');
    expect(r.request.params.get('status')).toBe('approved');
    api.questions().subscribe();
    expect(http.expectOne('/api/v1/cms/questions').request.params.keys().length).toBe(0);
  });

  it('sends includeArchived only when asked, and archives and restores with POST', () => {
    api.questions({ includeArchived: true }).subscribe();
    expect(http.expectOne((x) => x.url === '/api/v1/cms/questions').request.params.get('includeArchived')).toBe('true');
    api.archiveQuestion('q1').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/archive').request.method).toBe('POST');
    api.restoreQuestion('q1').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/restore').request.method).toBe('POST');
  });

  it('uses the translation, workflow, source and release URLs', () => {
    api.saveTranslation('q1', 'en', { title: 't', shortAnswer: 's', level5To7: 'a', level8To10: 'b', level11To12: 'c',
      learningObjective: 'o', method: 'machine', engine: null, quiz: [] }).subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/translations/en').request.method).toBe('PUT');
    api.checkTranslation('q1', 'mk').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/translations/mk/check').request.method).toBe('POST');
    api.approveTranslation('q1', 'mk').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/translations/mk/approve').request.method).toBe('POST');
    api.revisions('q1', 'mk').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/translations/mk/revisions').request.method).toBe('GET');
    api.addSource('q1', { citation: 'c', url: null, dateChecked: '2026-12-09' }).subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/sources').request.body).toEqual({ citation: 'c', url: null, dateChecked: '2026-12-09' });
    api.removeSource('q1', 's1').subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1/sources/s1').request.method).toBe('DELETE');
    api.publish('mk').subscribe();
    expect(http.expectOne('/api/v1/cms/releases/mk').request.method).toBe('POST');
    api.releases().subscribe();
    http.expectOne('/api/v1/cms/releases');
  });

  it('uses the category, question and admin URLs and shapes', () => {
    api.createCategory({ slug: 'space', sortOrder: 1 }).subscribe();
    expect(http.expectOne('/api/v1/cms/categories').request.body).toEqual({ slug: 'space', sortOrder: 1 });
    api.setCategoryName('c1', 'mk', 'Вселена').subscribe();
    const n = http.expectOne('/api/v1/cms/categories/c1/translations/mk');
    expect(n.request.method).toBe('PUT');
    expect(n.request.body).toEqual({ name: 'Вселена' });
    api.createQuestion({ categoryId: 'c1', tags: [], ageBands: ['5-7'], isFree: true }).subscribe();
    expect(http.expectOne('/api/v1/cms/questions').request.method).toBe('POST');
    api.updateQuestion('q1', { categoryId: 'c1', tags: [], ageBands: ['5-7'], isFree: false }).subscribe();
    expect(http.expectOne('/api/v1/cms/questions/q1').request.method).toBe('PUT');
    api.createStaff({ email: 'e@x.test', password: 'pw', roles: ['Author'] }).subscribe();
    expect(http.expectOne('/api/v1/admin/staff').request.body).toEqual({ email: 'e@x.test', password: 'pw', roles: ['Author'] });
  });

  it('me: reads the roles with a GET and sends nothing else', () => {
    let got: unknown;
    api.me().subscribe((m) => (got = m));
    const r = http.expectOne('/api/v1/auth/me');
    expect(r.request.method).toBe('GET');
    r.flush({ email: 'a@x.test', roles: ['Reviewer'] });
    expect(got).toEqual({ email: 'a@x.test', roles: ['Reviewer'] });
  });

  it('me: every failure is a retryable ProbeError, never "no access"', () => {
    for (const status of [0, 401, 403, 429, 500, 503, 404]) {
      let err: unknown;
      api.me().subscribe({ error: (e) => (err = e) });
      http.expectOne('/api/v1/auth/me').flush({}, { status, statusText: 'x' });
      expect(err instanceof ProbeError).withContext(String(status)).toBeTrue();
    }
  });

  it('lists reports with only the filters that are set, and reads one by id', () => {
    api.reports().subscribe();
    expect(http.expectOne('/api/v1/cms/reports').request.params.keys().length).toBe(0);
    api.reports({ status: 'resolved', locale: 'en', reason: 'wrong_fact' }).subscribe();
    const r = http.expectOne((x) => x.url === '/api/v1/cms/reports');
    expect(r.request.params.get('status')).toBe('resolved');
    expect(r.request.params.get('locale')).toBe('en');
    expect(r.request.params.get('reason')).toBe('wrong_fact');
    api.report('r1').subscribe();
    expect(http.expectOne('/api/v1/cms/reports/r1').request.method).toBe('GET');
  });

  it('posts report actions with the note body', () => {
    for (const a of ['triage', 'resolve', 'reject'] as const) {
      api.actOnReport('r1', a, 'because').subscribe();
      const r = http.expectOne(`/api/v1/cms/reports/r1/${a}`);
      expect(r.request.method).toBe('POST');
      expect(r.request.body).toEqual({ note: 'because' });
    }
  });
});
