# Feature Master Brief — F07 Offline Content and Queued Progress
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F07 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: business plan §6 (basic offline), pricing §2 (downloadable content), KPI spec §4 (offline usage). Context: `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`.

## Purpose and value
Families on slow, expensive or no connectivity can still use the app (travel, schools, rural areas). Offline support also makes the first-question experience fast.

## Scope / out of scope
**In:** downloading content packs per language/category (from F02 releases), reading cached questions offline, taking quizzes offline, queueing progress events and syncing them later, managing downloads (storage, delete).
**Out (MVP):** offline purchases, offline account creation, background sync of large media on cellular by default, web offline/PWA (consider later).

## Actors and permissions
Parent/child on the mobile app. Downloads available per entitlement (F06).

## Main user journeys
1. Parent (or child with parent approval) downloads a category in the learning language over Wi-Fi.
2. Child reads and takes quizzes with no connection; progress is saved locally.
3. App reconnects, uploads queued progress, and updates changed content.
4. Parent clears downloads to free storage.

## Functional requirements (all Approved)
- **F07-R1** Content is downloaded as signed, versioned packs per language and category (F02-R7); the app shows pack size before download.
- **F07-R2** Cached questions, illustrations and quizzes work without a connection (SQLite + files).
- **F07-R3** Progress/quiz/favourite events are written locally with idempotency keys and uploaded when online; duplicates are harmless.
- **F07-R4** The server is authoritative for entitlements and content; the app updates packs when a newer release exists and removes withdrawn questions.
- **F07-R5** Offline access to premium packs remains valid for a bounded grace period after the last successful entitlement check; after that, premium packs are locked until the next check.
- **F07-R6** Downloads default to Wi-Fi only; user can change this.
- **F07-R7** Parent can view storage used and delete downloaded packs; deleting never deletes progress.
- **F07-R8** If an uploaded event refers to a removed question or an expired entitlement, it is stored without error and handled by server rules (no data loss, no crash).

## Business rules and edge cases
Language change while offline uses packs already downloaded; missing language triggers the F03 fallback label. Two devices on one family: events merge by idempotency key; last-write-wins only for favourites. Clock manipulation must not extend the offline grace period indefinitely (use server-signed validity).

## Dependencies and data ownership
Consumes F02 releases, F03 locale rules, F04 events, F06 entitlements. Owns the local cache schema and the sync queue.

## Security, privacy, performance
Packs are integrity-verified (signature/checksum); local database holds no payment data; local data removed on logout/account deletion. App with the first 100 questions cached starts and shows a question offline within 2 s on a mid-range Android (target). Sync uploads in batches and retries with backoff.

## Acceptance criteria
1. With airplane mode on, a downloaded category can be browsed, read and quizzed.
2. Progress made offline appears on the server and in F05 after reconnecting, exactly once even if the upload is retried.
3. A tampered or incomplete pack is rejected and the previous valid pack remains usable.
4. After the offline grace period without an entitlement check, premium packs are locked; free packs still work.
5. Deleting downloads frees storage and keeps progress and favourites.
6. A withdrawn question is removed from the device after the next sync without breaking progress history.
7. Changing the device clock does not extend premium access.

## Related briefs
F02 · F03 · F04 · F06.

## Open questions
- Is offline in the MVP or early v1 (founder decision after sizing the effort)?
- Offline grace period length (e.g., 7 days?) and who decides.
- Pack granularity (per category vs per language) and maximum size.
- Local database/encryption choices (ADR needed when work starts).

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F07-R1 | Not started | – | – |
| F07-R2 | Not started | – | – |
| F07-R3 | Not started | – | – |
| F07-R4 | Not started | – | – |
| F07-R5 | Not started | – | – |
| F07-R6 | Not started | – | – |
| F07-R7 | Not started | – | – |
| F07-R8 | Not started | – | – |
