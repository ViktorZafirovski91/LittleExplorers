# Child privacy checklist
Applies to any change that stores, transmits, logs, displays or analyses data about a child or family. Rules come from `PROJECT_MASTER_BRIEF.md` (privacy-by-design), the F01/F04/F05 briefs and ADR-0003, ADR-0005, ADR-0007. Legal wording (consent method per market, privacy policy, retention text) is **[open decision / outside legal advice]**; this checklist only verifies the code and docs stay consistent with what is decided.

## 1. Data minimisation
- [ ] Child profiles hold only what ADR-0003 lists (pseudonymous display name, avatar, age band, app and learning language); no real name, birth date, photo, location or device identifiers. Per ADR-0003 and `CLAUDE.md`: no real names.
- [ ] New fields: purpose stated, owner module named, retention stated, deletion path named.
- [ ] No behavioural advertising, no third-party analytics/ad SDK, no cross-app tracking.

## 2. Events, analytics and logs (ADR-0007)
- [ ] Events use the closed schema (enum type, ids, language code, timestamps, small ints). A new event type is an ADR amendment, not a code-only change.
- [ ] No free text from a child in events, analytics, logs, crash reports or error reports. Search queries are never sent, stored or logged.
- [ ] Server logs carry event type and profile id only; schema test still fails the build on a free-text field.
- [ ] Reader error reports stay anonymous, code-only reasons; parent notes (if any) are parent-only and purged after 12 months (ADR-0005).
- [ ] Crash/diagnostic tooling, if ever added, is reviewed here first and excludes profile data.

## 3. Parent control and consent
- [ ] Settings, deletion, export, plan/billing and anything outward-facing sit behind the parent gate (PIN). Child mode exposes no external links, purchase, or account data.
- [ ] A child cannot change age band or delete a profile; only the parent can. *Status 2026-12-30 (decision D7 A, DP-F01-D6-D7):* the mobile app and web portal ask for the parent PIN before profile add, edit (incl. age band, also from the dashboard pencil) and delete (once per session; nothing is asked while the family has no PIN yet, which Settings and child mode still force). Client-side gate only: the server does not enforce it (ADR-0003); a hostile client can still call the API.
- [ ] Consent is recorded as in ADR-0003 (type, policy version, agreed_at). Changing consent text or method **[open decision]** until legal advice.

## 4. Retention and deletion
- [ ] Account/profile deletion: 30-day grace, then hard delete; Learning data erased with the profile; raw events removed after the retention window (13 months as built **[open decision: ADR-0007 Q8, not yet decided by the founder]**); report notes after 12 months.
- [ ] Grace-period rule: server data of a pending-deletion account is kept on purpose so Cancel restores it; confirm any new data follows the same rule.
- [ ] Device side: queued events and caches of a deleted profile or account are removed from the phone (S6 fix); new on-device stores must be added to that cleanup and tested.
- [ ] Backups and exports: export (F01-R6) includes the new data; export is parent-gated; export does not include other families' data. *Status 2026-12-30 (decision D6a A):* `GET /family/export` now includes, under each profile, `Learning` = progress per question, favourites and raw learning events (ids, type, language code, timestamps, small numbers; no titles, no free text), via `IProfileDataExporter` implemented by Learning; only the caller's own profile ids are asked for; each list is capped at `Learning:ExportMaxRowsPerList` (default 5000, newest first) and `Learning.ProgressTruncated`/`FavoritesTruncated`/`EventsTruncated` say which list was cut (`Truncated` is their OR); no credentials or hashes. **Open (D6b, needs legal advice):** `billing.entitlement` / `billing.entitlement_audit` rows survive the 30-day purge and are not in the export; behaviour unchanged until decided.

## 5. What the child sees
- [ ] Content is age-banded, vetted via the review workflow; locked premium items show title only and a parent-directed placeholder, no purchase prompt to the child.
- [ ] Quizzes can be retaken (built, ADR-0007). No pass/fail framing and no rewards are **assumptions** from ADR-0007's recommended answers **[open decision]**. Reviewer heuristic (not a brief requirement): flag manipulative mechanics such as timers or loss pressure for Viktor's decision.
- [ ] Reader-facing copy for Macedonian is checked by a native speaker before release (tracked as open).

## 6. Documentation
- [ ] The F04/F05 briefs and ADR slice notes list any new personal-data item; the privacy-policy inputs list (retention periods: 30 days, 13 months, 12 months) is updated for legal review.
- [ ] Assumptions not yet decided by Viktor are labelled as assumptions, not as decisions.
