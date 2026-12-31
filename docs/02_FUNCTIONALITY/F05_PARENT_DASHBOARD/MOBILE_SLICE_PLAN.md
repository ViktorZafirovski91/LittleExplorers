# F05 mobile slice M1 — plan
Brief: `FEATURE_MASTER_BRIEF.md` (Approved). Architecture: ADR-0003 (identity), ADR-0007 (learning API). No new ADR: the slice adds no backend, dependency or data.

## Scope (in)
Parent dashboard screen in the mobile parent area, opened from the profiles screen **behind the parent gate** (R7, AC6). Reads only existing APIs: `GET /learning/profiles/{id}/progress` and `/favorites`, profiles from the session, titles from the cached release.
- **R1** One card per child profile: questions explored, quizzes completed, categories explored (derived on device from the release), last activity date. Period selector 7 / 30 days / all. Empty state per child.
- **R2** Recent favourites (titles, learning language; locked premium shows title only) and recently completed quizzes with "x of y".
- **R3** Per-child buttons to the existing profile edit and language settings (F01-R3, F03-R2); no new settings logic.
- **R6** Entry points to the existing export screen and account deletion (reuse Settings actions), reachable in <= 3 taps from the profiles screen.
- Period choice is the only dashboard preference; kept in memory (no stored child data).

## Out / blocked (not built, not decided here)
- **R4 plan, renewal, billing channel**: needs F06 and the payment-provider decision (Viktor). Shown as a clearly marked "not available yet" row only if a placeholder is already needed; otherwise omitted.
- **R5 report an error from the dashboard**: the reader report button exists on the question screen (F02-R8); built as slice M2 (approved design `R5_REPORT_PICKER_PROPOSAL.md`): a "Report a problem with a question" button per child card opens a picker of the questions that child opened.
- **Web portal** (R7 web half): built after ADR-0014 (Flutter web) fixed the stack. The same `DashboardScreen`, controller and report picker run on the portal with `portal: true`: it is the landing screen once the account has a child profile (no profiles: the profiles screen, which invites to add one); route `/#/dashboard`. No gate in front of the screen itself (the portal has no child mode), but profile edit, Settings, export and account deletion ask for the parent PIN as on the phone (D7). Titles and categories come from the **public catalog only**, held in memory (`MemoryReleaseCache` on web; premium text is never loaded in the page, so no lock icons); nothing is written to localStorage/sessionStorage. Not covered: charts, plan/billing view (R4).

## Known data limits (recorded, not worked around)
- Progress has no per-quiz timestamp and `categoryId` is null: the period filter applies to question activity (`lastOpenedAt`); quiz counts in a period use `quiz.latestQuizAt` from the Learning API (questions whose newest quiz is in the period; falls back to `lastOpenedAt` for an older server); categories come from the release. Per-attempt counts would need a new aggregate and are not built.
- Loads one request pair per child; no server-side aggregate yet (< 2 s target to be measured on a device).

## Work packages
1. `DashboardController` + pure `buildDashboard(progress, favourites, library, period, now)` (testable, no I/O).
2. `DashboardScreen` + entry on the profiles screen (gate) + EN/MK strings in the ARB files.
3. Tests: pure aggregation (seeded dataset, period boundaries, empty), widget flow (gate required, one family only, empty state, entry points). Negative: no data of other profiles requested.
4. Docs: brief traceability, CODE_MAP, CURRENT_STATUS.

## Acceptance (from the brief): AC1 own family only, AC2 numbers match seeded progress, AC5 export/delete <= 3 taps, AC6 gate. AC3/AC4 not in this slice.
