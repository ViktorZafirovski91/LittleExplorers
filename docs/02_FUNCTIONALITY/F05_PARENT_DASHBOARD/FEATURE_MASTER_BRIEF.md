# Feature Master Brief — F05 Parent Dashboard
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F05 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: business plan §5/§6, pricing §7, KPI spec §4, legal checklist §3. Context: `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`.

## Purpose and value
Parents buy and trust the product. The dashboard shows what their children explore and gives control over profiles, languages, plan and data, building confidence without surveillance of children.

## Scope / out of scope
**In:** per-child learning summary, language settings, profile management entry, subscription status view, content error reporting, privacy controls (export/delete) entry points; web portal and mobile parent area.
**Out (MVP):** weekly email digest and family summary email (v1), teacher/class reports, time-limit enforcement (consider later), comparison between children.

## Actors and permissions
Parent only, behind login and (on mobile) the parent gate. Children never see it.

## Main user journeys
1. Parent opens the dashboard → sees each child: questions explored, quizzes completed, categories, last activity date.
2. Parent changes a child's languages or age band (F01/F03) from the dashboard.
3. Parent checks plan, renewal date and billing channel (F06) and is sent to the right place to manage it.
4. Parent reports an error in a question they saw.
5. Parent requests data export or deletion.

## Functional requirements (all Approved)
- **F05-R1** Dashboard lists the family's child profiles with: questions explored, quizzes completed, categories explored, last activity date, for a selectable period (e.g. last 7/30 days).
- **F05-R2** Shows recent favourites and recently completed quizzes with results (question titles in the learning language).
- **F05-R3** Parent can open language settings per child (F03-R2) and profile management (F01-R3/R6).
- **F05-R4** Shows current plan, renewal/expiry date and billing channel (read from F06); links to the correct management route (web portal, App Store, Google Play).
- **F05-R5** "Report an error" for any question the child has seen (creates an F02-R8 report).
- **F05-R6** Entry points for data export and account/profile deletion (F01-R6).
- **F05-R7** Available in the web portal and the mobile app's parent area; parent gate required on mobile.

## Business rules and edge cases
Shows only the parent's own family. Metrics count meaningful learning activity, not app launches or screen time. Empty states are clear (no activity yet). Deleted profiles disappear from the dashboard.

## Dependencies and data ownership
Reads from F04 (progress), F01, F03, F06; writes only via those features. Owns no primary data except dashboard preferences (period).

## Security, privacy, performance
Server-side authorisation by family ownership; no exposure of other families; responses contain no more child data than needed. Dashboard loads in < 2 s for a family of 4 profiles with 90 days of data (target). Privacy and retention follow the legal checklist.

## Acceptance criteria
1. A parent sees a summary for each of their children and no data from another family (negative test).
2. Numbers match the underlying progress events for a seeded test dataset.
3. Plan, renewal date and channel match the entitlement record (F06) for each channel type.
4. A reported error creates a content report visible in the CMS.
5. Export and deletion requests are reachable in ≤ 3 taps/clicks and work end to end.
6. On mobile, opening the dashboard requires the parent gate.

## Related briefs
F01 · F03 · F04 · F06 · F02 (error reports).

## Open questions
- Which metrics help parents most (to be validated in the beta, not assumed)?
- Is time-limit control wanted in the MVP, given the "not a screen-time product" principle?
- Is the parent portal on Angular or Flutter Web (open decision, ADR-0001)?

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F05-R1 | In progress (mobile M1 implemented, tests not yet executed) | `mobile/lib/features/dashboard/` (`buildDashboard`, `DashboardController`, `DashboardScreen`); `QuestionProgress.lastOpenedAt` | `mobile/test/features/dashboard/` (written, not executed: no Flutter SDK in the authoring environment) |
| F05-R2 | In progress (mobile M1 implemented, tests not yet executed) | `mobile/lib/features/dashboard/``dashboard_builder.dart`, `dashboard_screen.dart` | `mobile/test/features/dashboard/` (written, not executed: no Flutter SDK in the authoring environment) |
| F05-R3 | In progress (mobile M1 implemented, tests not yet executed) | `mobile/lib/features/dashboard/``dashboard_screen.dart` (reuses `ProfileFormScreen`, `showLanguageDialog`) | `mobile/test/features/dashboard/` (written, not executed: no Flutter SDK in the authoring environment) |
| F05-R4 | Not started (blocked: needs F06 and the payment-provider decision) | – | – |
| F05-R5 | Approved design (Viktor, 2026-12-15): `R5_REPORT_PICKER_PROPOSAL.md`; built as slice M2 | `mobile/lib/features/dashboard/report_picker_builder.dart`, `report_picker_screen.dart`, button in `dashboard_screen.dart`; reuses `reportProblem` and `ReportRepository` (F02-R8) | `mobile/test/features/dashboard/report_picker_builder_test.dart`, `report_picker_flow_test.dart` |
| F05-R6 | In progress (mobile M1 implemented, tests not yet executed) | `mobile/lib/features/dashboard/``dashboard_screen.dart` (reuses `ExportScreen`, `SettingsScreen` deletion) | `mobile/test/features/dashboard/` (written, not executed: no Flutter SDK in the authoring environment) |
| F05-R7 | Built and merged (PR 118; no PIN on the web dashboard, confirmed by Viktor 2026-12-31), awaiting QA on a device: mobile (entry behind `showParentGate`) and web portal (dashboard is the landing screen for accounts with a child, `/#/dashboard`; ADR-0014 notes) | `mobile/lib/features/accounts/profile_screens.dart`, `mobile/lib/features/dashboard/dashboard_screen.dart` (`portal` flag), `mobile/lib/main.dart`, `mobile/lib/portal/portal_routes.dart` | `mobile/test/features/dashboard/`, `mobile/test/portal/portal_dashboard_test.dart` (executed, passed); manual live Playwright run `scripts/web_portal_e2e.js` against the real API (2026-12-31; not in CI); decision to confirm: on the portal the dashboard has no PIN, anyone at a signed-in browser sees the children's names and activity (ADR-0014 notes); not tested with a real screen reader or on Safari/Firefox |
