# QA report: F02-R6 media rights register, publish gate, rights/expiry review

Branch `feature/f02-r6-expiry-review` (commit 43f0ffb), 2026-12-30. Tester did not write the code. No production code or tests changed.
Basis: brief R6 + criterion 4, ADR-0012. Cases derived from the requirement, then compared with the existing tests.

## Executed and passed
**Suites** (exact commands as requested): `dotnet build` 0 warnings/errors. `dotnet test`: 260 passed + 4 skipped Content (Postgres-gated). With `LE_TEST_PG` set to local PostgreSQL 16, every project passed (Architecture 21, Api 15, Identity 26, Learning 40, Billing 59, Content 264; 0 failed, 0 skipped). `ng build cms` OK. `ng test cms` 108/108. `validate_ecosystem.py` PASS.

**Live run on real PostgreSQL 16** (own DB `le_r6qa`; Identity, Content and Media migrations applied with dotnet-ef; API on :5295; bootstrap Admin plus Author/Reviewer/Publisher staff; curl/Python):
1. Upload rules: licensed and commissioned need author, licence, territory and agreementRef (each missing or blank gives 400 naming the field); full set gives 201. placeholder and ai_assisted need no rights (201). Unknown or missing sourceType gives 400. Text field 200 chars gives 201, 201 chars gives 400. Duplicate bytes give 409. Empty file, bad Base64, GIF, SVG and truncated PNG give 400. More than 5 MB gives 413. Width over 8192 gives 400. Placeholder seed 100/101 and width 0/oversize behave as specified. An already-expired date is accepted at upload (201); the publish gate then handles it.
2. Publish gate (question with hero image, AllowPlaceholders=false): placeholder gives 409, ai_assisted gives 409, expired yesterday gives 409 "expired", blank alt gives 409, an image never given alt gives 409. Expiry **today** publishes (201). The same asset aged to yesterday directly in SQL gives 409, and back to today publishes again (an identical re-publish gives the normal "Nothing has changed" 409). A withdrawn image gives 409 "withdrawn". Attaching a withdrawn asset or a random id gives 400.
3. Rights review: 401 anonymous, 403 parent, 200 for Author, Reviewer, Publisher and Admin. Default window 60. withinDays 0, -1, 366, abc, 1.5 and empty give 400; 1 and 365 give 200. Day 365 is included and day 366 excluded. Expired yesterday gives `expired` with daysLeft -1; expiry today gives `expiring_soon` with daysLeft 0. Withdrawn assets are excluded. Order is expiry ascending, no-expiry rows last. With 520 extra rows, exactly 500 items are returned and `truncated=true`. A placeholder with an expiry inside the window is listed. The endpoint changes nothing.
4. Withdraw: Admin, Author and Reviewer get 200; Publisher, parent and anonymous are refused (403/403/401); unknown id gives 404; repeating it gives 200 with no change. After withdrawal `/api/v1/media/images/{hash}` gives 404 (it gave 200 before), the asset leaves the rights review, stays in `/cms/media` with status `withdrawn`, and a release that still carries it is refused.
5. Permissions: media list/get/upload/placeholder/withdraw are Author, Reviewer and Admin for writes; Publisher is read-only on media; parent 403 on everything; anonymous 401. Publish: Publisher and Admin only (Author, Reviewer, parent 403; anonymous 401). Independent review is enforced (Admin who wrote the text cannot approve it).

## Executed and failed (defects)
- **D1, Low-Medium, rights-review flag and label.** An active licensed/commissioned asset with missing rights AND an expiry date beyond the window (or in the past) gets the date-based flag. Repro (rows inserted in SQL, since upload blocks this): licensed, author NULL, expires +200 days, `GET ...?withinDays=60` returns `flag=expiring_soon`, `daysLeft=200` (outside the window), `missingFields=["author"]`. An expired row with all rights missing returns `expired` only. The CMS `label()` prints "Expiring soon"/"EXPIRED" and never shows `missingFields`, so reviewers cannot see that rights data is missing. Impact is low because the API cannot create such rows today (legacy or manual data only). Suggested fix: show missing fields for every flag, and do not call an item outside the window "expiring_soon".
- **D2, Low, copy.** `media-library.component.ts` line 65 says uploading needs "Author, Reviewer, Publisher or Admin"; the API and `caps().write` allow Author, Reviewer, Admin (Publisher gets 403 on upload and withdraw). Not introduced by R6.

## Could not execute / not tested
- Rights-review page in a real browser against the live API (only the 108 Karma specs ran; no e2e screenshot).
- Real CDN/cache purge after withdraw (hosting-dependent, ADR-0012 I5). Clock-based expiry was exercised by editing the date in SQL, not by waiting a day or changing the server clock.
- Concurrency: simultaneous duplicate upload is covered by existing code but not stressed here.

## Observations (not defects)
- `PUT .../translations/{locale}` with `imageAlt: null` keeps the old alt (only blank clears it). Matches the partial-update style but is easy to trip over.
- The rights-review page offers 30/60/90 days only; the API accepts 1-365.
- A Publisher can read the review but cannot withdraw from it (button hidden). Confirm that is intended (Publisher owns the release decision).
- At the 500 cap, no-expiry incomplete-rights rows are the ones dropped first (the truncation notice is shown).
- Web territory input `maxlength=100` vs API 200.

## Still required
Decision on D1/D2; optionally a browser check of `/media/rights-review` with a Publisher and an Author session; a test for D1 once a fix is chosen.

Cleanup: API process stopped and DB `le_r6qa` dropped (only my own). Scratch scripts live in the session scratchpad `r6qa/`.

## Fixes after review
- **D1 fixed.** `RightsReview` flags `expired` if daysLeft < 0, `expiring_soon` only if an expiry is set and daysLeft <= window, otherwise `incomplete_rights`; `missingFields` is filled for every item. The CMS label appends "; rights data missing: ..." to any flag. New backend test (expired + missing, outside-window + missing, in-window + missing) and two web specs.
- **D2 fixed.** Upload copy now reads "Author, Reviewer or Admin".
- Also: Withdraw now asks for an inline confirmation (Confirm/Cancel, specs added); the endpoint test uses wide date margins so a UTC-midnight rollover cannot flip it.
- Recorded as intended: Publisher cannot withdraw (follows `media.write`); placeholder/ai_assisted assets with an expiry are listed; no-expiry rows sort last and are cut first by the 500 cap.
- **Re-run (2026-12-30, after fixes, SQLite only, no Postgres):** `dotnet build` 0 errors; `dotnet test` Content 261 passed + 4 skipped (Postgres-gated), Architecture 21, Api 15, other projects all passed with 0 failed; `ng build cms` OK; `ng test cms` 110/110; `validate_ecosystem.py` PASS; `check_duplication.sh` exit 0. The live PostgreSQL run and browser check were not repeated.
