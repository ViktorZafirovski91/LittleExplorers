// Single source of API types for the CMS (mirrors backend Content/Identity endpoint contracts, camelCase JSON).

export type Locale = 'mk' | 'en';
export const LOCALES: readonly Locale[] = ['mk', 'en'];
export const SOURCE_LOCALE: Locale = 'mk';

export type TranslationStatus = 'machine_draft' | 'founder_checked' | 'approved';
export type TranslationMethod = 'original' | 'machine' | 'machine_edited';
export type QuizKind = 'multiple_choice' | 'true_false';
export type AgeBand = '5-7' | '8-10' | '11-12';
export const AGE_BANDS: readonly AgeBand[] = ['5-7', '8-10', '11-12'];
export const STAFF_ROLES = ['Author', 'Reviewer', 'Publisher', 'Admin'] as const;
export type StaffRole = (typeof STAFF_ROLES)[number];

/** What the signed-in staff member may do. The API still enforces every rule. */
export interface Capabilities {
  write: boolean;
  review: boolean;
  publish: boolean;
  admin: boolean;
}

export interface TokenResponse {
  tokenType: string;
  accessToken: string;
  expiresIn: number;
  refreshToken: string;
}

export interface QuizItem {
  kind: QuizKind;
  prompt: string;
  options: string[];
  correctIndex: number;
}

export interface Category {
  id: string;
  slug: string;
  sortOrder: number;
  names: Partial<Record<Locale, string>>;
}
export interface CategoryRequest { slug: string; sortOrder: number }

export interface QuestionRequest {
  categoryId: string;
  tags: string[];
  ageBands: AgeBand[];
  isFree: boolean;
}

export interface TranslationSummary {
  locale: Locale;
  status: TranslationStatus;
  title: string;
  revision: number;
}

export interface QuestionSummary {
  id: string;
  categoryId: string;
  tags: string[];
  ageBands: AgeBand[];
  isFree: boolean;
  archived: boolean;
  translations: TranslationSummary[];
}

export interface TranslationRequest {
  title: string;
  shortAnswer: string;
  level5To7: string;
  level8To10: string;
  level11To12: string;
  learningObjective: string;
  method: TranslationMethod;
  engine: string | null;
  quiz: QuizItem[];
}

export interface Translation extends TranslationRequest {
  locale: Locale;
  status: TranslationStatus;
  revision: number;
  authorId: string | null;
  authorName: string | null;
  checkedById: string | null;
  checkedAt: string | null;
  approvedById: string | null;
  approvedAt: string | null;
  updatedAt: string;
}

export interface Source {
  id: string;
  citation: string;
  url: string | null;
  dateChecked: string; // yyyy-MM-dd
}
export interface SourceRequest { citation: string; url: string | null; dateChecked: string }

export interface Question extends Omit<QuestionSummary, 'translations'> {
  createdAt: string;
  translations: Translation[];
  sources: Source[];
}

export interface Revision {
  revision: number;
  action: string;
  actorId: string;
  actorName: string;
  at: string;
  snapshot: unknown;
}

export interface Release {
  language: Locale;
  version: number;
  checksum: string;
  createdAt: string;
  createdByName: string;
}

export interface CreateStaffRequest { email: string; password: string; roles: StaffRole[] }
export interface CreatedStaff { id: string; email: string; roles: StaffRole[] }

export interface QuestionFilter { locale?: Locale | ''; status?: TranslationStatus | '' }
