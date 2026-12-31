# ADR-0007: Learning module for F04 (discovery, quizzes, favourites, progress)
Status: Proposed · Date: 2026-12-10 · Deciders: Founder (approval pending; open questions below)

## Context
F04 (`../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md`) is the child-facing loop: browse, read at the right level, quiz, favourites, progress, search, privacy-safe events. It consumes F02 releases (ADR-0004), F03 locale rules, F01 profiles (ADR-0003) and, later, F06 entitlements and F07 offline packs. Modules may not reference each other (ADR-0001); `LittleExplorers.Modules.Learning` is an empty stub today.
Evidence from the code:
- Releases are immutable per-language JSON (`ReleasePublisher.cs`), served anonymously with ETag = SHA-256 of the stored text, `latest` cached 60 s, numbered versions cached as immutable (`PublicEndpoints.cs`). The payload holds categories, and per question: id, category id, tags, age bands, `isFree`, title, short answer, three levels, objective, sources and the quiz **including the correct index**. Only approved text is in a release; question ids are language-neutral.
- **Gap against F04 acceptance 5:** the anonymous release carries the full text of premium questions. Any client, free or not, can read it. This must be fixed before premium content is published.
- Mobile already has `resolveLanguage` (F03-R3) and `chooseContentLanguage` (F03-R6 fallback) in `features/language/locale_resolution.dart`, `ApiClient` with bearer + refresh, and the active child profile in `SessionController`.
- Quiz correctness is data in the release, so feedback needs no server round trip.

## Options considered
**A. How mobile gets content**
1. Call a per-question API for each screen (always online, chatty, blocks F07). 2. Download the language release, cache it, work locally (chosen; matches F07 and the 2 s target). 3. Per-category packs now (needs the F07 pack design; deferred, the model allows it later).

**B. Premium protection (F04-R9, acceptance 5)**
1. Keep one public release and rely on the UI to hide premium items (fails the brief: "server enforces entitlement on content delivery"). 2. Encrypt premium text inside the public release (key distribution, weak). 3. At publish time store two artifacts per release, each with its own checksum: a **catalog** (everything, but premium questions reduced to id, category, tags, age bands, `isFree=false`, title) and the **full** payload (chosen). The catalog is anonymous; the full payload needs a bearer token and an entitlement. 4. Fetch premium questions one by one with auth (chatty, offline hostile).

**C. Search**
1. Server-side PostgreSQL full text (no Macedonian dictionary, Latin/Cyrillic folding needs custom code, and **search terms would be free-text child input sent to our logs and DB**). 2. Client-side index built from the cached release (chosen): offline, instant, the query never leaves the device. 3. A hosted search service (new dependency and processor, rejected).

**D. Events and progress**
1. Send raw events to a third-party analytics SDK (child-data processor, rejected for the MVP). 2. First-party `progress_event` rows with a closed schema, aggregated for analytics and F05 later (chosen). 3. Derive progress only from client state (lost on reinstall, F05 could not read it).

## Decision

### 1. Content flow on mobile (feature folder `mobile/lib/features/learning/`)
- `ContentRepository` interface (faked in tests, like `AccountsRepository`): `loadRelease(language)` returns a parsed release; implementation fetches `GET /api/v1/content/releases/{language}/latest` with `If-None-Match`, **hashes the raw response bytes** (never a re-serialised object) and compares with the ETag/checksum, then stores body + version in a local cache behind a `ReleaseCache` interface. MVP cache is a JSON file; F07 replaces it with SQLite without touching callers.
- Language per F03: `resolveLanguage` gives the learning language, the release for it is loaded; for a question missing there, `chooseContentLanguage` picks the fallback language, whose release is loaded lazily (mk, the source, is a superset in practice). The in-place language switch (F03-R5) loads the other release lazily and finds the same question by id. Never show text from a release the server did not approve (the release only contains approved text).
- A release version is **pinned for the running session**; a newer version is applied on next launch or pull-to-refresh, so lists do not shift under a child. Questions absent from the new release (archived) vanish from lists; progress and favourite rows stay (brief: historical progress kept). Cache hit with no network is the normal path; a first launch offline shows a plain "connect once to load questions" state.
- Premium: the app loads the **catalog**; premium items render locked with the parent-facing prompt (R9, no purchase action in child mode). For an entitled family it loads the **full** payload instead (`GET .../{language}/latest/full`, bearer required).
- Derived on the client, deterministically, from the release (no server calls): default level from `ageBand` (5–7, 8–10, 11–12; R2); **related questions** = shared tags scored first, then same category, stable tie-break by id, capped at 5, never empty if any other question in the category exists (R4); **daily question** = the free question with the lowest hash of (date, question id), so it is the same for everyone, works offline and rarely changes when questions are added; level choice is remembered per question view in memory only.

