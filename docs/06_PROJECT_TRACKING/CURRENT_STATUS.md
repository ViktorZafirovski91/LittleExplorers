# Current Status
Updated: 2026-12-30 (Open PRs row for 87/88/99: 2026-12-31) · Phase: Development, local only (no hosting, domain, store accounts or CD; nothing deploys). Master at `5cc9380` (PR 113). Older per-thread notes: [STATUS_HISTORY.md](STATUS_HISTORY.md). Deferred items: [DEFERRED_AND_POSTPONED.md](DEFERRED_AND_POSTPONED.md). Founder decisions: [FOUNDER_DECISIONS_2026-12-23.md](FOUNDER_DECISIONS_2026-12-23.md). Source of truth for "merged" is `git log` / GitHub; PR numbers below were checked against both on 2026-12-30.

## Features (all F01-F07 briefs Approved)
- **F01 Accounts/family:** merged: backend 10, mobile 11, live run 12, data-rights screens 32, web portal on Flutter web 109, Angular portal removed 110, ADR-0010 token rotation 111, account status endpoint 112, independent QA fixes 113. Verified: `QA_REPORT_F01.md` (2026-12-30; backend 503/503 with PostgreSQL 16, Flutter 374/374, portal e2e 14/14 headless Chromium; figures are from the report, not re-run for this status). Decided 2026-12-30 and implemented (ready for verification, not yet merged): D7 A (parent gate before profile add/edit/delete), D6a A (export includes Learning data). Open: D6b (Billing rows survive the purge; waits for legal advice), D12 partly (MK language endonym); decisions in [DP-F01-D6-D7](../01_ARCHITECTURE/DECISION_PAPERS/DP-F01-D6-D7.md). File save/share on mobile export needs a package (undecided).
- **F02 Content/CMS:** merged: R1-R3/R5/R7/R9 slice (14, 15), R8 reports (17, 18, 22, 42, 72), archive/restore (30), signed releases (31), R4 rule-based checks (46, 52, 61, 67), R6 media/rights/expiry review (98, 100, 101, 103, 104), QA fixes (24, 41). Verified: re-QA, R8 QA and R6 QA reports (PostgreSQL 16 runs; R6 re-run after fixes was SQLite only). Open: R4 back-translation and two-engine checks (wait on engine decision); real art/licensing/CDN; staff list/disable ([proposal](../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/STAFF_MANAGEMENT_PROPOSAL.md), PR 69, undecided); reader-note retention length; R8 mobile button not run on a device.
- **F03 Language:** merged: language selection/resolution/fallback label (23), bilingual view and language switch (44), parent on/off setting (51). Open: R6 demand logging (backend endpoint undecided), R8 font choice, R9 web locale routes (Not started per brief); MK labels need a native reviewer ([sheet](../05_QUALITY/MK_LABEL_REVIEW/README.md)).
- **F04 Discovery/learning:** merged S1-S6: premium gate (33), browse/read (34), Learning backend (35), quizzes/favourites/progress (36), search (37), hardening (38), independent QA fixes (108). Verified: `QA_REPORT_F04.md` (backend with PostgreSQL 16, Flutter 316 before fixes; code-read only for mobile). Open: signature verification not done (stored, not verified); device performance/accessibility not run; D5 (free items unmarked) needs a product call. ADR-0007 header still Proposed.
- **F05 Parent dashboard:** merged: mobile M1 (47), `latestQuizAt` (50), report picker M2 (63), last activity counts quizzes (66). Web portal dashboard (R7 web half) merged (118): independent review approved with comments (fixes applied, not re-reviewed); 402 Flutter tests and a manual live Playwright run (20/20 steps, not in CI) passed; not run on a device or with a real screen reader. Viktor confirmed (2026-12-31): no PIN in front of the web dashboard. Not built: R4 plan/billing view (payment deferred).
- **F06 Entitlements:** merged: ADR-0009 core S1-S3 (55-57), hardening (60), QA on PostgreSQL 16 (79, `QA_REPORT_F06.md`), TRUNCATE guard (82), forwarded-headers config (80). Payment provider not chosen (ADR-0008 Proposed; payments deferred). Revoking TRUNCATE for the app DB role is a deployment task.
- **F07 Offline:** not started (brief Approved; offline decision open, paper 02). Mobile caches releases (F04 S2) and images, but no packs or sync.
- **Cross-cutting merged:** ADR-0011 cumulative age layers (90), UI redesign stages 1-3 (91, 93, 97; placeholder mascot/avatars, Nunito font bundled), web test target + demo seed (92), illustrations I2-I5 with placeholder art (98, 100, 101, 103), Android INTERNET permission (75), CI incl. PostgreSQL migrations job (26, 49).
- **Content importer tools (PRs 88, 99):** `tools/content-import/` converts cleared existing datasets into per-pack files with licence manifests and per-pack `LICENCE.txt`; no import into the app yet. 21 Python tests executed-passed (re-run before merge); tool-only, not wired to the backend.

