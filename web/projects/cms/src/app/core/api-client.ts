import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, throwError } from 'rxjs';
import {
  Category, CategoryRequest, CreatedStaff, ReportAction, ReportDetail, ReportFilter, ReportSummary, CreateStaffRequest, Locale, Question, QuestionFilter, QuestionRequest,
  QuestionSummary, Release, Revision, Source, SourceRequest, TokenResponse, Translation, TranslationRequest,
} from '../models';

export const API = '/api/v1';

/** The access check could not be completed (network, server error, throttling); retrying is safe. */
export class ProbeError extends Error {
  constructor() { super('Signed in, but your permissions could not be checked. Please try again in a moment.'); }
}

/** The only place that knows API URLs and shapes. */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);

  // ---- auth
  login(email: string, password: string): Observable<TokenResponse> {
    return this.http.post<TokenResponse>(`${API}/auth/login`, { email, password });
  }
  refresh(refreshToken: string): Observable<TokenResponse> {
    return this.http.post<TokenResponse>(`${API}/auth/refresh`, { refreshToken });
  }
  logout(): Observable<void> {
    return this.http.post<void>(`${API}/auth/logout`, null);
  }

  /**
   * The bearer token is opaque (no role claims) and there is no "who am I" endpoint, so access is discovered by
   * sending an empty request to an endpoint of each policy: 400 = authorised (validation fails before anything is
   * written), 401/403 = denied. Safety relies on the server validating the body before writing anything; a backend test
   * asserts that empty POSTs from an Admin return 400 and create nothing. Any other outcome (network error, 5xx, 429,
   * 2xx) is unknown and is surfaced as an error, never as "no access". Replace with GET /auth/me once it exists.
   */
  probe(method: 'POST', path: string, body: unknown = {}): Observable<boolean> {
    return this.http.request(method, `${API}${path}`, { body }).pipe(
      map(() => { throw new ProbeError(); }),
      catchError((e: unknown) => {
        if (e instanceof HttpErrorResponse) {
          if (e.status === 400) return of(true);
          if (e.status === 401 || e.status === 403) return of(false);
        }
        return throwError(() => new ProbeError());
      }),
    );
  }

  // ---- categories
  categories(): Observable<Category[]> {
    return this.http.get<Category[]>(`${API}/cms/categories`);
  }
  createCategory(req: CategoryRequest): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${API}/cms/categories`, req);
  }
  setCategoryName(id: string, locale: Locale, name: string): Observable<void> {
    return this.http.put<void>(`${API}/cms/categories/${id}/translations/${locale}`, { name });
  }

  // ---- questions
  questions(filter: QuestionFilter = {}): Observable<QuestionSummary[]> {
    let params = new HttpParams();
    if (filter.locale) params = params.set('locale', filter.locale);
    if (filter.status) params = params.set('status', filter.status);
    return this.http.get<QuestionSummary[]>(`${API}/cms/questions`, { params });
  }
  question(id: string): Observable<Question> {
    return this.http.get<Question>(`${API}/cms/questions/${id}`);
  }
  createQuestion(req: QuestionRequest): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${API}/cms/questions`, req);
  }
  updateQuestion(id: string, req: QuestionRequest): Observable<void> {
    return this.http.put<void>(`${API}/cms/questions/${id}`, req);
  }

  // ---- translations and workflow
  saveTranslation(id: string, locale: Locale, req: TranslationRequest): Observable<Translation> {
    return this.http.put<Translation>(`${API}/cms/questions/${id}/translations/${locale}`, req);
  }
  checkTranslation(id: string, locale: Locale): Observable<Translation> {
    return this.http.post<Translation>(`${API}/cms/questions/${id}/translations/${locale}/check`, null);
  }
  approveTranslation(id: string, locale: Locale): Observable<Translation> {
    return this.http.post<Translation>(`${API}/cms/questions/${id}/translations/${locale}/approve`, null);
  }
  revisions(id: string, locale: Locale): Observable<Revision[]> {
    return this.http.get<Revision[]>(`${API}/cms/questions/${id}/translations/${locale}/revisions`);
  }

  // ---- sources
  addSource(id: string, req: SourceRequest): Observable<Pick<Source, 'id'>> {
    return this.http.post<Pick<Source, 'id'>>(`${API}/cms/questions/${id}/sources`, req);
  }
  removeSource(id: string, sourceId: string): Observable<void> {
    return this.http.delete<void>(`${API}/cms/questions/${id}/sources/${sourceId}`);
  }

  // ---- error reports (F02-R8)
  reports(filter: ReportFilter = {}): Observable<ReportSummary[]> {
    let params = new HttpParams();
    if (filter.status) params = params.set('status', filter.status);
    if (filter.locale) params = params.set('locale', filter.locale);
    if (filter.reason) params = params.set('reason', filter.reason);
    return this.http.get<ReportSummary[]>(`${API}/cms/reports`, { params });
  }
  report(id: string): Observable<ReportDetail> {
    return this.http.get<ReportDetail>(`${API}/cms/reports/${id}`);
  }
  actOnReport(id: string, action: ReportAction, note: string | null): Observable<void> {
    return this.http.post<void>(`${API}/cms/reports/${id}/${action}`, { note });
  }

  // ---- releases and admin
  releases(): Observable<Release[]> {
    return this.http.get<Release[]>(`${API}/cms/releases`);
  }
  publish(language: Locale): Observable<Release> {
    return this.http.post<Release>(`${API}/cms/releases/${language}`, null);
  }
  createStaff(req: CreateStaffRequest): Observable<CreatedStaff> {
    return this.http.post<CreatedStaff>(`${API}/admin/staff`, req);
  }
}
