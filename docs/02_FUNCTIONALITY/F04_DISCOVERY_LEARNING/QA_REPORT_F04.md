# F04 independent QA report (2026-12-30)
QA agent; did not write F04. Master at the time of the run. Production code untouched. The QA agent wrote a 4-test Flutter file, `mobile/test/features/learning/qa_f04_acceptance_test.dart`, but it was never committed and has been lost; it does not exist in the repository. Its "4 tests, passed" claim and every "+4" count in this report are **retracted**; nothing from that file counts as evidence. Nothing was committed by the QA run.

## What was executed
| # | Command | Result |
|---|---|---|
| 1 | `cd backend && dotnet build` | 0 warnings, 0 errors |
| 2 | `dotnet test` (no Postgres) | Architecture 21, Api 15, Identity 26, Learning 40, Content 261 (4 skipped), Billing 42 (17 skipped): 0 failed |
| 3 | `LE_TEST_PG=…qa_f04…@localhost` (PostgreSQL 16 started with `service postgresql start`) `dotnet test` | Arch 21, Api 15, Identity 26, Learning 40, Billing 59, Content 265: **0 failed, 0 skipped** |
| 4 | `flutter pub get && flutter analyze && flutter test` (CI=true) | analyze: no issues; 316 passed (190 under `test/features/learning`, incl. hardening_test). The earlier "+4 mine = 320" is retracted (the 4-test file was lost, never committed) |
| 5 | Live API on PostgreSQL: dotnet-ef `database update` for Identity, Content, Learning, Media, Billing; API on 127.0.0.1:5187 (Dev, then Production); curl pass below | see criteria |
Note: Learning backend tests use SQLite in memory (`LearningApiFactory`), so `LE_TEST_PG` changes nothing for them; Postgres behaviour of Learning was only checked by the live pass (defect D1).

## Per criterion
| # | Criterion | Verdict |
|---|---|---|
| 1 | Layers by age band, "Want to know even more?", quiz layer filter | Executed-passed: existing widget tests (`learning_flow_test`, `library_test`, `activity_flow_test`). Live: release carries `layers` and quiz `layer`. Not independently re-derived on a screen; no device. |
| 2 | Fallback label, never raw machine text | Executed-passed (widget tests). Live: a machine-draft translation cannot be saved without check/approve into a release; an unapproved mk draft never reached `/latest` or `/full`; publishing a language with no approved text is 409. Label rendering device-unchecked. |
| 3 | Quiz result in progress | Executed-passed live: `quiz_completed` 1/2 gave `quiz{attempts:1,total:2,bestCorrect:1,latestCorrect:1,latestQuizAt}` and totals; per-profile isolated. F05 read not in scope. |
| 4 | Favourite survives restart and language change | Live: favourites are per profile by question id, `GET` returns them regardless of language; a second profile and a second family see none of them. Real app restart not run (no device). Executed-passed for the server part only. |
| 5 | Free tier cannot get premium full content | **Executed-passed live**: anonymous `/latest` is a catalog (premium = id, category, tags, ageBands, isFree, title; the premium short answer text appears 0 times); `/full` and `/{v}/full` anonymous 401; free parent 403; entitled (Billing grant Premium) 200 with premium text, `Cache-Control: private, max-age=60`, `Vary: Authorization`; after admin revoke 403 again; 304 on matching `If-None-Match` for both tiers. Staff Admin gets **403** on `/full` (by design, ADR-0007 S1/`PremiumGateTests`; the task text expected "staff ok", the repo says no). |
| 6 | No name, free text, location in events | **Executed-passed live**: unknown event property 400, unknown top-level property 400, free text in `type`/`language`/`questionId` 400, quiz fields on wrong type 400, `correct>total` 400, 51 events 400, 40 MB body 413. DB: `learning` has only two text columns (`Type`, `Language`); distinct values are enum strings and `mk`/`en`; a dump of the learning schema contains none of the names, e-mails or search words used. |
| 7 | Search handles Cyrillic and Latin | Executed-passed by the **existing** search tests only (part of the 316 that ran and passed); the lost 4-test file is not evidence. The input list originally given here (zosto, Zošto, ЗОШТО, зошто, Zoshto, gubre/gjubre/ѓубре, zuze, suma; empty/punctuation queries; locked item matches by title only) came from the lost file and is not claimed as verified. No server involvement (queries never sent). |

## Other live checks (all executed)
Release ETag equals the catalog checksum, 304 works, version URL `immutable`, `latest` `public, max-age=60`, unknown language 404. Duplicates counted (`accepted 0, duplicates 1`), future timestamp accepted (clamped). Foreign profile 404, no token 401, bad GUID 404. Favourite PUT/DELETE idempotent; 501st PUT 409 (cap 500). Profile DELETE removed the profile's events, favourites and question_progress rows (checked in the DB; the later `POST` for that profile is 404). Per-profile progress isolated across profiles and families. Release endpoint and learning endpoints never carried a name or query.

