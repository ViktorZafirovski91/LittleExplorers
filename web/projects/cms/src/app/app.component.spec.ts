import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app.component';
import { ReportCountService } from './core/report-count.service';
import { STORAGE_KEY } from './core/session.service';

describe('AppComponent', () => {
  afterEach(() => sessionStorage.clear());

  let fixture: ComponentFixture<AppComponent>;
  function create() {
    TestBed.configureTestingModule({ imports: [AppComponent], providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    const f = TestBed.createComponent(AppComponent);
    f.detectChanges();
    fixture = f;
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

  it('shows the open-report count on the Reports nav item', () => {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 't', refreshToken: 'r',
      caps: { write: false, review: false, publish: true, admin: false } }));
    const el = create();
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/v1/cms/reports' && r.params.get('status') === 'open')
      .flush([{ id: 'a' }, { id: 'b' }]);
    fixture.detectChanges();
    expect(TestBed.inject(ReportCountService).open()).toBe(2);
    expect(el.querySelector('a[href="/reports"]')!.textContent).toContain('2 open');
    expect(el.querySelector('a[href="/reports"]')).not.toBeNull();
  });
});
