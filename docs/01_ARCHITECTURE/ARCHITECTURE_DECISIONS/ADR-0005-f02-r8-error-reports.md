# ADR-0005: Reader error reports and CMS triage (F02-R8)
Status: Proposed · Date: 2026-12-10 · Deciders: Founder (design questions answered 2026-12-10; ADR approval pending merge)

## Context
F02-R8: readers report an error on a question; reports are triaged in the CMS with resolution history. Acceptance 6: a reported error appears in the CMS and can be resolved with a recorded note, producing a new revision (`../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md`). Brief says the Content module owns `content_report`.
Evidence: public content endpoints are anonymous (`PublicEndpoints.cs`); revisions are per translation and any edit resets status to `machine_draft` (ADR-0004, `Workflow.cs` `SaveAsync`); the only rate limiter is the Identity policy `identity-auth`, 30/min per IP (`IdentityModule.cs`); Content must not reference Identity (ADR-0001/0004); staff policies Read/Write/Review/Publish exist in `ContentModule.cs`. F01-R4 and the brief forbid child personal data in content tables and in logs/analytics; children have no accounts of their own and use profiles under a parent. Children never type free text into this feature.

## Options considered
1. **Anonymous, fixed reason codes only.** Simplest, no identity needed, but easiest to spam and gives editors no detail.
2. **Signed-in parent only, codes + optional short note.** Best abuse control, but needs token plumbing in the public path, blocks reports from the offline/web reader, and ties a report to an account (more personal data).
3. **Hybrid (recommended).** Anonymous allowed with a reason code only; an optional note (max 280 chars) is accepted only when the request carries a valid parent bearer token. The reporter's identity is not stored either way.
(Do nothing / email link: no triage history, fails acceptance 6.)

## Decision
Option 3, behind a founder switch `Content:Reports:RequireSignedIn` (default false) so Option 2 is a config change.

**Who and what is stored.** Reason codes (enum): `wrong_fact`, `unclear`, `typo_translation`, `quiz_wrong`, `inappropriate`, `other`. The mobile/web report button (F04/F03 UI, out of scope here) sends only: question id, locale, reason code, `revision` it displayed, optional note (the `revision` field is optional and ignored by the server). No user id, profile id, device id, email or IP is stored. A note is stripped of control characters, length-capped, never logged, and shown to editors as untrusted text (escaped).

