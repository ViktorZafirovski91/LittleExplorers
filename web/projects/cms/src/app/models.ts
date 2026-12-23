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

/** Answer of GET /auth/me. */
export interface Me {
  email: string | null;
  roles: string[];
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
  /** Lowest layer (1..3) a child must see for this item to appear (ADR-0011). */
  layer: number;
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
  /** F02-R4 (ADR-0006): rule-check counts; absent from older API versions. */
  checks?: CheckSummary;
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

export interface QuestionFilter { locale?: Locale | ''; status?: TranslationStatus | ''; includeArchived?: boolean }

// ---- error reports (F02-R8, ADR-0005)
export type ReportReason = 'wrong_fact' | 'unclear' | 'typo_translation' | 'quiz_wrong' | 'inappropriate' | 'other';
export const REPORT_REASONS: readonly ReportReason[] = ['wrong_fact', 'unclear', 'typo_translation', 'quiz_wrong', 'inappropriate', 'other'];
export const REASON_LABEL: Record<ReportReason, string> = {
  wrong_fact: 'Wrong fact',
  unclear: 'Unclear',
  typo_translation: 'Typo or translation',
  quiz_wrong: 'Quiz is wrong',
  inappropriate: 'Inappropriate',
  other: 'Other',
};
export type ReportStatus = 'open' | 'triaged' | 'resolved' | 'rejected';
export const REPORT_STATUS_LABEL: Record<ReportStatus, string> = { open: 'Open', triaged: 'Triaged', resolved: 'Resolved', rejected: 'Rejected' };
/** `''` = the server default: the work queue (open + triaged). */
export interface ReportFilter { status?: 'resolved' | 'rejected' | 'open' | ''; locale?: Locale | ''; reason?: ReportReason | '' }
export type ReportAction = 'triage' | 'resolve' | 'reject';

export interface ReportSummary {
  id: string;
  questionId: string;
  locale: Locale;
  reasonCode: ReportReason;
  /** Untrusted reader text: render as plain text only. */
  note: string | null;
  reportCount: number;
  status: ReportStatus;
  revisionAtReport: number;
  resolutionRevision: number | null;
  createdAt: string;
  lastReportedAt: string;
}
export interface ReportEvent { action: string; actorId: string; actorName: string; note: string | null; at: string }
export interface ReportTranslationInfo { id: string; currentRevision: number; status: TranslationStatus; questionArchived: boolean }
export interface ReportDetail extends Omit<ReportSummary, 'resolutionRevision'> {
  translationId: string;
  triagedBy: string | null;
  triagedAt: string | null;
  resolvedBy: string | null;
  resolvedByName: string | null;
  resolvedAt: string | null;
  resolutionNote: string | null;
  resolutionRevision: number | null;
  events: ReportEvent[];
  translation: ReportTranslationInfo | null;
}

// ---- automatic translation checks (F02-R4, ADR-0006)
export interface CheckSummary { errors: number; warnings: number; acknowledged: boolean }
export type FindingSeverity = 'error' | 'warning' | 'info';
export const FINDING_SEVERITIES: readonly FindingSeverity[] = ['error', 'warning', 'info'];
export interface Finding {
  kind: string;
  code: string;
  severity: FindingSeverity;
  field: string;
  message: string;
  sourceExcerpt: string;
  targetExcerpt: string;
}
export interface CheckAcknowledgement { by: string; at: string; note: string }
export interface TranslationChecks {
  revision: number;
  sourceRevision: number;
  findings: Finding[];
  maxSeverity: FindingSeverity | null;
  acknowledgement: CheckAcknowledgement | null;
  requiresAcknowledgement: boolean;
}
export const ACK_NOTE_MIN = 10;

export type GlossaryMatchMode = 'exact' | 'prefix';
export interface GlossaryTerm {
  id: string;
  mkTerm: string;
  enAccepted: string[];
  matchMode: GlossaryMatchMode;
  note: string | null;
  active: boolean;
}
export interface GlossaryRequest { mkTerm: string; enAccepted: string[]; matchMode: GlossaryMatchMode; note: string | null; active: boolean }
