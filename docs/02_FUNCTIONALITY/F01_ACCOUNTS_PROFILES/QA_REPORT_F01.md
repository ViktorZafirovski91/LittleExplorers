# F01 Accounts and family: independent QA report
Date 2026-12-30 · Role: `qa` (did not build F01) · Branch `qa/f01-independent` from `master` at `edde8f3` (PR 112) · Nothing committed or pushed.
Scope: brief R1-R7 and acceptance 1-7, ADR-0003, ADR-0010, ADR-0014, `SECURITY_CHECKLIST.md`, `CHILD_PRIVACY_CHECKLIST.md`. Surfaces: Identity backend, mobile UI code, Flutter web portal (`--csp` build), CMS login.
Status words: **EP** executed-passed · **EF** executed-failed · **NE** not executed.

## 1. Suites (all run by me, own scratch PostgreSQL role/DB, dropped afterwards)
| Suite | Command | Result |
|---|---|---|
| Backend, all projects, `LE_TEST_PG` set | `cd backend && dotnet test` | **EP** 483/483 (Architecture 21, Api 15, Learning 49, Billing 59, Identity 74, Content 265; 0 skipped) |
| Backend Identity after my fixes | same, Identity only | **EP** 79/79 (74 + 5 new `QaF01Tests`); the 5 new tests **fail on unfixed code** (verified by stashing the fixes) |
| Flutter analyze / test | `flutter analyze`, `flutter test` | **EP** no issues; 367/367 |
| Flutter live test | `LIVE_API=... flutter test test_live` (API with `Identity__DefaultProfileLimit=2`) | **EF** 0/1: `ApiFailure.limitReached` (see D13) |
| CMS unit tests | `ng test cms` (headless Chrome) | **EF** 115/116 (twice): `MediaLibraryComponent uploads a valid file as Base64 JSON`, `NG04002 Cannot match any routes 'sign-in'`; media is not F01, but the suite is red on master |
| Portal e2e `scripts/web_portal_e2e.js`, `--csp` build, via `serve_web_preview.mjs` | 2 runs | **EP** 13/13 steps both runs; console: only WebGL GPU-stall warnings, one 409 (PIN verify before a PIN exists) and one 401 (see D12) |