**Abuse control.** New rate-limit policy `content-report` (partitioned by IP in memory only, default 5/min, 30/day, configurable like Identity's). Body cap 1 KB. Duplicate collapse: a noteless report for the same (question, locale, reason) while one is `open` increments `report_count` instead of inserting; reports with a note insert a row, capped at 5 open noted rows per question+locale. Only reports for an existing, non-archived question with an existing translation are accepted (404 otherwise, same body).

**Table `content.content_report`:** `id`, `question_id`, `locale`, `translation_id`, `revision_at_report` (int), `reason_code`, `note` (nullable), `report_count` (default 1), `status` (`open|triaged|resolved|rejected`), `created_at`, `last_reported_at`, `triaged_by/at`, `resolved_by`, `resolved_by_name`, `resolved_at`, `resolution_note`, `resolution_revision` (nullable int). Indexes: (status, last_reported_at), (question_id, locale, reason_code) for collapse. Append-only `content_report_event` (report_id, action, actor, note, at) holds the resolution history.

**Statuses.** `open` (new) → `triaged` (an editor acknowledged/accepted it as valid; optional) → `resolved` or `rejected`. Closed reports are never edited; a repeat report after closing opens a new row.

**How resolution produces a new revision.** Revisions stay owned by the translation workflow; the report module never writes text.
- *Resolved with correction:* the editor fixes the text through the normal `PUT .../translations/{locale}` (new revision, back to review per ADR-0004). `resolve` requires a `resolution_note` and checks that the translation's current `Revision` is greater than `revision_at_report`; it stores that revision number as `resolution_revision`. The correction reaches readers only after normal check/approve and a new release (brief: correction = new revision + new release).
- *Rejected (no change needed):* note required, no revision, status `rejected`. This is not a "resolution" for acceptance 6 and is shown separately.
The resolve call is refused (409) if no newer revision exists, so "resolved" always means a revision exists.

**API (all `/api/v1`).** Public: `POST /content/questions/{id}/reports` (202, empty body, identical response for collapsed/new). Staff: `GET /cms/reports?status=&locale=` (Read policy), `GET /cms/reports/{id}` incl. events, `POST /cms/reports/{id}/triage`, `POST /cms/reports/{id}/resolve`, `POST /cms/reports/{id}/reject` (Write policy: Author/Reviewer/Admin; Publisher alone may read only). Reviewers/Admins decide an `inappropriate` report may be rejected (guard: `inappropriate` requires Review policy).

**CMS UI scope (`web/projects/cms`).** One inbox page: filterable list (status, locale, reason), count badge on the nav, detail pane with report events, a link to the translation editor and revision history, and Resolve/Reject dialogs with required note. No analytics, no export.

**Migration.** New EF migration in the Content module adding both tables; applied before app start (ADR-0004 note). No Identity change.

**Tests (executed in CI).** Anonymous report accepted; note ignored/400 without token when configured; rate limit 429; collapse increments count; invalid question/locale 404; no IP/user data in the row (schema assertion); resolve refused without newer revision, accepted after `SaveAsync` and links revision; reject needs note; role checks; events written; CMS component specs for inbox.

**Out of scope.** Report button/screens in mobile (F04) and reader web (F03): contract is the POST above, reason codes shown as localised labels, no free text for children; notifying the reporter (no contact data kept); automatic hiding of reported content; retention job (pending founder).

## Consequences
+ No personal data stored; one place for history; reuses existing roles and workflow, no cross-module coupling.
+ Acceptance 6 is testable: report visible in CMS, resolved with note and revision link.
− Anonymous reports can still be spammed within rate limits; collapse and caps bound the noise.
− Resolved-with-correction is "resolved" before the fix is published; the inbox should show whether the linked revision is approved/released.
− IP-keyed limiter behind a proxy needs forwarded-headers config (same caveat as Identity).
Would change if: spam proves unmanageable (set `RequireSignedIn=true`), or reporters must be answered (would need contact data and a new privacy decision).

## Founder decisions (2026-12-10)
1. Reporting: anonymous readers send a fixed reason code only; a note (max 280 characters) needs a signed-in parent. `Content:Reports:RequireSignedIn` (default false) can later make it parents-only.
2. Retention: resolved and rejected reports keep their notes for 12 months, then the notes are deleted and the counts kept. (A purge job is part of the implementation or a tracked follow-up.)
3. `inappropriate` reports do not hide the question; they go to Reviewer/Admin and follow the normal workflow.

## Implementation notes (backend, 2026-12-10)
- Config: `Content:Reports:RequireSignedIn` (default false; true makes anonymous requests 401), `PerMinute` (5), `PerDay` (30). One in-memory limiter per IP holds both windows (`ReportRateLimiter`); 429 on either.
- "Signed in" = any valid bearer token (the Content module cannot tell parents from staff without Identity). A note without one is a 400; a whitespace-only note counts as no note. Control characters are removed, length is checked after cleaning (max 280). The note is never logged.
- Body is read by hand and capped at 1024 bytes (413); unknown JSON fields are a 400. Success is always `202` with an empty body, also when collapsed or dropped by the cap.
- Collapse: only noteless reports collapse, enforced by a partial unique index (open + no note) on (question, locale, reason); the count is incremented with one atomic UPDATE and a lost insert race falls back to it. Noted reports never collapse; the 6th open noted report for a translation is accepted (202) but not stored.
- `revision_at_report` always stores the translation's current revision at report time; a client-supplied `revision` is accepted for compatibility but ignored entirely.
- Status carries an EF concurrency token, so two editors cannot both close a report (loser gets 409). The `inappropriate` guard returns 403 to Author for triage, resolve and reject. Closed reports and a second triage are 409. Staff notes are capped at 1000 characters. Resolve/reject store the closing editor in `resolved_by`/`resolved_by_name`.
- `GET /cms/reports` filters (status, locale, reason) run in SQL. Without a `status` the default view is the work queue (`open` + `triaged`); closed reports are listed only with `status=resolved|rejected`. On Postgres, ordering by `last_reported_at` (desc) and the 500-row cap also run in SQL (`Database.IsNpgsql()`); on SQLite (tests) they are applied in memory because SQLite cannot ORDER BY DateTimeOffset. `GET /cms/reports/{id}` adds events and the translation's current revision, status and whether the question is archived.
- Notes are stripped of control characters, bidi controls (U+202A-202E, U+2066-2069, U+200E/F), zero-width characters (U+200B-D, U+2060, U+FEFF) and U+2028/2029. Staff names stored in `resolved_by_name` and event `actor_name` are truncated to 256 characters.
- Rate-limit memory: one limiter (two fixed windows) per IP, disposed by the framework when idle. Distinct tracked IP partitions are capped at 50,000; further IPs share one overflow partition (they can throttle each other, which is acceptable under a flood).
- Table and column names follow the module convention (PascalCase columns), not the snake_case sketch above.
- Retention: `ReportNotePurger` (hourly hosted service) sets `note` to null on resolved/rejected reports 12 months after `resolved_at` (`Content:Reports:NoteRetentionMonths`). Counts, reason, status and staff history (resolution note, events) stay; whether staff notes should also expire is open.

## Implementation notes (CMS inbox, 2026-12-10)
- `pages/report-inbox.component.ts` (route `/reports`, nav item with open-count badge from `ReportCountService`): one page with list and detail pane. Status filter sends no `status` for the default work queue (open + triaged) and `resolved` or `rejected` for closed ones; locale and reason filters are sent only when set.
- Actions are shown only when `caps.write` (Publisher alone is read-only) and, for `inappropriate`, only with `caps.review`. This reuses the existing capability probe (no new probe); the server stays authoritative (403/409 text is shown).
- Resolve is disabled, with an explanation, until the translation's current revision exceeds `revisionAtReport`; Resolve and Reject need a non-blank note. A 409 shows the server text plus a Reload button.
- Reader and staff notes are untrusted: rendered only with text interpolation (CSS `pre-wrap`), never `innerHTML`; covered by a spec.

## Related
F02 brief (R8, acceptance 6) · ADR-0001, ADR-0003, ADR-0004 · F01 brief (R4, privacy) · F03, F04
