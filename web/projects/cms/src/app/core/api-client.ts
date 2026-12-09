import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of } from 'rxjs';
import {
  Category, CategoryRequest, CreatedStaff, CreateStaffRequest, Locale, Question, QuestionFilter, QuestionRequest,
  QuestionSummary, Release, Revision, Source, SourceRequest, TokenResponse, Translation, TranslationRequest,
} from '../models';

export const API = '/api/v1';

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
   * sending an empty, harmless request to an endpoint of each policy: 400 = authorised (validation fails, nothing
   * is written), 403 = not allowed. Replace with a roles field once the API offers one.
   */
  probe(method: 'POST', path: string, body: unknown = {}): Observable<boolean> {
    return this.http.request(method, `${API}${path}`, { body }).pipe(
      map(() => true),
      catchError((e: unknown) => of(e instanceof HttpErrorResponse && e.status === 400)),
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
  archiveQuestion(id: string): Observable<void> {
    return this.http.post<void>(`${API}/cms/questions/${id}/archive`, null);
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