## 2. Acceptance matrix
| Req / criterion | Evidence | Result |
|---|---|---|
| **R1** register + verify email | `F01Tests.Parent_registers_confirms...`, `Unconfirmed_email_cannot_sign_in`, `Invalid_or_reused_confirmation_codes_are_rejected`; live curl: register 202, login before confirm 401, confirm 204, login 200; portal e2e register → email link → confirm | **EP** (but see D2, D4) |
| **R2** sign in / out / reset | live: login, `/auth/me`, logout 204 then refresh 401, reset with valid token 204, token reuse 400, old password dead, weak new password 400; unit `Forgotten_password_can_be_reset...`; e2e forgot → link → reset → sign-in | **EP**. Reset-token **expiry NE** (ASP.NET default 1 day, not configured, no test, no clock control). Access token stays valid after logout (200 until 15 min): accepted trade-off in ADR-0003 |
| **R3** 1..n profiles, capped by entitlement | live: Free = 1 (2nd create 409 "Your plan allows up to 1 child profile(s)"); admin grants Family → 4 profiles, 5th 409; 12 parallel creates → exactly 1 profile | **EP** |
| **R4** profile minimisation | live: 10 forbidden members (`realName, firstName, dateOfBirth, birthDate, photo, location, email, contacts, phone, avatarUrl`) all 400; bad types/null/blank/500 chars/bad band/bad language 400; text/plain 415; DB table has only the 5 allowed columns + ids; portal form shows nickname ("not a real name"), avatar, age band, 2 languages only | **EP**. Display name is free text (cannot technically block a real name; UI warns) |
| **R5** switching w/o password, gate for settings | server: PIN set/verify, 5 failures → 429 lock, parallel 30 guesses → 5×403 + 25×429; portal: Settings asks PIN; mobile: Flutter tests `accounts_flow_test.dart` | **EP**, with **D1 (High) fixed** and **D7 open**. Mobile on a device/emulator **NE** |
| **R6** delete profile/account, export | live: export 200 JSON (`account{Email,CreatedAt}, profiles, consents`; no hash/PIN/stamp/token), 401 without token; deletion request 202, status shows date, cancel 204; **purge executed by the real `AccountPurgeService`** after setting `DeletionRequestedAt` to 29 d (kept) and 31 d (gone: account, profiles, consents, refresh tokens, roles); login after purge 401; portal download + delete + cancel | **EP** for Identity data. **Not complete**: D6 |
| **R7** consent record | live: `consent_record` row (type, policy version, agreed_at) after register; export lists it; purge removes it | **EP**, but **D2** can create a confirmed account with no consent row |
| Acc. 1 register→profile < 3 min | e2e scripted flow runs in well under a minute wall time (not a human-timed run) | **EP** (automation only); human timing **NE** |
| Acc. 2 no cross-family access | live IDOR: A PUT/DELETE B's profile → 404 identical to random GUID; B's data intact; A's export has no B data; `familyId` in body → 400; unit `A_parent_cannot_read_change_or_delete...` | **EP**. Learning/Dashboard IDOR is F04/F05 scope, **NE** |
| Acc. 3 no real-name/DOB/photo/location | see R4; UI form checked via accessibility tree at 1280 and 360 px | **EP** |
| Acc. 4 limit refused with clear message | see R3 | **EP** |
| Acc. 5 gate in mobile app | Flutter widget tests + code reading (`parent_gate.dart`, `profile_screens.dart`) | Settings/dashboard gated **EP (tests)**; profile edit/delete/add not gated (D7). Device **NE** |
| Acc. 6 deletion + export | see R6 | **EP** Identity; D6 open |
| Acc. 7 failed logins throttled | live: 5 wrong → 6th and correct password both 401 (locked, 15 min); `LockoutEnd` in the past → login works and counter resets; rate limit 30/min/IP: 30×401 then 429 (shared bucket with register); `Repeated_failed_logins_lock_the_account` | **EP** |

## 3. Security / privacy checklist items observed
- Refresh rotation (ADR-0010) live: rotate OK; replay inside 20 s grace → one sibling 200; replay after 22 s → 401 and the whole family (incl. newest token) 401; other family unaffected; logout/reset/delete revoke all; empty/garbage/5000-char token 401. **EP**.
- Enumeration, response bodies: register (new / confirmed / unconfirmed) all `202` empty; forgot-password (known / unknown / unconfirmed) all `202`; login (wrong pw / unknown / unconfirmed / locked) one identical 401 body. **EP**, except reset-password (D3, fixed) and timing (D4).
- Strict JSON: unknown members 400 on all auth and profile endpoints; wrong types 400; 20 MB body 400; `{}`/`null`/`[]`/empty 400; no 5xx except D2. **EP** (SetPin gap D9 fixed).
- Headers/CORS: no CORS (same-origin proxy design); `X-Content-Type-Options: nosniff` only; no HSTS/CSP on the API (documented host-level); swagger only in Development (404 in Production); no stack trace in Production 500. Token and export responses lack `Cache-Control: no-store` (D11).
- Logs: grepped all API logs from my runs (8 files, ~12 k lines) for emails, passwords, `CfDJ8` tokens, refresh tokens, PINs: **0 hits**. Reuse/grace logs carry ids only. (Development 500 page prints a stack trace to the HTTP response and log, no secrets.) **EP**.
- Portal under strict CSP (`default-src 'self'; script-src 'self' 'wasm-unsafe-eval' ...` injected by Playwright on the HTML response): **0 `securitypolicyviolation` events**, no console errors besides D12. Deep links (`confirm-email` with/without params, bad code, `reset-password` with/without token, `/settings`, `/profiles`, unknown hash and path while signed out) all land on a sensible screen. Reload while signed in restores the session from `le_refresh`; sign-out removes it; storage keys only `le_refresh`, `le_tab`; no token in URL. MK/EN switch works and persists across reload; 360 px: no horizontal overflow on login, register, profiles, gate (scrollWidth = 360). Keyboard-only: Tab order Email → Password → Sign in …; sign-in by keyboard, Add child profile, nickname, 8 avatars, age, 2 languages, Save all reachable and a profile was created with the keyboard only. **EP**
- CMS login (live, `ng serve` + proxy): wrong password message, Admin login → `/auth/me` roles, reload keeps session, sign-out 204 and clears `cms.session`, protected route redirects to sign-in, parent token on `/cms/*` and `/billing/admin/*` → 403, anonymous → 401. **EP**