## Merged recently (2026-12-30)
104 F02-R6 review + QA · 105 status · 106 ADR-0014 · 107 ADR-0010 design · 108 F04 QA fixes · 109 F01 web portal · 110 Angular portal removed · 111 token rotation · 112 account status · 113 F01 QA fixes.

## ADR status (file headers, checked 2026-12-30)
| ADR | Header status |
|---|---|
| 0001, 0002 | Accepted |
| 0003, 0004, 0005, 0006, 0009 | Accepted (0003/0004/0005/0006/0009 implemented) |
| 0007 F04 learning module | **Proposed** ("approval pending"; 9 open questions, [DP-C4](../01_ARCHITECTURE/DECISION_PAPERS/DP-C4-f04-design-questions.md)); S1-S6 are built regardless |
| 0008 payment provider | Proposed, undecided |
| 0010 refresh-token rotation | **Proposed**: founder decisions recorded 2026-12-30, formal approval pending; backend and clients are implemented and merged (PR 111) |
| 0011 cumulative age layers, 0012 illustrations | Accepted (0012 for I2-I4, placeholder art only) |
| 0013 hosting | Proposed (direction decided; provider, region, budget, domain not) |
| 0014 Flutter web portal | **Proposed** header, although implemented and merged (PR 109); stack chosen by founder; header not yet updated |

## Open decisions for Viktor
D6b only (billing rows after the purge; [DP-F01-D6-D7](../01_ARCHITECTURE/DECISION_PAPERS/DP-F01-D6-D7.md); needs legal advice; D6a and D7 decided 2026-12-30) · payment provider (ADR-0008; deferred) · translation engines and terms (DP-C1) · font beyond Nunito glyph check (DP-C2; unconfirmed whether still open) · release signature verification (DP-C3) · ADR-0007's 9 questions (DP-C4) · hosting provider/region/budget, domain, email provider (papers 03, 04) · offline scope (paper 02) · illustration art source/licensing/budget (paper 05, ADR-0012) · approve ADR-0010/0014 formally · Oak (D5), reviewers (safety, lawyer, native MK), staff-management proposal answers, store accounts and CI/CD.

## Open PRs (GitHub, 2026-12-30; 87/88/99 row re-checked 2026-12-31; other threads, not mine)
87 (old draft content plan: to be closed/superseded by branch `docs/content-plan-v2`, plan v2 + ADR-0015 Proposed, no PR yet). **PRs 88 and 99 are merged** (checked 2026-12-31): `git log master` shows one squash commit `fc1bbaf` "tools: content importer ... (#88)"; its body lists the per-pack LICENCE.txt commit "(#99)", i.e. 99 was merged into 88's branch before 88 was squash-merged (no separate #99 commit on master). Closed unmerged: 83, 89 (superseded). This docs branch (`docs/status-refresh`) has no PR yet.

## Known issues / not verified
- No real device, emulator or TalkBack/VoiceOver run of the Flutter UI (widget tests and headless Chromium only); [device test plan](../05_QUALITY/MOBILE_DEVICE_TEST_PLAN.md) not executed. Release builds need an https API address (hosting).
- Browser e2e covers headless Chromium only; Safari/Firefox untested (QA_REPORT_F01).
- Default CI tests use SQLite; PostgreSQL runs happen in the CI migrations job and in QA runs with `LE_TEST_PG`. Learning backend tests use SQLite even with `LE_TEST_PG` (QA_REPORT_F04); its PostgreSQL behaviour was checked by live runs only.
- F04 QA: D6 Dev-only fix built and tests only; account-deletion purge (30 d) and 13-month event retention jobs not exercised; premium cache survives lapsed entitlement until revalidation.
- F02 re-QA L2/L3 (checker false positives/negatives) documented limitations. Demo content has no native MK review.
- Test counts above are as reported in QA reports at the time; not re-run for this refresh.

## Next recommended actions
1. Viktor: get legal advice for D6b, formally approve ADR-0010/0014 (and ADR-0007 after DP-C4), then update headers.
2. Review and merge the D6a/D7 change (branch `feature/f01-d6-d7`); then implement D6b once legal advice is in.
3. Run the device test plan on a real Android (needs https tunnel guide); native MK label review.
4. Review content plan v2 (`CONTENT_ACQUISITION_PLAN.md`, ADR-0015 Proposed); PR 87 is superseded; D7 safety reviewer needed first.
5. Hosting/email/domain decisions unblock deployment and F01 production.
