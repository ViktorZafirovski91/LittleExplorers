# Feature Master Brief — F01 Parent Accounts and Child Profiles
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F01 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: business plan §6, pricing §2, legal checklist §3 (see `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`).

## Purpose and value
The parent/guardian owns the account and all purchases; children use profiles under it. Gives parents control and trust, and gives the app per-child language, progress and favourites (F03, F04).

## Scope / out of scope
**In:** parent registration, login, logout, password reset; family account; child profiles (display name or pseudonym, age band, avatar, app language, learning language); parent gate for settings and purchases; export and deletion of family data.
**Out (MVP):** child credentials or login, child-to-child messaging or public profiles, school/teacher accounts, social features.

## Actors and permissions
Parent (full control of family data) · Child (acts only within an active profile, no settings/purchases) · Support/admin (limited, audited access; defined in F02/CMS).

## Main user journeys
1. Parent registers and verifies email → creates first child profile (age band, language) → child starts a first discovery.
2. Parent adds/edits/removes profiles within plan limits (Free: 1, Family: up to 4 — limits come from F06, not duplicated here).
3. Parent requests data export or deletion.

## Functional requirements (all Approved)
- **F01-R1** Parent can register with email + password and must verify the email.
- **F01-R2** Parent can sign in, sign out, and reset a forgotten password.
- **F01-R3** A family account holds 1..n child profiles, capped by the active entitlement (F06).
- **F01-R4** A child profile stores only: pseudonym/display name, avatar, age band (5–7, 8–10, 11–12), app language, learning language. No real name, date of birth, photo, location or contacts.
- **F01-R5** Switching between child profiles does not require a password; leaving child mode for settings/purchases requires the parent gate.
- **F01-R6** Parent can delete a profile or the whole family account, and request an export of its data.
- **F01-R7** Consent records (what was agreed, when, which policy version) are stored per family account.

## Business rules and edge cases
Age band can be changed by the parent only. Deleting the last profile keeps the account. Duplicate email registration is rejected without revealing account existence. A deleted account's data is removed or anonymised per the retention rule (open question).

## Dependencies and data ownership
Depends on F06 (profile limits). Used by F03 (languages), F04 (progress/favourites), F05 (dashboard). Owner of `family_account`, `child_profile` (see `../../01_ARCHITECTURE/SYSTEM_ARCHITECTURE.md`).

## Security, privacy, performance
Server-side authorisation on every profile/family resource (a parent can only touch their own family). Passwords hashed with a standard slow hash (ASP.NET Identity default or stronger); login rate limiting; secure session/token handling; no children's data in logs/analytics beyond pseudonymous IDs. Parental consent and data-subject requests per legal checklist §3. Registration and login p95 < 1 s (target).

## Acceptance criteria
1. A new parent can register, verify email, sign in, and create a child profile in under 3 minutes on mobile and web.
2. A parent cannot read or change another family's profiles (negative test passes).
3. A profile cannot be created with a real-name/date-of-birth/photo/location field (rejected by API and absent from UI).
4. Exceeding the plan's profile limit is refused with a clear message.
5. Leaving child mode for settings or purchase requires the parent gate in the mobile app. Profile add, edit (incl. age band; profiles screen and dashboard) and delete also need it when a PIN is set (D7, decided 2026-12-30; done, client-side).
6. Account deletion removes the family's profiles and personal data; export returns the family's data in a readable file. *Status:* export covers account, profiles, consents and per-profile Learning data (D6a done); **partially done** because billing rows survive the purge (D6b open, pending legal advice).
7. Repeated failed logins are throttled.

## Related briefs
F03 Language selection · F05 Parent dashboard · F06 Subscriptions · `../../05_QUALITY/` (checklists, later).

## Decisions (founder, 2026-12-09)
- Sign-in: email + password only in the MVP (no Apple/Google).
- Parent gate: parent PIN.
- Email: sent through an interface; local fake sender in development; provider and sender domain still to choose.
- Retention: 30-day grace period after a deletion request, then hard delete. Design: `../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0003-f01-identity-and-family-model.md`.