## 4. Defects (ranked)
Severity uses the `code-review` scale. **Fixed** = small change in this worktree, uncommitted, regression test in `backend/tests/LittleExplorers.Identity.Tests/QaF01Tests.cs`.

**D1 High, FIXED. PIN lock and attempt limit bypass.** `PUT /api/v1/family/pin` with `currentPin` checked the PIN with no counter and ignored `PinLockedUntil`. Repro: set PIN 1234; 5 wrong `POST /family/pin/verify` → 429 locked; then `PUT /family/pin {"pin":"4321","currentPin":"1234"}` → 204 (lock bypassed and PIN replaced). 100 wrong guesses took 6 s, all 403, no lock: the whole 10 000 space falls in about 10 min. Needs a session token (the "child on a signed-in device" model in ADR-0003, or a stolen 15-min token); a success also clears the lock. Fix: `FamilyEndpoints.SetPin` honours the lock (429), counts wrong `currentPin` with the same counter, and conflicts on parallel guesses.

**D2 Medium, FIXED. Over-long `policyVersion` (>32) or email (>256) on anonymous register → 500, and for the version an account without a consent record.** Repro: register with `policyVersion` of 300 chars → 500 (Development shows the stack trace); the `family_account` row already exists (created before the consent insert); registering the same email again with a normal version (202), confirming and logging in works → confirmed account with **0 consent records** (F01-R7). Also lets anyone pre-claim an email. Fix: length checks in `AuthEndpoints.Register` before the user is created. Residual: any non-empty `policyVersion` string is accepted (not checked against a known version); decide with legal.

**D3 Medium, FIXED. Account enumeration on `POST /auth/reset-password`.** Unknown email + bad code → 400 with empty body; known email + bad code → 400 problem JSON `errors.password: ["Invalid token."]`. Checklist §1 requires enumeration safety, "tested". Fix: unknown user / undecodable code now returns the same problem body.

**D4 Medium, open. Timing oracle on register and login.** 8 samples each: register new 63 ms vs existing (confirmed or not) 1-2 ms; login known + wrong password 62 ms vs unknown email 2.5 ms, unconfirmed 1.2 ms, locked-out 1-2 ms. Identical responses, 30× different latency: brief ("rejected without revealing account existence") and checklist are met for bodies, not for timing. Suggest a dummy hash for unknown/unconfirmed users and doing the same work on register's existing branch (or queue the work).

**D5 Medium, open. Unthrottled password guessing with a session token.** `POST /family/delete` and `PUT /family/pin` with `currentPassword`: 80 wrong guesses → 80×403, `AccessFailedCount` stays 0, no lock, no rate limit (only `/auth/*`, `/pin/verify`, `/account/status` are limited). A stolen 15-min access token therefore allows offline-speed-class online guessing of the password and then account deletion. Suggest `CheckPasswordSignInAsync(lockoutOnFailure)` or the PIN counter, and the rate-limit policy on `/family/*`.

**D6 Medium, open (needs founder/legal decision). Export and purge are not complete.** (a) `GET /family/export` contains only Identity data; Learning data keyed by profile (progress, favourites, quiz events) is not exported (CHILD_PRIVACY §4: "export includes the new data"; code: `FamilyEndpoints.Export`, no exporter port in SharedKernel). (b) After the 30-day purge, `billing.entitlement` and `billing.entitlement_audit` rows for the purged `FamilyId` remain (verified live: 1 + 1 rows; audit holds staff free-text reason). No Billing eraser exists. May be intended accounting retention, but it is undocumented.

