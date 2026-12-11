import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { STORAGE_KEY } from '../core/session.service';
import { Capabilities, GlossaryTerm } from '../models';
import { GlossaryComponent, parseAccepted } from './glossary.component';

const term: GlossaryTerm = { id: 'g1', mkTerm: 'гравитација', enAccepted: ['gravity'], matchMode: 'prefix', note: null, active: true };
const url = '/api/v1/cms/glossary';

function setup(caps: Capabilities, terms: GlossaryTerm[] = [term]) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r', caps }));
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  const f = TestBed.createComponent(GlossaryComponent);
  f.detectChanges();
  http.expectOne(url).flush(terms);
  f.detectChanges();
  return { http, f, el: f.nativeElement as HTMLElement };
}
const author: Capabilities = { write: true, review: false, publish: false, admin: false };
const reviewer: Capabilities = { write: true, review: true, publish: false, admin: false };
const btn = (el: HTMLElement, label: string) => Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;

describe('GlossaryComponent', () => {
  afterEach(() => sessionStorage.clear());

  it('parses accepted renderings', () => {
    expect(parseAccepted(' gravity; pull ,, force\n')).toEqual(['gravity', 'pull', 'force']);
  });

  it('is read-only for authors', () => {
    const { el, http } = setup(author);
    expect(el.textContent).toContain('гравитација');
    expect(el.querySelector('form')).toBeNull();
    expect(btn(el, 'Edit')).toBeUndefined();
    expect(btn(el, 'Deactivate')).toBeUndefined();
    http.verify();
  });

  it('shows the empty state', () => {
    const { el } = setup(author, []);
    expect(el.textContent).toContain('The glossary is empty');
  });

  it('lets a reviewer add a term and reloads the list', () => {
    const { el, f, http } = setup(reviewer);
    f.componentInstance.form.patchValue({ mkTerm: ' сила ', enAccepted: 'force; strength', matchMode: 'exact' });
    f.componentInstance.save();
    const r = http.expectOne(url);
    expect(r.request.method).toBe('POST');
    expect(r.request.body).toEqual({ mkTerm: 'сила', enAccepted: ['force', 'strength'], matchMode: 'exact', note: null, active: true });
    r.flush({ ...term, id: 'g2' });
    http.expectOne(url).flush([term]);
    f.detectChanges();
    expect(el.textContent).toContain('Term added.');
  });

  it('rejects a term without renderings, edits with PUT, and deactivates with POST', () => {
    const { el, f, http } = setup(reviewer);
    f.componentInstance.form.patchValue({ mkTerm: 'сила', enAccepted: '' });
    f.componentInstance.save();
    http.expectNone(url);
    btn(el, 'Edit')!.click();
    f.componentInstance.form.patchValue({ enAccepted: 'gravity; gravitation' });
    f.componentInstance.save();
    const put = http.expectOne(`${url}/g1`);
    expect(put.request.method).toBe('PUT');
    expect(put.request.body.enAccepted).toEqual(['gravity', 'gravitation']);
    put.flush(term);
    http.expectOne(url).flush([term]);
    f.detectChanges();
    btn(el, 'Deactivate')!.click();
    const post = http.expectOne(`${url}/g1/deactivate`);
    expect(post.request.method).toBe('POST');
    post.flush(null);
    http.expectOne(url).flush([{ ...term, active: false }]);
    f.detectChanges();
    expect(el.textContent).toContain('Inactive');
  });
});
