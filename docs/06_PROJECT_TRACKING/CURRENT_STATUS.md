# Current Status
Updated: 2026-12-10 · Phase: Development (F01 and F02 slices merged to `master`)

**Done (merged):**
- F01 Accounts and family: backend (PR 10), mobile screens (PR 11), live run with PostgreSQL (PR 12). Web portal screens not started.
- F02 Content library and CMS: ADR-0004 (PR 13); backend slice 1 R1/R2/R3/R5/R7/R9 (PR 14); CMS screens (PR 15); ADR-0005 (PR 16); R8 error reports backend (PR 17) and CMS inbox (PR 18).
- ADR status: ADR-0001 to ADR-0005 Accepted (0003/0004 implemented in PRs 10-15; 0005 approved by PR 16, implemented in PRs 17-18). ADR-0006 (F02-R4 rule-based checks, PR 20) is Proposed; no code yet.
- Founder decisions: F01 email+password, parent PIN, fake email sender locally, 30-day deletion grace; F02 source language Macedonian, editors via staff roles, R8 anonymous code-only reports with parent-only notes, 12-month note retention, no auto-hide.

**F03 mobile slice (branch `claude/project-thread-7xuf0c`, PR open, not merged):** first-launch picker, language change in settings and on sign-in, R3 resolution, R6 resolver and label. Flutter tests 44 executed-passed. Not done: R4/R5/R8 (need F04 content screens and search), R6 demand logging (needs a backend endpoint decision), R8 font choice, R9 web.
**Active:** nothing in progress. Next task: choose (see below).
**Remaining F02:** R4 automatic translation checks (rule-based number/unit and glossary checks need no engine; back-translation and two-engine checks wait on the engine decision); R6 media and rights register (upload/storage wait on licensing and hosting decisions); R8 follow-up: reader report button (F03/F04). The 12-month reader-note purge job is implemented on branch `claude/project-thread-8wkmoc` (PR pending review; tests written but not executed, no .NET SDK in that session).
**Other features not started:** F03, F04, F05, F06, F07; F01 web portal, data export UI, cancel-deletion UI, email confirmation deep link.
**Blocked / open decisions:** payment provider; translation engines and commercial terms; media storage/CDN and illustration licensing; hosting, managed PostgreSQL, email provider, store accounts and CI/CD (none exist; nothing deploys automatically); who the first subject and Macedonian language reviewers are.
**Known issues / not verified:** F02 slice 1 and R8 are built but not yet independently verified (qa/reviewer pass pending); F01 backend and mobile had an independent review (findings addressed in PRs 10-11). automated tests run on SQLite; PostgreSQL verified by manual smoke and live runs only (R8 report-list SQL ordering not run on Postgres). No device or emulator has run the Flutter UI. CMS infers roles by probing (a future `GET /auth/me` would replace it). Migrations are not applied at startup. Releases are not signed. Role removal stays valid until token expiry; no staff list/disable endpoint.
**Next recommended action:** F02-R4 rule-based checks, or start F04 (discovery and learning) which consumes published releases. Run in a new session (see CLAUDE.md "One task, one session").