**D7 Medium, open, by code reading only (not run on a device). Profile edit (incl. age band), delete and add are not behind the parent gate in the mobile app.** `profile_screens.dart`: the edit icon, the form's delete button and the add FAB call no `showParentGate`; only Settings, Dashboard and entering child mode do. A signed-in session lands on this screen on a cold start, so a child can change the age band or delete a profile, against the brief ("Age band can be changed by the parent only") and CHILD_PRIVACY §3 ("A child cannot change age band or delete a profile"). The server does not enforce it either (ADR-0003: gate is client state). Needs a decision: gate these actions, or amend the rule.

**D8 Low, open. Production does not fail at startup without an email provider.** SECURITY_CHECKLIST §1 and ADR-0003 say startup fails; started in `Production` with no `IEmailSender`: `/health` 200, first `POST /auth/register` → 500 (no account created). Fails closed but late. `IdentityModule` registers the sender lazily (`TryAddScoped` factory throws on first resolve).

**D9 Low, FIXED. `SetPinRequest` accepted unknown members** (the `[JsonUnmappedMemberHandling(Disallow)]` attribute sat on the wrong record in `Contracts.cs`): `PUT /family/pin {"pin":"1234","x":1}` → 204.

**D10 Low, open. Password stays in the portal DOM after sign-in.** After a successful sign-in the hidden semantics inputs still hold `type=password value="Correct-Horse-Battery9"` and the email (visible in the aria snapshot as `textbox: Correct-Horse-Battery9`, and via `document.querySelectorAll('input')`). Any script on the page (the CSP limits this) or an extension can read it until navigation. Clear the controllers or remove the form after login.

**D11 Low, open.** No explicit body-size cap on anonymous auth endpoints (20 MB body parsed, then 400; Kestrel default 30 MB); `Cache-Control: no-store` missing on token responses and on the export download; unlimited confirmation emails to an unconfirmed address (only the 30/min/IP limit; `X-Forwarded-For` is trusted from loopback, so the limit is spoofable behind a same-host proxy until `ForwardedHeaders` is configured: already listed as an open hosting decision).

**D12 Low, open (UI).** On every portal reload `GET /profiles` fires before a token exists and returns 401 (console error), then `/auth/refresh` and a retry succeed (`pw4.js` trace: 401 profiles, 200 refresh, 200 profiles). MK profile card shows "5-7 · English" with the language name untranslated. MK "Создај профил" is used for "Create account" and is easily read as "create child profile". Avatar chips expose no selected state in the accessibility snapshot (not verified with a real screen reader).

**D13 Low, open (docs/tests stale).** `SCAFFOLD.md` step 4 and `mobile/test_live` say to run with `Identity__DefaultProfileLimit=2`; Billing now supplies the limit (Free = 1), so `test_live` fails with `limitReached`. The CMS media-library unit test failure (above) is unrelated to F01 but leaves the suite red.