## Defects
| ID | Severity | Finding / repro |
|---|---|---|
| D1 | Low-Medium | Concurrent event posts for the same profile and question return 500 once the 3 retries in `ProgressRecorder` are exhausted. Repro: 40 parallel `POST …/events` (one new event each, same question) on PostgreSQL: 23×200, 17×500 (`DbUpdateConcurrencyException`, unhandled). Data stayed consistent (events 228 = 205+23, openCount 224 = 201+23), the idempotent client retries, and the app sends one flush at a time, so only two devices on one profile would hit it. Invisible to the SQLite tests. Suggest: catch exhausted retries and answer 409/503 (or loop longer). |
| D2 | Low | No rate limit on `/learning/…` (300 invalid and 150 valid requests in a row all processed; only the Identity auth and Content report policies limit). One token can write unbounded events (50 per call). |
| D3 | Low | A free family can add a locked premium question to favourites (PUT 204); the child cannot open it, the list shows the lock. Harmless, but counts toward the 500 cap. |
| D4 | Low (docs) | ADR-0007 S6 table and R9 traceability still say "stub entitlement, F06 not built"; F06 Billing is wired (`EntitlementService`). The gate was verified against the real Billing reader, not the stub. |
| D5 | Info | R9 says "free-tier items are marked"; the app marks only locked items (lock icon), free items have no mark. Confirm intent. |
| D6 | Info (Dev only) | In Development the unknown-property 400 returns the developer exception page incl. the request's `Authorization` header; Production returned an empty 400. Do not run Development publicly. |

## Read-through of mobile code (not executed on a device)
- Offline: cached release served first, revalidation in the background, release pinned; first launch offline shows "connect once". OK by reading and widget tests.
- Checksum: the SHA-256 of the raw bytes must equal the ETag; the cached file is re-hashed on every read; mismatch falls back to the cached copy, else error; lower version ignored. Signature is stored, not verified (known, founder decision). Same-version tampered bytes with a matching ETag would be accepted (no signature check).
- Residual: a 401/403 on `/full` (also an expired token whose refresh fails) deletes the cached full copy; a lapsed entitlement keeps premium text readable until the next successful revalidation (offline it stays).
- Fallback label shown per language version; locked items: title and lock only, prompt without purchase action, hero image only when text exists; search indexes locked titles only.
- Child mode: no external links or purchase action in the learning feature (no `url_launcher` use there); search text never stored or sent.
- Sign-out: `learning.reset`, `activity.reset`, images cache clear, `clearEntitled` wired in `main.dart`; deleted profile or account purges queued events. Queued events of a signed-out family stay on the device (ids only; server answers 404 for another family).

## Residual risks and what remains for a device
Not run, not claimed: any real device or emulator, TalkBack/accessibility, text scaling and tap targets, question screen < 2 s on a mid-range Android, real app restart/language switch, font rendering of Cyrillic, release signature verification, F05 reading progress, account-deletion purge job (30-day), event retention job (13 months), the stale `pending deletion` behaviour. The sign-out/401 cache behaviour was read, not executed on a phone.

## Fixes after QA (2026-12-30, branch `feature/f04-s6-qa-fixes`, developer; not committed)
| Defect | Fix | Evidence |
|---|---|---|
| D1 | `ProgressRecorder`: 12 attempts with random back-off (was 3 immediate); exhausted retries answer 409 + `Retry-After: 1`, never 500. | New tests: 30 parallel recorders on a SQLite file DB (counts exact), 8 parallel recorders of one event (counted once), `LE_TEST_PG` test with 40 parallel recorders on PostgreSQL 16 (stored = accepted = openCount; 3 runs passed; with the old 3-retry code it fails, 14 of 40 got through). |
| D2 | Fixed-window limit per client address on `/learning/...`, `Learning:RequestsPerMinute` (default 300; a school or carrier can put many families behind one address), 429. | `LearningRateLimitTests` (budget 5: 5x200, then 429). |
| D3 | Premium-only question + family without entitlement: `PUT /favorites/{id}` is 403 (same as `/full`). Port `IQuestionAccessReader` (SharedKernel) implemented by Content. | `QaFixTests` (403, nothing stored, free question 204, entitled family 204). |
| D4 | ADR-0007 S6 notes (items 6, 7), F04 brief R9 row corrected; "QA 2026-12-30" section added to ADR-0007; `LEARNING_API.md` updated. Statuses say not verified on a device. | docs only |
| D6 | `RouteHandlerOptions.ThrowOnBadRequest = false`, so 400s from binding no longer reach the developer exception page. | Build and tests only; **not run** against a live Development host. Unhandled 500s in Development still use the developer page. |
| D5 | Not changed (needs a product decision). | |

**Re-run after the fixes:** `cd backend && dotnet build` 0 warnings, 0 errors. `dotnet test` without Postgres: Architecture 21, Api 15, Identity 26, Learning 44 (+1 skipped Postgres test), Content 261 (4 skipped), Billing 42 (17 skipped): 0 failed. With `LE_TEST_PG` (local PostgreSQL 16, scratch role and databases, dropped afterwards): Architecture 21, Api 15, Identity 26, Learning 45, Content 265, Billing 59: 0 failed, 0 skipped. `python3 scripts/validate_ecosystem.py` PASS; `./scripts/check_duplication.sh` exit 0 (one more clone reported than before, a shared `using` block in `LearningModule.cs`). **Not run:** Flutter analyze/tests (no mobile file touched), any live API/curl pass, any device. `mobile/test/features/learning/qa_f04_acceptance_test.dart` does not exist in this checkout and was **not re-created** (the report does not hold the test inputs, so a faithful copy is not possible).
