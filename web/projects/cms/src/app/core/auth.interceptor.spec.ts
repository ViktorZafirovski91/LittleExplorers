import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { STORAGE_KEY, SessionService } from './session.service';

const caps = { write: false, review: false, publish: false, admin: false };

describe('authInterceptor + SessionService', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let router: jasmine.SpyObj<Router>;

  beforeEach(() => {
    sessionStorage.clear();
    router = jasmine.createSpyObj<Router>('Router', ['navigate'], { url: '/questions' });
    router.navigate.and.resolveTo(true);
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(), { provide: Router, useValue: router }],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
  });
  afterEach(() => { ctrl.verify(); sessionStorage.clear(); });

  function signIn(): SessionService {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ email: 'a@x.test', accessToken: 'old', refreshToken: 'rt', caps }));
    return TestBed.inject(SessionService);
  }

  it('adds the bearer token to API calls but not to login', () => {
    signIn();
    http.get('/api/v1/cms/categories').subscribe();
    expect(ctrl.expectOne('/api/v1/cms/categories').request.headers.get('Authorization')).toBe('Bearer old');
    http.post('/api/v1/auth/login', {}).subscribe();
    expect(ctrl.expectOne('/api/v1/auth/login').request.headers.has('Authorization')).toBeFalse();
  });

  it('on 401 refreshes once, stores the new tokens and retries the request', () => {
    const s = signIn();
    let result: unknown;
    http.get('/api/v1/cms/categories').subscribe((r) => (result = r));
    ctrl.expectOne('/api/v1/cms/categories').flush(null, { status: 401, statusText: 'Unauthorized' });
    const refresh = ctrl.expectOne('/api/v1/auth/refresh');
    expect(refresh.request.body).toEqual({ refreshToken: 'rt' });
    refresh.flush({ tokenType: 'Bearer', accessToken: 'new', expiresIn: 3600, refreshToken: 'rt2' });
    const retry = ctrl.expectOne('/api/v1/cms/categories');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush([]);
    expect(result).toEqual([]);
    expect(s.accessToken()).toBe('new');
    expect(JSON.parse(sessionStorage.getItem(STORAGE_KEY)!).refreshToken).toBe('rt2');
  });

  it('shares one refresh between concurrent 401s', () => {
    signIn();
    http.get('/api/v1/a').subscribe();
    http.get('/api/v1/b').subscribe();
    ctrl.expectOne('/api/v1/a').flush(null, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/v1/b').flush(null, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/v1/auth/refresh').flush({ tokenType: 'Bearer', accessToken: 'new', expiresIn: 1, refreshToken: 'r2' });
    ctrl.expectOne('/api/v1/a').flush([]);
    ctrl.expectOne('/api/v1/b').flush([]);
  });

  it('sends the user to sign-in and clears the session when refresh fails', () => {
    const s = signIn();
    let failed = false;
    http.get('/api/v1/cms/categories').subscribe({ error: () => (failed = true) });
    ctrl.expectOne('/api/v1/cms/categories').flush(null, { status: 401, statusText: 'x' });
    ctrl.expectOne('/api/v1/auth/refresh').flush(null, { status: 401, statusText: 'x' });
    expect(failed).toBeTrue();
    expect(s.signedIn()).toBeFalse();
    expect(sessionStorage.getItem(STORAGE_KEY)).toBeNull();
    expect(router.navigate).toHaveBeenCalledWith(['/sign-in'], { queryParams: { returnUrl: '/questions' } });
  });

  it('login stores tokens, discovers capabilities by probing, and persists them', () => {
    const s = TestBed.inject(SessionService);
    s.login('a@x.test', 'pw').subscribe();
    ctrl.expectOne('/api/v1/auth/login').flush({ tokenType: 'Bearer', accessToken: 'tok', expiresIn: 1, refreshToken: 'rt' });
    ctrl.expectOne('/api/v1/cms/questions').flush({}, { status: 400, statusText: 'x' });
    ctrl.expectOne('/api/v1/cms/categories').flush({}, { status: 403, statusText: 'x' });
    ctrl.expectOne('/api/v1/cms/releases/zz').flush({}, { status: 403, statusText: 'x' });
    ctrl.expectOne('/api/v1/admin/staff').flush({}, { status: 403, statusText: 'x' });
    expect(s.caps()).toEqual({ write: true, review: false, publish: false, admin: false });
    expect(s.email()).toBe('a@x.test');
    expect(JSON.parse(sessionStorage.getItem(STORAGE_KEY)!).caps.write).toBeTrue();
  });

  it('a failed login does not leave a session behind', () => {
    const s = TestBed.inject(SessionService);
    let err = 0;
    s.login('a@x.test', 'bad').subscribe({ error: (e) => (err = e.status) });
    ctrl.expectOne('/api/v1/auth/login').flush(null, { status: 401, statusText: 'x' });
    expect(err).toBe(401);
    expect(s.signedIn()).toBeFalse();
  });
});
