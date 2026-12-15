# QA report: F02-R8 reader error reports (independent)
Date 2026-12-15 · Branch `claude/f02-r8-reqa` · Basis: ADR-0005 and F02 brief R8 (cases derived from these, not from `ReportTests.cs`). No production code changed.

## Verdict
**R8 backend + CMS inbox: PASS with 3 non-blocking findings.** Acceptance 6 (report visible in CMS, resolved with note and revision link) is met. Mobile report button and web reader entry: **not executed** (no Flutter SDK; web reader/F05-R5 not built).

| Requirement (ADR-0005) | Verdict | Evidence |
|---|---|---|
| Anonymous report, fixed reason code, 202 empty body | Pass | all 6 codes (theory); case/unknown/missing/9-char-locale/`null`/empty/non-JSON bodies = 400, nothing stored |
| Parent-attributed note (max 280), anonymous note refused | Pass | anon note 400; 280 kept, 281 400; zero-width padding not counted; garbage bearer = anonymous (no note) |
| No PII stored / unknown identifying fields | Pass | `userId`, `profileId`, `deviceId`, `email` in body = 400; schema assertion (existing) re-run; CANARY note never in any log line (Trace level) nor echoed in response |
| Body cap 1 KB | Pass | exactly 1024 bytes = 202, 1025 = 413 |
| Triage inbox + roles | Pass | anon/parent refused (401/403) on list, detail, reject; Publisher reads (200) but triage 403; filters (reason, locale, status) and bad filter 400 |
| Resolve gated on new revision | Pass | resolve at same revision 409; edit made before the report does not count; blank note 400; after new edit 204, `ResolutionRevision` linked, event written; translation text/revision untouched by resolve |
| 12-month note purge | Pass | boundary exactly 12 months purged, 1 s younger kept, 1 s older purged; triaged/open/closed-without-date never purged; counts, reason, resolution note, events kept; `NoteRetentionMonths` honoured; hosted service registered |
| Reader note as plain text | Pass | API returns JSON, HTML note verbatim; CMS spec (existing, run) asserts text interpolation; grep: no `innerHTML`/`bypassSecurityTrust` in CMS |
| SQL path on PostgreSQL | Pass | real PG 16.15: migration chain applies; newest-first ordering and 500 cap in SQL; 40 parallel noteless reports = one row, count 40; 5-noted cap; 6 parallel closers = exactly 1 winner, others 409; purge on Postgres |
| Child free text | Pass (code read) | mobile `report_dialog.dart`/`report_repository.dart` have no note field; server cannot tell parent from staff token |

## Counts
- Executed and passed: backend sln 358 passed (Content 224 + 4 skipped without PG, Billing 42, Learning 40, Identity 26, Architecture 21, Api 3 with 0 failed); with `LE_TEST_PG` set the 32 new R8 tests ran (28 SQLite/API + 4 PostgreSQL) all passed. CMS Karma: 88 of 88 passed (incl. report-inbox spec).
- New tests: `ReportQaTests.cs` (28 cases), `ReportPostgresTests.cs` (4, skipped unless `LE_TEST_PG` is set); small `LogProvider` hook in `ContentApiFactory.cs`.
- Executed and failed: 0 final. (Two of my own first-draft assertions failed, both wrong assumptions, fixed: missing `X-Content-Type-Options` header; hosted service is registered in test host.)
- Not executed: mobile `report_test.dart` (no Flutter); live browser/E2E against Postgres + CMS; rate limiting behind a proxy/forwarded headers; the real hourly timer firing (only `PurgeAsync` and registration tested); load of >50,000 IP partitions beyond the existing unit test.

## Defects / findings (none Critical or High)
1. **Low - fixed** (warning log, no note content, test added) - `ReportNotePurgeService` swallows every exception without logging (`ReportNotePurger.cs`); a permanently failing purge would silently retain notes past 12 months. Suggest a warning log with no note content.
2. **Low - fixed** (single SQL `ExecuteUpdate` on PostgreSQL; SQLite test host keeps the in-memory filter because it cannot compare DateTimeOffset; PG test passes) - `PurgeAsync` loads all closed reports with a note into memory and filters the date in C#; fine now, grows with history. Postgres could filter in SQL.
3. **Info - fixed** (`nosniff` middleware in `Program.cs`, test added) - JSON API responses carry no `X-Content-Type-Options: nosniff`; reader HTML note is safe as JSON but hardening is cheap.
4. **Info (open decision already in ADR)** - staff resolution notes and event notes are never purged; "signed in" means any valid token (staff included), so staff can attach a reader note via the public route.
5. **Info** - Test host logs repeated connection errors from the purge service against the unused Postgres connection string (noise only).

## Still required
Run mobile report test when Flutter is available; add a log line to the purge failure path (finding 1); decide staff-note retention.
