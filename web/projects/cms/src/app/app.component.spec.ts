import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app.component';
import { STORAGE_KEY } from './core/session.service';

describe('AppComponent', () => {
  afterEach(() => sessionStorage.clear());

  function create() {
    TestBed.configureTestingModule({ imports: [AppComponent], providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(AppComponent);
    f.detectChanges();
    return f.nativeElement as HTMLElement;
  }

  it('shows no navigation while signed out', () => {
    const el = create();
    expect(el.querySelector('nav')).toBeNull();
  });

  it('shows the signed-in user, access summary and only the nav links their role allows', () => {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r',
      caps: { write: true, review: false, publish: false, admin: false } }));
    const el = create();
    expect(el.textContent).toContain('a@x.test');
    expect(el.textContent).toContain('edit content');
    expect(el.textContent).not.toContain('manage staff');
    expect(el.querySelector('a[href="/admin"]')).toBeNull();
  });
});