## 5. Docs honesty check (claims vs observed)
| Claim | Observed |
|---|---|
| Brief: "Duplicate email registration is rejected without revealing account existence" | True for responses; **false for timing** (D4) |
| Brief Known gaps: web portal "not independently verified"; refresh rotation built and tested by the developer | Now independently exercised live (this report); statement is accurate, can be updated to "independent QA 2026-12-30, findings D1-D13" |
| Brief: "mobile UI has not been run on a device or emulator" | True; still **NE** here |
| Brief R6 / acceptance 6: deletion removes the family's data; export returns the family's data | Identity part true; Learning data not exported, Billing rows survive purge (D6) |
| Brief Traceability: R1-R7 rows list near-identical file/test cells (e.g. `data_rights_test.dart` under R1, R4) | Boilerplate: the table does not map a requirement to specific tests; this report's matrix does |
| ADR-0003 / SECURITY_CHECKLIST §1: "startup fails elsewhere" without a real email provider | Starts and serves, fails on first register (D8) |
| ADR-0003 text: refresh tokens "not rotated on each use" | Superseded by ADR-0010 in code; ADR-0003 not annotated. ADR-0010 header still says Proposed although merged and built; it names the table `refresh_session`, code uses `refresh_token` |
| SECURITY_CHECKLIST §1 says S2 clients wired; §9 says "clients S2 pending" | Contradiction inside the checklist; §1 is right (observed) |
| CURRENT_STATUS: "Updated 2026-12-15", `feature/f01-account-status` "uncommitted", data-rights mobile "PR open, not merged" | Stale: those are merged (PR 112 and earlier) |
| `web_portal_e2e.js` step "Macedonian + narrow viewport" | Only tests 360 px; MK was never exercised by the script (I did it separately, passes) |
| SCAFFOLD step 4 `DefaultProfileLimit=2` for the live test | No longer works (D13) |
| Brief: login/registration p95 < 1 s (target) | Observed ~60 ms single-user on local PostgreSQL; p95 under load **NE** |

## 6. What was NOT run
Real devices/emulators and TalkBack/VoiceOver (mobile UI, parent gate on mobile, avatar selected state); other browsers than headless Chromium (Safari/Firefox `navigator.locks`, bfcache, real "Duplicate tab"); human-timed 3-minute journey; reset-token and confirmation-token expiry; load/p95 and concurrency beyond 12 parallel creates and 30 parallel PIN guesses; Learning data erase on profile delete/purge against live data (F04 scope; Identity tests use fakes/SQLite); Learning/Dashboard IDOR; real email provider; HTTPS/HSTS/forwarded-headers behaviour behind a proxy; `dotnet list package --vulnerable` / `npm audit` (npm reported vulnerabilities on `npm ci`, not triaged); legal sufficiency of consent wording/method (open question in brief).

## 7. Changes in this worktree (uncommitted)
- `backend/src/LittleExplorers.Modules.Identity/Endpoints/FamilyEndpoints.cs`: `SetPin` lock + attempt counting (D1).
- `.../Endpoints/AuthEndpoints.cs`: length checks in `Register` (D2); same answer for unknown email in `ResetPassword` (D3).
- `.../Endpoints/Contracts.cs`: strict JSON on `SetPinRequest` (D9).
- `backend/tests/LittleExplorers.Identity.Tests/QaF01Tests.cs`: 5 regression tests.
Live re-check on a rebuilt API: 300-char `policyVersion` → 400; reset known/unknown email → identical body; PIN change attempts during a lock → 429. Needs a fresh `reviewer` pass before merge (CLAUDE.md merge rule).

