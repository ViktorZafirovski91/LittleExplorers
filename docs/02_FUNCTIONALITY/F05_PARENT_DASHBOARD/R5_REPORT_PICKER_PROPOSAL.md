# F05-R5 proposal — "Report an error" from the parent dashboard
Status: **Approved** (Viktor, 2026-12-15, with the recommendations to all four open questions: no parent note, child's learning language, 50 most recent plus search, one button per child). M2 built (mobile; Flutter widget tests and CI) · Date: 2026-12-15 · Brief: `FEATURE_MASTER_BRIEF.md` (R5, AC4) · Related: ADR-0005 (F02-R8), ADR-0007 (learning API), `MOBILE_SLICE_PLAN.md`

## Problem
R5: a parent can report an error in "any question the child has seen". The reader report button on the question screen exists (PR 42). The dashboard has no way to say *which* question, so R5 was deferred for a question-picker UX. This proposes that picker. No new ADR is needed: no new dependency, table, or contract (see "API and data").

## User flow (mobile, behind the existing parent gate)
1. Parent opens the dashboard (already behind the gate, R7/AC6).
2. On a child's card, taps **"Report a problem with a question"** (new button, next to edit/language).
3. **Picker screen** for that child lists questions the child has opened, newest first (title in the child's learning language, last-opened date). A search box filters the list by title using the existing on-device search index (Cyrillic/Latin folded). The list shows at most the 50 most recent; search reaches all opened ones.
4. Parent taps a question → the existing **reason dialog** (six fixed reasons, no free text) → report is sent → confirmation snackbar (same strings and outcomes as PR 42: sent / too many reports / failed).
5. Back on the picker, the question shows a "reported" tick for this visit only (memory only, not stored) to avoid accidental double reports.

Empty state: "Nothing to report yet: this child has not opened a question." Offline or failed send: same message as the reader button; no queue, no retry (nothing is stored on the phone).

## Screens
| Screen | New / reused |
|---|---|
| Dashboard child card button | New (one button) |
| Report picker (list, search, empty state) | New (`mobile/lib/features/dashboard/report_picker_screen.dart`) |
| Reason dialog, snackbar, repository | Reused as is (`report_dialog.dart`, `ReportRepository`) |
| Strings | New EN/MK (button, title, empty state, "reported") in the ARB files; MK needs a native check like the PR 42 labels |

## Data and API
- **No backend change.** The report call is the existing `POST /content/questions/{id}/reports` (ADR-0005): question id, locale, reason code. Still no profile id, device id, or user id: the server cannot tell which child's list the question came from.
- The list comes from data the dashboard already loads: `GET /learning/profiles/{id}/progress` (questions with `openCount`/`lastOpenedAt`) and the cached release for titles. "Seen" = opened at least once. This deliberately does **not** depend on the open "meaningfully viewed" question (ADR-0007).
- Locked premium questions the child saw as title only are **left out** (the parent could not have seen an error in text the child never saw).
- Locale sent = the child's learning language, falling back to the language the cached release actually served for that question (the F03 fallback rule), because progress does not record the language shown. Assumption, see open question 2.
- Dashboard acceptance AC4 ("a reported error creates a content report visible in the CMS") is met by the existing endpoint and CMS inbox; the slice adds a widget test with a fake repository and relies on the existing backend tests for the CMS side.

## Slices
One slice, **F05-M2 (mobile)**, three work packages: (1) pure `reportableQuestions(progress, library, learningLocale)` plus unit tests (ordering, locked excluded, archived/missing title skipped, cap); (2) picker screen, dashboard button, strings; (3) widget tests (gate still required, only this child's questions, send path, empty state, rate-limited/failed message), docs and traceability update. Developer then independent qa and reviewer, per CLAUDE.md. Web version waits on the portal-stack decision (R7 web half).

## Risks
- **Spam from a shared IP**: the limiter is 5 per minute per IP (ADR-0005). A parent reporting many questions in a row can hit it; the existing "too many reports" message covers it.
- **Anonymous report from a signed-in app**: we deliberately keep it anonymous (privacy over traceability), so editors cannot follow up with the parent.
- **Language ambiguity**: the child may have read the question in the other language (F03-R5); a report may then name the wrong locale. Mitigated by open question 2.
- **Untested UI**: no device has run the Flutter UI; the slice would be verified by widget tests and CI only (same caveat as M1).
- **Child access**: the picker lives only behind the parent gate; no change to child mode.

## Decided questions (Viktor, 2026-12-15: recommendations accepted)
1. **Parent note**: ADR-0005 allows an optional note (max 280 characters) from a signed-in parent. The picker could offer it. Recommend **no** for now (keep six fixed reasons, simplest, no new free-text privacy handling); add later if editors ask for detail. Changing this touches the ADR-0005 privacy decisions, so it is yours.
2. **Which language to report**: recommend sending the child's learning language automatically. Alternative: ask the parent each time (extra tap) or show both when the child has used the language switch.
3. **Scope of the list**: recommend "questions the child opened at least once", most recent 50 plus search. Alternative: only favourites and recently opened (smaller, but misses older questions).
4. **Per-child or family-wide**: recommend per child (button on each card). Alternative: one family-wide report entry (fewer buttons, but loses "which child saw this").

None of these decide payments, portal stack, offline, font, signature verification, translation or email. M2 can start in a new session.

## Not in this proposal
R4 plan/billing, the web dashboard, any change to ADR-0005, the retention policy, or the reader report button.