### 2. Release split (small change to the Content module, amends ADR-0004)
`content_release` gains `CatalogJson` and `CatalogChecksum`, filled by `ReleasePublisher` at publish time (the full payload and its checksum are unchanged and stay immutable). Endpoints:
- `GET /content/releases/{language}/latest` and `/{version}`: now return the **catalog** (anonymous, same caching, ETag = catalog checksum).
- `GET /content/releases/{language}/latest/full` and `/{version}/full`: bearer token plus entitlement check, `Cache-Control: private`.
Existing releases are back-filled by a migration that computes the catalog from the stored payload. Negative test: a free-tier token and an anonymous call get 401/403 on `/full`, and the catalog JSON contains no premium `shortAnswer`, level, quiz or source text.
Entitlement comes from a SharedKernel port `IEntitlementReader.HasPremiumAsync(familyId)`; Content does not reference Billing. Until F06 exists the default implementation answers "free" and a dev setting `Learning:AllPremiumOpen` lets local runs open everything.

### 3. Learning module (schema `learning`, PostgreSQL, EF Core, own migrations)
Ports in SharedKernel (same pattern as `IStaffDirectory`): `IProfileDirectory` (does this profile belong to this family, what is its age band and language), `IContentCatalog` (question id to category id, archived flag, free flag; implemented by Content), `IProfileDataEraser` (implemented by Learning, called by the Identity purge job and profile deletion, so ADR-0003's 30-day hard delete also removes learning rows).
Tables, all keyed by `profile_id` (random GUID, the pseudonymous id; no family id, no names):
- `progress_event` (`id` = client-generated GUID used as idempotency key, `profile_id`, `type`, `question_id`, `language`, `occurred_at`, `received_at`, nullable typed fields per event type listed below).
- `question_progress` (`profile_id`, `question_id`, `category_id` snapshot nullable, `first_opened_at`, `last_opened_at`, `open_count`, `meaningfully_viewed_at`, `best_correct`, `latest_correct`, `quiz_total`, `quiz_attempts`), updated in the same transaction as the event insert; categories explored and counts are queries over it.
- `favorite` (`profile_id`, `question_id`, `added_at`), primary key on both; removal deletes the row.
No foreign key to content tables (separate modules; ids are language-neutral so language changes never reset anything). Unknown or archived question ids are stored without error (F07-R8), with `category_id` null.

### 4. API (`/api/v1/learning`, bearer required)
- `POST /profiles/{profileId}/events`: batch up to 50, idempotent per event id (duplicates answered 200, ignored).
- `PUT|DELETE /profiles/{profileId}/favorites/{questionId}` (idempotent) and `GET .../favorites`.
- `GET /profiles/{profileId}/progress`: totals plus per-question best and latest, for the child's screen now and F05 later.
Every call derives the family from the token and verifies the profile through `IProfileDirectory`; a foreign profile id returns 404 (negative-tested, as in ADR-0003). The route id is never trusted on its own.

### 5. Privacy-safe events (F04-R10, acceptance 6)
Closed enum `question_opened`, `related_question_opened` (adds `from_question_id`), `quiz_started`, `quiz_completed` (adds `correct`, `total`, both small ints), `favorite_added`. Allowed fields: ids, enum, language code, timestamps, ints. The endpoint uses a strict contract: unknown properties return 400, strings are only the enum values and GUIDs, the client timestamp is clamped to the receive time. **Search is never an event** and queries are never logged, sent or stored. Server logs carry the event type and profile id only. A schema test fails the build if any event model gains a free-text field. No third-party SDK in the MVP. Retention of raw events is an open question; aggregation for KPIs is a later task that reads these rows.

### 6. Search (F04-R8, F03-R8), client side
A `SearchIndex` is built in memory when a release loads (title, short answer, tags). Both index and query are normalised to one **skeleton form**: lower case, Cyrillic mapped to base Latin letters ignoring digraph detail (ш→s, ж→z, ч→c, џ and ѕ→z, ѓ→g, ќ→k, љ→l, њ→n, х→h, ц→c, others letter for letter), and Latin input folded the same way (š ž č to s z c; `sh zh ch gj kj lj nj dz` to the same skeleton). So "zosto", "зошто" and "zošto" all become `zosto`. Matching is token-prefix; ranking is title prefix, title contains, short answer, tags. The folding is one pure function with a table-driven test list (including the F03 acceptance 5 case). Revisit server search only if the library outgrows memory (thousands of questions) or the web portal needs it.

### 7. Quiz behaviour (R5)
Items and correct answers come from the release; feedback and the item explanation are shown immediately on the device; a question without a quiz skips the step. Attempts are retakeable; the server keeps the aggregates above (best, latest, attempts). The score is **self-reported by the client**: acceptable because nothing is awarded for it and no entitlement depends on it.

### 8. Proposed slice order (each its own task and PR)
1. **S1 Content gate (backend, Content + SharedKernel):** release split, `/full` endpoint, `IEntitlementReader` default, back-fill migration, negative tests (acceptance 5). Small, and it blocks publishing any premium content.
2. **S2 Browse and read (mobile):** `ContentRepository` + cache, categories home, question view with levels, fallback label, related, locked items (R1 partly, R2, R3, R4, R9). No backend beyond S1.
3. **S3 Learning backend + quiz (backend, then mobile):** module tables, ports, events endpoint with schema test, quiz UI and result upload (R5, R10, R7 data).
4. **S4 Favourites, daily question, progress screen (mobile + backend endpoints):** R6, R1 rest, R7 view.
5. **S5 Search (mobile):** skeleton fold and index (R8).
6. **S6 Hardening:** performance on a mid-range Android, accessibility check, independent QA over the acceptance list, traceability update.
S2 and S3-backend touch disjoint files and can run in parallel after S1. F06 replaces the entitlement default, F07 replaces the cache and adds the upload queue, F05 reads `GET .../progress`; none blocks F04.

## Consequences
+ Offline-friendly, fast, and the query text never leaves the phone. + Premium protection is enforced where the brief asks, at delivery. + Progress survives reinstall and is readable by F05; deletion rides the existing purge.
− Releases get larger on disk (two artifacts per release) and the Content module changes (small migration). − Client-side search, related and daily logic are duplicated per client (web portal will need its own port; the fold function and its test list are the shared spec). − Self-reported quiz scores can be faked; accepted. − Until F06 exists, all families are "free", so premium cannot be tested end to end beyond the default and dev switch.
Risks: release size on low-end phones (measure in S6; per-category packs are the escape hatch); the checksum is not tamper-proof (signing still deferred, ADR-0004).
Would change if: the library grows past what one file holds (move to packs, F07), a web client needs server search, or the founder wants a hosted analytics tool (new ADR and privacy review).

## Open questions for the founder (not decided by this ADR)
1. **"Meaningfully viewed" (F04-R7).** Recommended: any of (a) 15 s foreground on the question screen, (b) scrolled to the end of the shown level, (c) quiz started. Computed on the client, sent as a flag on the event. Alternative: count every open (simplest, inflates progress). Needs a number and a choice.
2. **Free-tier size and daily limits.** Content already carries `isFree` per question; the count per category is data, not code. Recommended: decide after pricing tests (brief), keep the daily question always free, and add no daily cap in the MVP. Needs the launch number.
3. **What a locked item shows.** The catalog keeps title only for premium. Alternative: title plus short answer as a teaser (better conversion, but premium text becomes public).
4. **Quiz types and pass rules.** Recommended: multiple choice and true/false as already supported, no pass/fail, per-item feedback, retake allowed, show "x of y".
5. **Related questions.** Recommended: tags then category (as in section 1), manual curation later via an optional field in the release.
6. **Rewards/badges.** Recommended: none in the MVP.
7. **Fallback demand (F03-R6 "log demand").** Needs an aggregate-only signal (a counter by question and language) that is not in the R10 event list. Add a sixth event type or a separate counter endpoint? Needs an approved brief change.
8. **Raw event retention.** Suggest 13 months, then aggregate and delete. Needs a decision and a privacy-policy line.
9. **Daily question scope.** Free questions only (recommended) or any question the profile can open.

## Slice S1 implementation notes (2026-12-10, PR pending review; the ADR itself stays Proposed)
Built: catalog columns on `content_release` (migration `AddReleaseCatalog`), `ReleaseCatalog.Build`, anonymous `latest` and `{version}` now serve the catalog, new `latest/full` and `{version}/full` (bearer, entitlement, `Cache-Control: private`, `Vary: Authorization`), `IEntitlementReader` in SharedKernel with `StubEntitlementReader`.
- **Deviation from section 2, back-fill:** not done in the SQL migration. The migration only adds nullable columns; the application computes, signs and stores the catalog of an old release on its first read (`ReleaseCatalog.EnsureAsync`, also from the version list). Reason: the rules live in C# and the catalog must be signed with the configured key. The full payload is never modified.
- **Signing (PR 31 kept):** the catalog and the full payload each have their own checksum and ES256 signature over the exact bytes served. `X-Release-*` headers on the anonymous URLs now describe the catalog; on `/full` they describe the full payload. The version list shows the catalog checksum and signature. The CMS release list and publish response show both checksums.
- **Allow-list, fail-safe:** a locked question keeps only `id, categoryId, tags, ageBands, isFree, title`. A question without `isFree: true` counts as locked.
- **Stub provider:** `StubEntitlementReader` answers "not premium" unless `Learning:AllPremiumOpen=true` (dev only) or the family id is in `Entitlements:Stub:PremiumFamilyIds`. No payment provider; F06 replaces it with `services.Replace`. Staff accounts get no special access.
- **Assumptions taken from the ADR's recommended answers (open questions 2, 3, 9; not yet decided by the founder):** a locked question shows its title only (no teaser); free-tier size stays data (`isFree` per question); daily question scope is not touched in S1.
- Known limits: a catalog back-filled while no signing key is set stays unsigned; first read of an old release writes to the database once.
- Existing clients that read premium text from the anonymous release will stop seeing it. None ship yet (mobile S2 is not built).

## Slice S2 implementation notes (2026-12-10, PR pending review; the ADR itself stays Proposed)
Built in `mobile/lib/features/learning/` (mobile only): `ApiContentRepository` + `FileReleaseCache`, categories home, question list, question view, locked prompt; MK/EN strings.
- **Loading rule:** cache first (works offline); the same call revalidates in the background with `If-None-Match`, which only updates the cache, so the release in use stays pinned until next launch or pull-to-refresh. First launch with no cache and no network shows "connect once". A signed-in session tries `/full` first and falls back to the catalog on 401/403 (and then deletes any cached full copy); sign-out deletes cached full releases.
- **Integrity:** the SHA-256 of the raw response bytes must equal the ETag, and the cached file is re-hashed on every read; a mismatch is never used. A lower version than the cached one is ignored (replay).
- **Signature: stored, not verified.** ADR-0004's addendum wants the active public key shipped in the app build and ES256 verification; neither exists (no key is generated or configured anywhere, and Dart has no P-256 verify without a new package such as `pointycastle`). The signature and key id are saved with each cached release so a later task (F07) can verify without a re-download. Decision for the founder: add the dependency and the key in S6/F07, or earlier.
- **Dependencies:** `crypto` and `path_provider` moved from transitive to direct in `pubspec.yaml` (both were already in `pubspec.lock` and in the build; no new code ships).
- **Assumptions (ADR recommended answers, not yet decided by the founder):** locked question shows title only, no teaser (open question 3); related = tags then category (5); no rewards (6). Cache is a JSON file per language and tier (section 1). Both languages are loaded so questions missing in the learning language can be shown in the fallback language (F03-R6); a language that has no release yet simply contributes nothing.
- **Not in S2:** quiz, events, favourites, daily question, search, in-place language switch on the question view (F03-R5), report button (F02-R8 follow-up). The question list is a lazy `ListView`, not server-paged, because the whole release is local.
- **Known limits:** entitlement changes (a purchase, a lapse) show at the next launch or pull-to-refresh; no device or emulator has run the UI (widget tests only).

## Slice S3 backend implementation notes (2026-12-10, PR pending review; the ADR itself stays Proposed)
Built: module tables, ports, events/favourites/progress endpoints, schema tests, purge hooks. Contract for the mobile thread: `../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/LEARNING_API.md`.
- **Assumptions taken from the ADR's recommended answers (not yet decided by the founder):** question 1 "meaningfully viewed" = 15 s in the foreground, or scrolled to the end of the shown level, or quiz started (the client sends the flag; the server also counts `quiz_started`/`quiz_completed`); question 4 no pass/fail, retake allowed, "x of y"; question 6 no rewards; question 8 raw events kept 13 months then deleted (`Learning:EventRetentionMonths`), aggregates and favourites kept. Question 7 (fallback demand counter) is not built.
- **Additions not spelled out in the ADR:** composite key (profile id, event id) for idempotency; event timestamps clamped to receipt time and to 90 days back; batch limit 50; favourites capped at 500 per profile (`Learning:MaxFavoritesPerProfile`); optimistic `Version` on `question_progress` with up to three retries; `favorite_added` is analytics only (the PUT creates the favourite); a quiz whose size changes resets `best`.
- **Deviation:** `category_id` stays null. The ADR's `IContentCatalog` port is not built (it would touch the Content module, out of this slice), so progress is not categorised server-side and `categoriesExplored` is not served; the client derives it from the release. Follow-up: add the port in Content and fill the column.
- **Deletion:** `IProfileDataEraser` (SharedKernel) is called by the profile DELETE endpoint and by `AccountPurger` before Identity rows are removed; if an eraser fails the account stays and the hourly purge retries.
- Server logs: the module writes no log lines for events. Request bodies are never logged.
- Tests written, not executed locally (no .NET SDK in the authoring session); CI is the verification. The migration, designer and model snapshot were written by hand, not generated by `dotnet ef`: regenerate or diff them against `dotnet ef migrations add` output when an SDK is available.

## Slice S5 implementation notes (2026-12-10, PR pending review; the ADR itself stays Proposed)
Built in `mobile/lib/features/learning/` (mobile only): `search_fold.dart`, `search_index.dart`, `search_screen.dart`, a search button on the home body; MK/EN strings.
- **Follows section 6** with these details the ADR left open (assumptions, mine, not founder decisions): the fold also maps `ѐ ѝ`, accented Latin vowels and drops combining marks; digraphs `sh zh ch gj kj lj nj dz dj` are collapsed after mapping Cyrillic letter for letter (so Cyrillic `нј` and Latin `nj` agree); `đ ђ` fold to `d`, `ć ћ` to `c`. Rare collisions (English words are folded too, for example `fish` becomes `fis`, identically on both sides) are accepted: the child only needs to find the question.
- **Matching:** every typed word must be the start of a word in the question; rank 0 title starts with the typed text, 1 all words in the title, 2 title plus short answer, 3 plus tags; ties by folded title then id; at most 100 results.
- **Premium (R9):** a locked question is indexed by its title only (no tags), so nothing invisible can make it match; it shows the lock and opens the parent prompt.
- **Privacy:** the query lives only in the search widget: no event, no storage, no logging, no route name; keyboard suggestions, autocorrect and personalised learning are switched off for the field. A source test fails the build if the search files gain print/log/network/storage/event calls.
- **Scope:** the learning language's text (fallback text where F03-R6 applies); searching across both languages at once is not built. No font added (open founder decision). Not built: recent searches (would store child input), voice search (out of MVP).
- **Tests:** 203 Flutter tests executed-passed, `flutter analyze` clean (Flutter 3.50.2 stable). One S4 test helper now scrolls to the category card because the new search button pushes it down on a 420 px tall test screen.

## Slice S6 hardening notes (2026-12-10, PR pending review; the ADR itself stays Proposed)
Review of F04 end to end against the brief's seven acceptance criteria. Neither a .NET SDK nor Flutter was available in this session, so nothing was run locally; CI is the verification for everything below, and "covered" means a test exists in the repository.

| # | Acceptance criterion | Verdict |
|---|---|---|
| 1 | Age-band default level, switch per question view | Covered (mobile `learning_flow_test`, `library_test`). |
| 2 | Fallback with label, never raw machine text | Covered (releases hold approved text only; `library_test`, `learning_flow_test`). |
| 3 | Quiz result in progress, later F05 | Covered for progress (backend `LearningTests`, mobile `activity_flow_test`); the F05 read is F05's job. |
| 4 | Favourite survives restart and language change | Server-side per profile and by question id: covered. A real restart on a device was not run. |
| 5 | Free tier cannot fetch premium full content | Covered by `PremiumGateTests` (catalog allow-list, anonymous 401, free and staff 403, private cache headers, signed bytes). Reviewed again, no gap found. |
| 6 | No name, free text or location in events | Covered by `SchemaTests` (closed field kinds), `EventValidator` (unknown properties rejected) and the mobile closed-key test. |
| 7 | Search handles Cyrillic and Latin | Covered (`search_fold_test`, `search_test`). |

**Defects fixed (small, mobile):**
- *Unsent events outlived a deleted child.* Deleting a profile or the account removed the server rows (erasure, 30-day purge) but left the child's queued events in `pending_events.json` on the phone until a send happened to be answered with 404; offline they stayed indefinitely. `SessionController.onDataErased` now fires on profile and account deletion and `ActivityController.discardPending` drops them from memory and from the file (wired in `main.dart`).
- *A failing event store raised an uncaught async error* from the fire-and-forget flush after every recorded event. The error is now swallowed there (events stay queued in memory and the next flush retries).

**Tests added** (`mobile/test/features/learning/hardening_test.dart`): the two fixes above, and a size check on a synthetic 1,500-question release (decode, merge, daily question, search index under 2 s; a search keystroke batch under 1 s; download under 8 MB). The time budgets are loose on purpose so a slow CI runner does not flake; they are a regression tripwire, not a measurement on a phone.

**Not closed (needs a device, a decision, or is out of scope):**
1. *Performance on a mid-range Android* (question screen interactive < 2 s): no device or emulator; only the pure-Dart cost was checked. Real measurement stays open.
2. *Accessibility check* (screen reader, text scale, tap targets): code has labels, tooltips and semantics on the interactive widgets, but nobody ran TalkBack. Open.
3. *Release signature verification in the app*: not added, by instruction (founder decision, section 2 above).
4. *Font choice* for Cyrillic and Latin glyphs: not picked, by instruction (founder decision).
5. *Offline*: the cached release, daily question and search work without a network (covered); favourites and progress need a connection by design (no offline queue for favourites, S4). Sign-out leaves queued events of the signed-out family on the device; they hold ids only and are dropped by the server's 404 if another family signs in. Deleted profiles and accounts are now purged (above).
6. *Premium entitlement:* corrected 2026-12-30. F06 Billing is wired in (`EntitlementService` replaces the stub whenever a database is configured; the stub only remains in a host without a database). The gate was verified against the real Billing reader in the QA run (see the QA 2026-12-30 notes below). `PremiumGateTests` themselves still use the stub.
7. *Backend tests:* corrected 2026-12-30. They were run locally in the QA pass (SQLite suites, plus the PostgreSQL-gated ones with `LE_TEST_PG`); see the QA notes below.
8. *Server-side event storage while the account is only "pending deletion"* (30-day grace) is kept on purpose so Cancel restores everything; the device queue of a pending-deletion account is dropped (analytics only, no user-visible loss).
9. Still open from the slice list: in-place language switch on a question (F03-R5) and the reader report button (F02-R8 follow-up). The nine open founder questions at the top of this ADR are unchanged.

## QA 2026-12-30 (independent QA, fixes in branch `feature/f04-s6-qa-fixes`)
Report: `../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/QA_REPORT_F04.md`. Not independently verified on a device; the verdicts above stay "covered / executed on the API", never "device-verified".
- **D1 concurrent ingestion.** `ProgressRecorder` now retries up to 12 times with a short random back-off (it was 3 immediate retries, so 17 of 40 parallel posts to one question ended 500 on PostgreSQL). When the retries run out the endpoint answers **409 with `Retry-After: 1`**, never 500; nothing of that batch is stored and the same event ids can be resent (idempotent). Tests: parallel recorders on a SQLite file DB, and a `LE_TEST_PG`-gated 40-parallel test on PostgreSQL.
- **D2 rate limit.** The learning endpoints use a fixed-window limit per client address, `Learning:RequestsPerMinute` (default 300, raised from 120 after review: a school or mobile carrier can put many families behind one address), answering 429. In memory only; per-address partitions are capped at 50,000 with one shared overflow partition (shared helper `RateLimitPartitionKeys`, also used by Content reports); the key is the address because the limiter runs before authentication.
- **D3 premium favourites.** `PUT .../favorites/{questionId}` for a premium-only question answers **403** (title "Premium content needs an active subscription.", the same as `/full` for a free parent) when the family has no entitlement. A question id Content does not know stays accepted (204), as before. The lookup is the new `IQuestionAccessReader` port in SharedKernel, implemented by Content from the question row (`IsFree`).
- **D6 Development.** Minimal-API binding errors (400) no longer throw into the developer exception page in Development (`RouteHandlerOptions.ThrowOnBadRequest = false`), so the request's `Authorization` header is not echoed. Unhandled server errors in Development still use the developer page; do not run Development publicly.
- Still open from the report: D5 (free items are not marked, only locked ones; intent to confirm) and everything that needs a device.

## Related
F04 brief · F02 brief, ADR-0004 (amended by section 2 once accepted) · F03 brief · ADR-0003 (profiles, purge) · ADR-0001 · F05, F06, F07 briefs