## 8. Status after fixes (developer round, 2026-12-30, still uncommitted in this worktree)
| ID | Status | What changed / why open | Regression test |
|---|---|---|---|
| D1 | **Fixed** (QA round) | PIN change counts and honours the lock | `QaF01Tests` |
| D2 | **Fixed** (QA round) | length checks before the user is created. Residual: any non-empty `policyVersion` accepted (legal) | `QaF01Tests` |
| D3 | **Fixed** (QA round) | reset-password answers alike | `QaF01Tests` |
| D4 | **Fixed** | `IPasswordTimingEqualizer` (dummy hash verify) runs for unknown, unconfirmed and locked-out logins and for register of an existing email; bodies unchanged. Live: unknown-email login 2 ms → 55 ms. Residual: not a timing guarantee (DB/email work still differs by a few ms); the tests assert the dummy work is invoked, not wall time | `QaF01HardeningTests` (2) |
| D5 | **Fixed** | `/family/delete` and `PUT /family/pin` (password) now use `CheckPasswordSignInAsync(lockoutOnFailure)`: the 5th wrong password locks the account (429), shared with sign-in; per-account rate limit 10/min (`Identity:SensitiveRequestsPerMinute`); `UseRateLimiter` moved after authentication so it can partition by account. Side effect: a stolen token can lock the owner out of sign-in for 15 min (same as guessing at login) | `QaF01HardeningTests` (3) |
| D6 | **Needs decision** | export lacks Learning data; Billing rows survive purge | none (no behaviour change); [DP-F01-D6-D7](../../01_ARCHITECTURE/DECISION_PAPERS/DP-F01-D6-D7.md) |
| D7 | **Needs decision, confirmed** | the gate is really missing for profile add/edit/delete on mobile (code reading plus widget test of the current behaviour) | `accounts_flow_test.dart` "D7: ..." (documents current behaviour; flip when decided) |
| D8 | **Fixed** | `EmailProviderStartupCheck` hosted service: outside Development, startup throws "No email provider is configured for this environment ..."; Development unchanged. (No `EmailOptionsValidator` exists in this branch; the check resolves `IEmailSender`.) | `QaF01HardeningTests` (2) |
| D9 | **Fixed** (QA round) | strict JSON on SetPin | `QaF01Tests` |
| D10 | **Fixed** | `ClearSecretsOnLeave` clears password controllers after success, on dispose and when another route covers the screen; screens sit in an `AutofillGroup` because the web engine otherwise keeps its autofill `<form>` with the typed password in the DOM after the field is gone (found with the DOM check). Browser "save password" still works (group commits on dispose) | `accounts_flow_test.dart` (3 new); `web_portal_e2e.js` step "no password left in the DOM" passes on the rebuilt `--csp` portal |
| D11 | **Fixed** | `Cache-Control: no-store` + `Pragma: no-cache` on `/api/v1/auth|family|account|profiles` (middleware, also on 401s); 64 KB request cap as endpoint metadata on `/auth`, `/family`, `/profiles` (live: 100 KB login → 413). Residual: confirmation-email flood per address and the spoofable `X-Forwarded-For` (hosting decision) remain open | `QaF01HardeningTests` (2); cap checked as endpoint metadata (TestServer does not enforce Kestrel limits) |
| D12 | **Partly fixed** | Fixed: the 401 on reload (client refreshes first when only a refresh token is stored; e2e console now has no 401), MK "Create account" now "Создај сметка". Left: MK card shows "English" (endonym, same as the language picker; a translation choice for the founder/reviewer); avatar selected state is set in Semantics but not exposed in the aria snapshot (needs a screen reader check); the 409 on PIN verify before a PIN exists is by design | `refresh_rotation_test.dart` |
| D13 | **Fixed** | `test_live` adapts to any plan limit (Free = 1) and passed live against Postgres + Billing; SCAFFOLD step 4 corrected; stale CURRENT_STATUS, ADR-0003 (annotated, superseded by ADR-0010), SECURITY_CHECKLIST §9, ADR-0010 table name, F01 brief known-gaps line and the e2e step name updated. **CMS media upload test: a flaky test, not a regression**: specs share one browser page and the real Web Lock `ClaimTab` held a lifetime lock per tab id, so a leftover tab id in `sessionStorage` made a later spec's `SessionService` look like a duplicated tab; its async claim then called `expire()` and navigated to `sign-in` (NG04002) during the slower async upload test. Reproduced under CPU load (2 of 3 runs), 0 of 4 after the fix: a global `CLAIM_TAB` test default (`core/test-claim-tab.spec.ts`). No product code changed | `ng test cms` 116/116 |

Counts: **fixed 10** (D1-D5, D8-D11, D13), **partly fixed 1** (D12), **needs decision 2** (D6, D7). Not touched: the "Docs honesty" rows about the brief traceability table (boilerplate) and ADR-0010 header status (Proposed; approval is the founder's) stay as listed in section 5.

Verification after fixes: backend `dotnet test` with `LE_TEST_PG` 497/497 (Identity 88: 74 + 5 QA + 9 new); Flutter analyze clean, 372/372; `ng build cms` ok, `ng test cms` 116/116 (4 runs under load); `validate_ecosystem.py` PASS; `check_duplication.sh` exit 0 (3 existing clones, none in changed code); portal e2e 14/14 on a rebuilt `--csp` portal; `test_live` 1/1. Needs a fresh `reviewer` pass before merge.
