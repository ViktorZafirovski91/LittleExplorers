import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities, RightsReview, RightsReviewItem } from '../models';
import { RightsReviewComponent } from './rights-review.component';

const url = '/api/v1/cms/media/rights-review';
const item = (o: Partial<RightsReviewItem> = {}): RightsReviewItem => ({
  id: 'm1', hash: 'a'.repeat(64), sourceType: 'licensed', author: 'Ana', licence: 'App use', territory: 'world', expiresOn: '2026-06-12',
  agreementRef: 'AG-1', daysLeft: -3, flag: 'expired', missingFields: [], ...o,
});
const review = (items: RightsReviewItem[], o: Partial<RightsReview> = {}): RightsReview => ({ today: '2026-06-15', withinDays: 60, truncated: false, items, ...o });
const author: Capabilities = { write: true, review: false, publish: false, admin: false };
const none: Capabilities = { write: false, review: false, publish: false, admin: false };

function setup(caps: Capabilities = author) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  const f = TestBed.createComponent(RightsReviewComponent);
  f.detectChanges();
  const first = http.expectOne((r) => r.url === url);
  return { http, f, first, el: f.nativeElement as HTMLElement };
}

describe('RightsReviewComponent', () => {
  afterEach(() => sessionStorage.clear());

  it('requests 60 days first and shows expired and expiring rows with text labels', () => {
    const { f, first, el } = setup();
    expect(first.request.params.get('withinDays')).toBe('60');
    first.flush(review([
      item(),
      item({ id: 'm2', hash: 'b'.repeat(64), flag: 'expiring_soon', daysLeft: 12, expiresOn: '2026-06-27' }),
      item({ id: 'm3', hash: 'c'.repeat(64), flag: 'incomplete_rights', daysLeft: null, expiresOn: null, author: null, missingFields: ['author', 'agreementRef'] }),
    ]));
    f.detectChanges();
    const rows = el.querySelectorAll('tbody tr');
    expect(rows.length).toBe(3);
    expect(rows[0].textContent).toContain('EXPIRED');
    expect(rows[0].textContent).toContain('3 days ago');
    expect(rows[0].querySelector('td.error')).not.toBeNull();
    expect(rows[1].textContent).toContain('Expiring soon');
    expect(rows[1].textContent).toContain('12');
    expect(rows[2].textContent).toContain('Rights data missing: author, agreementRef');
    expect(el.querySelector('caption')?.textContent).toContain('rights review');
    expect(el.querySelectorAll('th[scope="col"]').length).toBeGreaterThan(5);
    expect(el.querySelectorAll('tbody th[scope="row"]').length).toBe(3);
  });

  it('reloads with the chosen window', () => {
    const { f, http, first, el } = setup();
    first.flush(review([]));
    f.detectChanges();
    const select = el.querySelector('[data-testid="window"]') as HTMLSelectElement;
    select.value = '90';
    select.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.url === url && r.params.get('withinDays') === '90').flush(review([], { withinDays: 90 }));
    f.detectChanges();
    expect(el.textContent).toContain('Nothing expires within 90 days');
  });

  it('shows the empty state', () => {
    const { f, first, el } = setup();
    first.flush(review([]));
    f.detectChanges();
    expect(el.querySelector('.empty')?.textContent).toContain('Nothing expires within 60 days');
    expect(el.querySelector('table')).toBeNull();
  });

  it('shows an error state', () => {
    const { f, first, el } = setup();
    first.flush({ detail: 'boom' }, { status: 500, statusText: 'Server Error' });
    f.detectChanges();
    expect(el.querySelector('[role="alert"]')).not.toBeNull();
    expect(el.querySelector('table')).toBeNull();
  });

  it('labels missing rights whatever the flag', () => {
    const { f, first, el } = setup();
    first.flush(review([
      item({ missingFields: ['author'] }),
      item({ id: 'm2', hash: 'b'.repeat(64), flag: 'incomplete_rights', daysLeft: 200, expiresOn: '2026-12-31', missingFields: ['licence', 'territory'] }),
      item({ id: 'm3', hash: 'c'.repeat(64), flag: 'expiring_soon', daysLeft: 5, missingFields: ['agreementRef'] }),
    ]));
    f.detectChanges();
    const rows = el.querySelectorAll('tbody tr');
    expect(rows[0].textContent).toContain('EXPIRED; rights data missing: author');
    expect(rows[1].textContent).toContain('Rights data missing: licence, territory');
    expect(rows[1].textContent).not.toContain('EXPIRED');
    expect(rows[2].textContent).toContain('Expiring soon; rights data missing: agreementRef');
  });

  it('asks for confirmation, then withdraws the image and reloads', () => {
    const { f, http, first, el } = setup();
    first.flush(review([item()]));
    f.detectChanges();
    (el.querySelector('tbody button') as HTMLButtonElement).click();
    f.detectChanges();
    http.expectNone('/api/v1/cms/media/m1/withdraw');
    expect(el.querySelector('tbody [role="group"]')?.textContent).toContain(`Withdraw ${'a'.repeat(12)} licensed? It stops being served and releases that carry it will be refused. This cannot be undone.`);
    const confirm = Array.from(el.querySelectorAll('tbody button')).find((b) => b.textContent?.includes('Confirm withdraw')) as HTMLButtonElement;
    confirm.click();
    http.expectOne(`/api/v1/cms/media/m1/withdraw`).flush({});
    http.expectOne((r) => r.url === url).flush(review([]));
    f.detectChanges();
    expect(el.textContent).toContain('Image withdrawn.');
  });

  it('cancel leaves the image alone', () => {
    const { f, http, first, el } = setup();
    first.flush(review([item()]));
    f.detectChanges();
    (el.querySelector('tbody button') as HTMLButtonElement).click();
    f.detectChanges();
    const cancel = Array.from(el.querySelectorAll('tbody button')).find((b) => b.textContent?.includes('Cancel')) as HTMLButtonElement;
    cancel.click();
    f.detectChanges();
    http.expectNone('/api/v1/cms/media/m1/withdraw');
    expect(el.querySelector('tbody [role="group"]')).toBeNull();
    expect(el.querySelector('tbody button')?.textContent).toContain('Withdraw');
  });

  it('hides Withdraw without the write capability', () => {
    const { f, first, el } = setup(none);
    first.flush(review([item()]));
    f.detectChanges();
    expect(el.querySelector('tbody button')).toBeNull();
  });
});
