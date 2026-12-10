import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities, ReportDetail, ReportSummary } from '../models';
import { ReportInboxComponent, canActOnReport } from './report-inbox.component';

const none: Capabilities = { write: false, review: false, publish: false, admin: false };
const summary = (o: Partial<ReportSummary> = {}): ReportSummary => ({
  id: 'r1', questionId: 'q1', locale: 'en', reasonCode: 'wrong_fact', note: null, reportCount: 3, status: 'open',
  revisionAtReport: 2, resolutionRevision: null, createdAt: '2026-12-01T00:00:00Z', lastReportedAt: '2026-12-02T00:00:00Z', ...o,
});
const detail = (o: Partial<ReportDetail> = {}): ReportDetail => ({
  ...summary(), translationId: 't1', triagedBy: null, triagedAt: null, resolvedBy: null, resolvedByName: null, resolvedAt: null,
  resolutionNote: null, resolutionRevision: null, events: [],
  translation: { id: 't1', currentRevision: 3, status: 'machine_draft', questionArchived: false }, ...o,
});

describe('ReportInboxComponent', () => {
  let http: HttpTestingController;
  afterEach(() => sessionStorage.clear());

  function open(caps: Capabilities, rows: ReportSummary[], d: ReportDetail): ComponentFixture<ReportInboxComponent> {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(ReportInboxComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/reports').flush(rows);
    f.detectChanges();
    (f.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('tbody button')!.click();
    http.expectOne(`/api/v1/cms/reports/${d.id}`).flush(d);
    f.detectChanges();
    return f;
  }
  const btn = (f: ComponentFixture<unknown>, label: string) =>
    Array.from((f.nativeElement as HTMLElement).querySelectorAll('button')).find((b) => b.textContent!.trim() === label) as HTMLButtonElement | undefined;
  const type = (f: ComponentFixture<unknown>, text: string) => {
    const ta = (f.nativeElement as HTMLElement).querySelector('textarea')!;
    ta.value = text;
    ta.dispatchEvent(new Event('input'));
    f.detectChanges();
  };

  it('defaults to no status filter (server returns open + triaged) and sends filters when changed', () => {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps: none }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(ReportInboxComponent);
    f.detectChanges();
    expect(http.expectOne('/api/v1/cms/reports').request.params.keys().length).toBe(0);
    f.componentInstance.setStatus('resolved');
    http.expectOne((r) => r.params.get('status') === 'resolved' && !r.params.has('locale')).flush([]);
    f.componentInstance.setLocale('mk');
    http.expectOne((r) => r.params.get('status') === 'resolved' && r.params.get('locale') === 'mk' && !r.params.has('reason')).flush([]);
    f.componentInstance.setReason('quiz_wrong');
    http.expectOne((r) => r.params.get('reason') === 'quiz_wrong' && r.params.get('locale') === 'mk').flush([]);
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).textContent).toContain('No reports match');
    http.verify();
  });

  it('shows reason, language, count, status and whether a note exists in the list', () => {
    const f = open(none, [summary({ note: 'x' })], detail());
    const row = (f.nativeElement as HTMLElement).querySelector('tbody tr')!.textContent!;
    expect(row).toContain('Wrong fact');
    expect(row).toContain('en');
    expect(row).toContain('3');
    expect(row).toContain('Open');
    expect(row).toContain('Yes');
  });

  it('publisher (read-only) sees details but no actions', () => {
    const f = open({ ...none, publish: true }, [summary()], detail());
    expect(btn(f, 'Resolve')).toBeUndefined();
    expect((f.nativeElement as HTMLElement).textContent).toContain('can view reports but not act');
  });

  it('inappropriate reports show actions only to reviewers and admins', () => {
    expect(canActOnReport({ ...none, write: true }, 'inappropriate')).toBe(false);
    expect(canActOnReport({ ...none, write: true, review: true }, 'inappropriate')).toBe(true);
    expect(canActOnReport({ ...none, write: true }, 'wrong_fact')).toBe(true);
    expect(canActOnReport({ ...none, review: true }, 'wrong_fact')).toBe(false);
    const d = detail({ reasonCode: 'inappropriate' });
    const author = open({ ...none, write: true }, [summary({ reasonCode: 'inappropriate' })], d);
    expect(btn(author, 'Reject')).toBeUndefined();
    expect((author.nativeElement as HTMLElement).textContent).toContain('Only reviewers and admins');
    TestBed.resetTestingModule();
    const reviewer = open({ ...none, write: true, review: true }, [summary({ reasonCode: 'inappropriate' })], d);
    expect(btn(reviewer, 'Reject')).toBeDefined();
  });

  it('disables Resolve and explains why when there is no newer revision; enables it with a note once there is', () => {
    const f = open({ ...none, write: true }, [summary()], detail({ translation: { id: 't1', currentRevision: 2, status: 'machine_draft', questionArchived: false } }));
    type(f, 'fixed');
    expect(btn(f, 'Resolve')!.disabled).toBe(true);
    expect((f.nativeElement as HTMLElement).textContent).toContain('Resolve is unavailable until the translation has a newer revision');
    TestBed.resetTestingModule();
    const g = open({ ...none, write: true }, [summary()], detail());
    expect(btn(g, 'Resolve')!.disabled).toBe(true); // newer revision but no note yet
    type(g, 'fixed');
    expect(btn(g, 'Resolve')!.disabled).toBe(false);
  });

  it('requires a note to reject', () => {
    const f = open({ ...none, write: true }, [summary()], detail());
    expect(btn(f, 'Reject')!.disabled).toBe(true);
    type(f, '   ');
    expect(btn(f, 'Reject')!.disabled).toBe(true);
    type(f, 'not an error');
    expect(btn(f, 'Reject')!.disabled).toBe(false);
  });

  it('resolves with the trimmed note, then reloads the list and the detail', () => {
    const f = open({ ...none, write: true }, [summary()], detail());
    type(f, '  fixed in rev 3 ');
    btn(f, 'Resolve')!.click();
    const post = http.expectOne('/api/v1/cms/reports/r1/resolve');
    expect(post.request.body).toEqual({ note: 'fixed in rev 3' });
    post.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne((r) => r.url === '/api/v1/cms/reports' && r.params.get('status') === 'open').flush([]);
    http.expectOne((r) => r.url === '/api/v1/cms/reports' && !r.params.has('status')).flush([]);
    http.expectOne('/api/v1/cms/reports/r1').flush(detail({ status: 'resolved', resolutionNote: 'fixed in rev 3', resolutionRevision: 3 }));
    f.detectChanges();
    expect(btn(f, 'Resolve')).toBeUndefined();
    expect((f.nativeElement as HTMLElement).querySelector('[data-testid=resolution-note]')!.textContent).toBe('fixed in rev 3');
  });

  it('shows the server text and a Reload button on 409, and reload refetches', () => {
    const f = open({ ...none, write: true }, [summary()], detail());
    type(f, 'nope');
    btn(f, 'Reject')!.click();
    http.expectOne('/api/v1/cms/reports/r1/reject').flush({ detail: 'Report is already closed.' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    const text = (f.nativeElement as HTMLElement).textContent!;
    expect(text).toContain('Report is already closed.');
    expect(text).toContain('Reload');
    btn(f, 'Reload')!.click();
    http.expectOne((r) => r.url === '/api/v1/cms/reports').flush([]);
    http.expectOne('/api/v1/cms/reports/r1').flush(detail({ status: 'rejected' }));
  });

  it('renders the reader note as plain text, never as HTML', () => {
    const evil = '<img src=x onerror="window.__pwned=1"><b>bold</b>';
    const f = open(none, [summary({ note: evil })], detail({ note: evil, events: [{ action: 'triage', actorId: 'u', actorName: '<i>Ann</i>', note: evil, at: '2026-12-03T00:00:00Z' }] }));
    const el = f.nativeElement as HTMLElement;
    const note = el.querySelector('[data-testid=report-note]')!;
    expect(note.textContent).toBe(evil);
    expect(note.children.length).toBe(0);
    expect(el.querySelector('img')).toBeNull();
    expect(el.querySelector('section b, section i')).toBeNull();
    expect((window as unknown as Record<string, unknown>)['__pwned']).toBeUndefined();
  });

  /** Two rows (r1, r2); r1 is opened and loaded; returns the fixture with r2 still unopened. */
  function openTwo(caps: Capabilities): ComponentFixture<ReportInboxComponent> {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(ReportInboxComponent);
    f.detectChanges();
    http.expectOne('/api/v1/cms/reports').flush([summary(), summary({ id: 'r2' })]);
    f.detectChanges();
    openRow(f, 0);
    http.expectOne('/api/v1/cms/reports/r1').flush(detail());
    f.detectChanges();
    return f;
  }
  const openRow = (f: ComponentFixture<unknown>, i: number) =>
    (f.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('tbody button')[i].click();

  it('does not carry a typed note or an error from one report to the next', () => {
    const f = openTwo({ ...none, write: true });
    type(f, 'note for A');
    btn(f, 'Reject')!.click();
    http.expectOne('/api/v1/cms/reports/r1/reject').flush({ detail: 'Report is already closed.' }, { status: 409, statusText: 'Conflict' });
    f.detectChanges();
    expect(f.componentInstance.conflict()).toBe(true);
    openRow(f, 1);
    http.expectOne('/api/v1/cms/reports/r2').flush(detail({ id: 'r2' }));
    f.detectChanges();
    expect(f.componentInstance.note.value).toBe('');
    expect(f.componentInstance.problem()).toBeNull();
    expect(f.componentInstance.conflict()).toBe(false);
    expect(btn(f, 'Reject')!.disabled).toBe(true);
    expect((f.nativeElement as HTMLElement).textContent).not.toContain('Reload');
  });

  it('shows no actions of the previous report while the next one loads or fails to load', () => {
    const f = openTwo({ ...none, write: true });
    expect(btn(f, 'Reject')).toBeDefined();
    openRow(f, 1);
    const req = http.expectOne('/api/v1/cms/reports/r2');
    f.detectChanges();
    expect(btn(f, 'Reject')).toBeUndefined();
    expect(btn(f, 'Resolve')).toBeUndefined();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Loading report');
    req.flush({ detail: 'boom' }, { status: 500, statusText: 'Server Error' });
    f.detectChanges();
    expect(btn(f, 'Reject')).toBeUndefined();
    expect(btn(f, 'Triage')).toBeUndefined();
    expect((f.nativeElement as HTMLElement).querySelector('[role=alert]')).not.toBeNull();
  });

  it('clears the selection and detail when a filter change drops the selected report, keeps it when still listed', () => {
    const f = openTwo({ ...none, write: true });
    f.componentInstance.setLocale('mk');
    http.expectOne((r) => r.params.get('locale') === 'mk').flush([summary()]);
    f.detectChanges();
    expect(f.componentInstance.selectedId()).toBe('r1');
    expect(btn(f, 'Reject')).toBeDefined();
    f.componentInstance.setReason('unclear');
    http.expectOne((r) => r.params.get('reason') === 'unclear').flush([summary({ id: 'r9' })]);
    f.detectChanges();
    expect(f.componentInstance.selectedId()).toBeNull();
    expect(f.componentInstance.detail.data()).toBeNull();
    expect(btn(f, 'Reject')).toBeUndefined();
    expect((f.nativeElement as HTMLElement).textContent).toContain('Select a report');
  });

  it('renders the closing note as plain text, never as HTML', () => {
    const evil = '<img src=x onerror="window.__pwned2=1"><b>done</b>';
    const f = open(none, [summary({ status: 'resolved' })], detail({ status: 'resolved', resolutionNote: evil, resolutionRevision: 3 }));
    const el = f.nativeElement as HTMLElement;
    const note = el.querySelector('[data-testid=resolution-note]')!;
    expect(note.textContent).toBe(evil);
    expect(note.children.length).toBe(0);
    expect(el.querySelector('img')).toBeNull();
    expect((window as unknown as Record<string, unknown>)['__pwned2']).toBeUndefined();
  });

  it('triages an open report with no note, sending a null note', () => {
    const f = open({ ...none, write: true }, [summary()], detail());
    btn(f, 'Triage')!.click();
    const post = http.expectOne('/api/v1/cms/reports/r1/triage');
    expect(post.request.body).toEqual({ note: null });
    post.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne((r) => r.url === '/api/v1/cms/reports' && r.params.get('status') === 'open').flush([]);
    http.expectOne((r) => r.url === '/api/v1/cms/reports' && !r.params.has('status')).flush([]);
    http.expectOne('/api/v1/cms/reports/r1').flush(detail({ status: 'triaged' }));
    f.detectChanges();
    expect(btn(f, 'Triage')).toBeUndefined();
    expect(btn(f, 'Resolve')).toBeDefined();
  });

  it('shows a permission error when the server answers 403 to an action', () => {
    const f = open({ ...none, write: true }, [summary()], detail());
    type(f, 'nope');
    btn(f, 'Reject')!.click();
    http.expectOne('/api/v1/cms/reports/r1/reject').flush({}, { status: 403, statusText: 'Forbidden' });
    f.detectChanges();
    const alert = (f.nativeElement as HTMLElement).querySelector('[role=alert]')!;
    expect(alert.textContent).toContain('You do not have permission');
    expect(btn(f, 'Reload')).toBeUndefined();
  });
});