## Known gaps after mobile UI (2026-12-09)
- Email confirmation on mobile asks the parent to paste the account ID and code from the email; replace with a deep link / returned token before release.
- Web portal UI for F01 (R1-R5, R7): **built as Flutter web in `mobile/` (ADR-0014); independent QA 2026-12-30 (headless Chromium, real API): `QA_REPORT_F01.md`, defects D1-D13, status table at its end** (2026-12-30). Executed by the developer: widget tests at 360/768/1280 px, a Chromium run of the real build against the real API (register, email link, confirm, sign-in, profile, PIN, export download, deletion and cancel, reload, reset link). Not done: other browsers, screen-reader testing, hosting/domain, bundle budget, ADR-0010 refresh-token rotation (**launch prerequisite**; backend S1 and the web/mobile/CMS client S2 are built and tested by the developer, including a live Chromium run, not independently verified), Angular `portal` removal (separate PR), child learning on web.
- Data export (copy as text) and cancel-deletion now have mobile UI (see R6). `GET /api/v1/account/status` lets Settings offer Cancel only while a deletion is pending (shows the scheduled date; hidden if the call fails). Gap: no mobile file save/share (needs a package decision).
- The unused Angular `portal` placeholder was removed (ADR-0014); the web portal is Flutter web only.

## Open questions
- Verifiable parental consent method per market (North Macedonia, EU, US) — needs legal advice.
- Email provider and sender domain (before production).

## Traceability
Status: Not started / In progress / Done. F01 backend and mobile had an independent review (findings addressed, PRs 10-11); mobile UI has not been run on a device or emulator. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F01-R1 | In progress (backend + mobile UI done; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: AuthEndpoints.cs (register, confirm-email) ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, `refresh_lock*.dart`, `mobile/lib/main.dart` (tab claim), Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/` (incl. `tab_startup_test.dart`), `EmailLinkTests.cs`, `RefreshRotationTests.cs` |
| F01-R2 | In progress (backend + mobile UI done; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: AuthEndpoints.cs (login, refresh, logout, forgot/reset), Services/RefreshTokens.cs (stored single-use refresh tokens, ADR-0010 S1) ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs`, `RefreshRotationTests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
| F01-R3 | In progress (backend + mobile UI done; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: ProfileEndpoints.cs, IProfileLimitProvider (default limit; F06 pending) ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
| F01-R4 | In progress (backend + mobile UI done; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: ProfileEndpoints.cs, Contracts.cs (strict JSON) ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
| F01-R5 | In progress (backend + mobile UI done; profile add/edit/delete gated on the client since D7, 2026-12-30; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: FamilyEndpoints.cs (PIN set/verify); `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
| F01-R6 | In progress (backend done; export includes Learning data per profile since D6a, 2026-12-30; **open:** Billing rows survive the purge (D6b, legal advice); mobile: delete-account request, data export screen (readable text, copy to clipboard) and cancel-deletion action done, shown only while pending via `GET /api/v1/account/status`; **open:** mobile file save/share); web download button built, not independently verified | `backend/src/LittleExplorers.Modules.Identity/`: FamilyEndpoints.cs (export, delete, `/account/status`), AccountPurger.cs ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/core/file_download*.dart` (browser download) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
| F01-R7 | In progress (backend + mobile UI done; web portal built, not independently verified) | `backend/src/LittleExplorers.Modules.Identity/`: AuthEndpoints.cs, ConsentRecord ; `mobile/lib/features/accounts/` (export_screen.dart, settings_screen.dart) ; `mobile/lib/portal/`, `mobile/lib/core/web_token_store.dart`, Identity `Email/EmailSender.cs` (links) | `backend/tests/LittleExplorers.Identity.Tests/F01Tests.cs` ; `mobile/test/features/` (data_rights_test.dart) ; `mobile/test/portal/`, `EmailLinkTests.cs` |
