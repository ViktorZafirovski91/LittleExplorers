import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, throwError } from 'rxjs';
import {
  Category, CategoryRequest, MediaAsset, MediaUploadRequest, RightsReview, CreateStaffRequest, CreatedStaff, GlossaryRequest, GlossaryTerm, Locale, Me, Question, QuestionFilter, QuestionRequest, QuestionSummary, Release,
  ReportAction, ReportDetail, ReportFilter, ReportSummary, Revision, Source, SourceRequest, TokenResponse, Translation, TranslationChecks, TranslationRequest,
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
   * "Who am I": the staff roles of the signed-in account (read-only; a parent account gets an empty list). Any failure
   * (network, 5xx, 429, 401/403) is surfaced as a retryable ProbeError and never as "no access", so a hiccup cannot
   * silently hide screens. The API still enforces every rule on each call.
   */
  me(): Observable<Me> {
    return this.http.get<Me>(`${API}/auth/me`).pipe(
      map((m) => ({ email: m.email, roles: Array.isArray(m.roles) ? m.roles : [] })),
      catchError(() => throwError(() => new ProbeError())),
    );
  }

  // ---- categories
  categories(): Observable<Category[]> {
    return this.http.get<Category[]>(`${API}/cms/categories`);
  }
  createCategory(req: CategoryRequest): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${API}/cms/categories`, req);
  }
  setCategoryName(id: string, locale: Locale, name: string, imageAlt?: string): Observable<void> {
    return this.http.put<void>(`${API}/cms/categories/${id}/translations/${locale}`, imageAlt === undefined ? { name } : { name, imageAlt });
  }
  setCategoryCover(id: string, mediaId: string | null): Observable<void> {
    return this.http.put<void>(`${API}/cms/categories/${id}/cover-media`, { mediaId });
  }

  // ---- questions
  questions(filter: QuestionFilter = {}): Observable<QuestionSummary[]> {
    let params = new HttpParams();
    if (filter.locale) params = params.set('locale', filter.locale);
    if (filter.status) params = params.set('status', filter.status);
    if (filter.includeArchived) params = params.set('includeArchived', 'true');
    return this.http.get<QuestionSummary[]>(`${API}/cms/questions`, { params });
  }
  archiveQuestion(id: string): Observable<void> {
    return this.http.post<void>(`${API}/cms/questions/${id}/archive`, null);
  }
  restoreQuestion(id: string): Observable<void> {
    return this.http.post<void>(`${API}/cms/questions/${id}/restore`, null);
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

  setQuestionHero(id: string, mediaId: string | null): Observable<void> {
    return this.http.put<void>(`${API}/cms/questions/${id}/hero-media`, { mediaId });
  }

  // ---- media library (ADR-0012)
  mediaList(): Observable<MediaAsset[]> {
    return this.http.get<MediaAsset[]>(`${API}/cms/media`);
  }
  mediaRightsReview(withinDays: number): Observable<RightsReview> {
    return this.http.get<RightsReview>(`${API}/cms/media/rights-review`, { params: { withinDays } });
  }
  withdrawMedia(id: string): Observable<MediaAsset> {
    return this.http.post<MediaAsset>(`${API}/cms/media/${id}/withdraw`, {});
  }
  uploadMedia(req: MediaUploadRequest): Observable<MediaAsset> {
    return this.http.post<MediaAsset>(`${API}/cms/media`, req);
  }
  createPlaceholder(seed: string): Observable<MediaAsset> {
    return this.http.post<MediaAsset>(`${API}/cms/media/placeholder`, { seed });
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

  // ---- automatic checks and glossary (F02-R4)
  translationChecks(id: string, locale: Locale): Observable<TranslationChecks> {
    return this.http.get<TranslationChecks>(`${API}/cms/questions/${id}/translations/${locale}/checks`);
  }
  acknowledgeChecks(id: string, locale: Locale, note: string): Observable<void> {
    return this.http.post<void>(`${API}/cms/questions/${id}/translations/${locale}/checks/acknowledge`, { note });
  }
  glossary(): Observable<GlossaryTerm[]> {
    return this.http.get<GlossaryTerm[]>(`${API}/cms/glossary`);
  }
  createGlossaryTerm(req: GlossaryRequest): Observable<GlossaryTerm> {
    return this.http.post<GlossaryTerm>(`${API}/cms/glossary`, req);
  }
  updateGlossaryTerm(id: string, req: GlossaryRequest): Observable<GlossaryTerm> {
    return this.http.put<GlossaryTerm>(`${API}/cms/glossary/${id}`, req);
  }
  deactivateGlossaryTerm(id: string): Observable<void> {
    return this.http.post<void>(`${API}/cms/glossary/${id}/deactivate`, null);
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
