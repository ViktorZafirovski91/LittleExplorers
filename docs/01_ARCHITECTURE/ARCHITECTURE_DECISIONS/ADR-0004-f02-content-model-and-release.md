# ADR-0004: Content model, review workflow and releases for F02 (slice 1)
Status: Accepted (implemented; merged in PRs 13-15) · Date: 2026-12-09 · Deciders: Founder

## Context
F02 (`../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md`) needs a question library with three explanation levels, per-language translations, a review workflow (ADR-0002), and immutable releases the apps download. Founder decisions 2026-12-09: build **slice 1 = R1, R2, R3, R5, R7, R9** (media rights R6, automatic translation checks R4 and error reports R8 are later slices); editors use the **same account system with staff roles**; the **source language is Macedonian** (English is the machine-translated language). Modules may not reference each other (ADR-0001).

## Options considered
1. One generic JSON document per question (flexible, hard to query, weak constraints). 2. Relational tables for the language-neutral question and per-locale translations, plus append-only revision snapshots (chosen). 3. Headless CMS product (extra hosted dependency, conflicts with the review rules we need to enforce).

## Decision
**Content module, schema `content` (PostgreSQL, EF Core):**
- `category` (slug, sort order) + `category_translation(locale, name, status)`.
- `question` (category_id, tags, age bands, `is_free`, `archived`, created_by/at) — language-neutral (F02-R1/R2).
- `question_translation` (question_id, locale, title, short answer, explanation levels 5–7 / 8–10 / 11–12, `status` machine_draft|founder_checked|approved, `method` original|machine|machine_edited, `engine`, author, checked_by/at, approved_by/at, learning objective). One current row per question and locale.
- `question_translation_revision`: append-only snapshot (JSON) + actor + timestamp on every change and every status change → revision history with author/reviewer/dates (F02-R5).
- `source_reference` (question_id, citation, url, date_checked); at least one required before a translation can leave `machine_draft`.
- `quiz_item` (question_id, kind multiple_choice|true_false, correct answer) + `quiz_item_translation` (locale, prompt, options) (F02-R9).
- `content_release` (language, version, created_by/at, payload JSON, SHA-256 checksum): **immutable**, version = previous + 1 per language.

**Workflow rules (enforced in the domain, not only the UI):**
- Status moves only forward one step: `machine_draft → founder_checked → approved`. Any edit to text creates a new revision and resets the status to `machine_draft` (a correction therefore needs review again).
- Approving requires role Reviewer or Admin. The **author of the current revision cannot approve it if another reviewer exists**; while the founder is the only Admin/Reviewer the rule is waived and the approval is recorded as "self-approved" in the revision history.
- Only `approved` translations (and `approved` category names) enter a release. A release for a language contains each non-archived question that has an approved translation in that language; unapproved languages are simply absent (apps fall back per F03).
- Publishing needs role Publisher or Admin. (Media rights check joins in a later slice.)

**Roles and sign-in:** the Identity module gains roles `Author`, `Reviewer`, `Publisher`, `Admin` (ASP.NET Core Identity roles, issued as role claims in the bearer token). Staff accounts are created by an Admin through an Admin endpoint — there is no public staff sign-up; the first Admin is created by a one-time command/configuration. The Content module declares authorization policies by role *name* only (names live in SharedKernel) and does not reference Identity. Staff accounts have no child profiles. Parents have no CMS access.

**API:** staff endpoints under `/api/v1/cms/...` (categories, questions, translations, sources, quiz items, status transitions, publish, revision history). Public read endpoints `GET /api/v1/content/releases/{language}/latest` and `/{version}` (anonymous, cacheable, ETag = checksum); older versions stay available (acceptance 5). Release payload signing (beyond the checksum) is deferred; the checksum lets apps detect corruption but is not yet tamper-proof.

**Out of this slice:** Angular CMS screens (next slice, `web/projects/cms`), automatic translation checks and engine integration (R4; until then translations are entered/edited by hand and `engine` is a label), media and rights (R6), reader error reports (R8), full-text/Latin–Cyrillic search (F03/F04).

## Implementation notes (2026-12-09)
- Quiz items live inside each translation (`question_translation.QuizJson`: kind, prompt, options, correct index), not in separate tables, so any quiz edit goes through the same review as the rest of the text. Consequence: the correct-answer index is repeated per language and must be checked by the reviewer.
- Category names are written by Reviewers/Admins and stored as approved directly (no separate workflow).
- Release JSON keeps Macedonian text unescaped (readable, smaller). Releases are stored as text with a SHA-256 checksum.
- Content authorises by role name; `IStaffDirectory` (SharedKernel) lets Content ask whether another reviewer exists without referencing Identity. The first Admin is created at startup from `Identity:BootstrapAdmin:Email/Password` (supply the password by environment variable or user-secrets).
- Changing a question's sources or metadata (category, tags, age bands, free flag) also resets its checked/approved translations to draft and writes a revision (`sources_changed` / `metadata_changed`), because both are part of what the reviewer approved. An update that changes nothing does not reset.
- `Status` and `Revision` of a translation are concurrency tokens: if an approval and an edit race, the later writer gets 409 instead of silently overwriting.
- The bootstrap Admin is created only when no account with that email exists; an existing account is never promoted. Migrations are not applied at startup: deployment must run them before the app starts.
- Known limits: a removed role stays valid until the access token expires; there is no staff list/disable endpoint yet; locked-out reviewers do not count as "another reviewer".

## Consequences
+ Rules the founder cares about (nothing unapproved reaches children, corrections re-enter review, history of who/when) are enforced in code and testable.
+ Releases are simple immutable files, easy to cache and to consume offline (F07).
− More tables than a document store; every text field change writes a revision row.
− Self-approval is allowed while the founder is the only reviewer (single point of failure noted in ADR-0002).
− Roles add a migration to the Identity module and a bootstrap step for the first Admin.
Would change if: a second reviewer joins (the independence rule becomes strict automatically), or release size outgrows one JSON per language (then split per category).

## Related
F02 brief · ADR-0001, ADR-0002, ADR-0003 · F03, F04, F07
