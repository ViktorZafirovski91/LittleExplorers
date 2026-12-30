# Feature Master Brief — F04 Discovery, Explanations, Quizzes, Favourites and Progress
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F04 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: business plan §5–6, validation §7–8, KPI spec §2/§4. Project context: `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`.

## Purpose and value
The child-facing core loop: find a question, understand it at the right level, check understanding, follow curiosity to related questions. Value is useful learning and repeat use, not screen time.

## Scope / out of scope
**In:** category browsing (8 categories), daily question, typed search, question detail with three explanation levels, illustrations, related questions, basic quizzes, favourites, basic per-child progress, privacy-safe usage events.
**Out (MVP):** AI assistant, voice search, audio narration and rich activities (v1), social/sharing features, rewards that pressure usage (streak shaming, countdowns).

## Actors and permissions
Child (active profile, read/answer/favourite) · Parent (sees results in F05). Access to premium questions depends on the entitlement (F06).

## Main user journeys
1. Child opens the app → sees categories and the daily question → opens a question.
2. Reads the explanation at their default level (from age band), can switch level → takes the quiz → sees feedback.
3. Taps a related question to continue; marks favourites.
4. Searches by typing a word and opens a result.

## Functional requirements (all Approved)
- **F04-R1** Home shows the 8 categories, a daily question and the child's favourites.
- **F04-R2** Question view shows title, short answer and the explanation **layers** up to the profile's age band, simplest first (5–7: layer 1; 8–10: layers 1+2; 11–12: layers 1–3); each layer adds to the ones below. Higher layers are revealed one at a time on request ("Want to know even more?"); layers can be folded. Labelled by step name, not age. See [ADR-0011](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0011-cumulative-age-layers.md).
- **F04-R3** Content shown is the profile's learning language, with fallback per F03-R6; only approved translations appear (F02-R3).
- **F04-R4** Each question links to related questions (same category/tags); related list is capped and never empty if related content exists.
- **F04-R5** Quiz after a question: items from F02-R9, filtered to items whose `layer` is at most the profile band's layer (ADR-0011); immediate feedback with a short explanation; result recorded.
- **F04-R6** Favourites: add/remove per profile; list view.
- **F04-R7** Progress per profile: questions opened (meaningfully viewed), quizzes completed, categories explored. "Meaningfully viewed" threshold is defined in the open questions.
- **F04-R8** Typed search over titles/short answers in the learning language (Cyrillic/Latin handling per F03-R8).
- **F04-R9** Free-tier items are marked; locked items show a parent-facing prompt (no purchase action in child mode; purchases need the parent gate, F06).
- **F04-R10** Events (`question_opened`, `related_question_opened`, `quiz_started`, `quiz_completed`, `favorite_added`) are recorded with pseudonymous IDs only; no free text, names or location.

## Business rules and edge cases
A question with no quiz simply skips the quiz step. Progress is per profile and per question id (language-independent, F03). A quiz can be retaken; best and latest results are kept. Archived questions disappear from lists but keep historical progress.

## Dependencies and data ownership
Consumes F02 (content, quizzes), F03 (locale), F01 (profile), F06 (access). Owns `progress_event`, `favorite`, quiz attempts.

## Security, privacy, performance
Server enforces entitlement on content delivery (not only in the UI). Analytics aggregated and pseudonymous (KPI spec §8). Question screen interactive < 2 s on a mid-range Android (target); list screens paginate.

## Acceptance criteria
1. A 6-year-old profile sees the short answer and layer 1 only; "Want to know even more?" reveals layer 2, then 3. An 8–10 profile sees layers 1+2 and can reveal 3; an 11–12 profile sees all three. A 5–7 profile's quiz has no item above layer 1 (ADR-0011).
2. Opening a question in a language without an approved translation shows the fallback with the label (F03), never raw machine text.
3. Completing a quiz records a result visible in the child's progress and, later, in F05.
4. A favourite survives app restart and language change.
5. A free-tier profile cannot retrieve a premium question's full content via the API (negative test).
6. No event payload contains a name, free text or location (payload schema test).
7. Searching for a word returns relevant questions and handles Cyrillic and Latin input.

## Related briefs
F01 · F02 · F03 · F05 Dashboard · F06 Subscriptions · F07 Offline.

## S6 verification
Acceptance review, fixes and the list of items that could not be closed: ADR-0007 "Slice S6 hardening notes".

## Open questions
- What counts as "meaningfully viewed" (time on screen, scroll, quiz attempted)?
- Which free questions per category, and daily limits (set with F06 pricing tests)?
- Quiz types for MVP (multiple-choice and true/false only?) and pass/feedback rules.
- Related-question logic: tags only, or manual curation?
- Non-pressuring reward design (badges?) — whether to include in MVP.

Acceptance 5 (free tier cannot retrieve premium full content): server side covered by `PremiumGateTests` (anonymous 401, free and staff 403, catalog without premium text); the mobile client now uses the catalog and `/full` (ADR-0007 S2).

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F04-R1 | Done in S2 and S4 (categories with counts, daily question = free question with text, lowest hash of local date and id, favourites and progress buttons; mobile tests executed-passed). Search is F04-R8 (S5) | `mobile/lib/features/learning/`: learning_screens.dart, library.dart (`dailyQuestion`), favorites_screen.dart, progress_screen.dart | `mobile/test/features/learning/`learning_flow_test.dart, activity_flow_test.dart, activity_test.dart, learning_api_test.dart |
| F04-R2 | Done in S2 (title, short answer, three levels, default from age band, level kept per view in memory; quiz is S3) | `mobile/lib/features/learning/`: question_screen.dart, library.dart | `mobile/test/features/learning/`learning_flow_test.dart, library_test.dart |
| F04-R3 | Done in S2 (learning language via F03 resolver, fallback via `chooseContentLanguage`, label shown; only releases are read, so only approved text) | `mobile/lib/features/learning/`: library.dart, learning_controller.dart | `mobile/test/features/learning/`library_test.dart, learning_flow_test.dart |
| F04-R4 | Done in S2 (tags, then category, cap 5, stable by id; manual curation later) | `mobile/lib/features/learning/`: library.dart | `mobile/test/features/learning/`library_test.dart |
| F04-R5 | Done in S3 (backend) and S4 (mobile): multiple choice and true/false, one item at a time, instant device-side feedback (right answer shown, no pass/fail, no per-item explanation text: the release has none), "x of y", retakes send a new `quiz_completed`; mobile tests executed-passed; backend tests written, not executed locally, CI is the verification | `backend/src/LittleExplorers.Modules.Learning/` (Domain, Data/Migrations, Services/ProgressRecorder.cs, Endpoints); contract: `LEARNING_API.md`; `mobile/lib/features/learning/`: quiz_screen.dart, models.dart (`QuizItem`) | `backend/tests/LittleExplorers.Learning.Tests/LearningTests.cs`; `mobile/test/features/learning/`activity_flow_test.dart, activity_test.dart, learning_api_test.dart |
| F04-R6 | Done in S3 (backend) and S4 (mobile): heart on the question view, list screen, per-profile on the server by question id; needs a connection (no offline queue for favourites); the heart is undone on failure, 500-limit message; mobile tests executed-passed; backend tests written, not executed locally, CI is the verification | `backend/src/LittleExplorers.Modules.Learning/` (Domain, Data/Migrations, Services/ProgressRecorder.cs, Endpoints); contract: `LEARNING_API.md`; `mobile/lib/features/learning/`: favorites_screen.dart, activity_controller.dart, question_screen.dart | `backend/tests/LittleExplorers.Learning.Tests/LearningTests.cs`; `mobile/test/features/learning/`activity_flow_test.dart, activity_test.dart, learning_api_test.dart |
| F04-R7 | Done in S3 (backend) and S4 (mobile): child-facing progress screen (questions explored, quizzes finished, categories explored derived on the device from the release, per-category bars, quiz best/last); no rewards or streaks. Assumption (ADR-0007 open question 1, recommended answer): meaningfully viewed = 15 s foreground, or scrolled to the end (a text that never scrolls relies on the 15 s), or quiz started; mobile tests executed-passed; backend tests written, not executed locally, CI is the verification | `backend/src/LittleExplorers.Modules.Learning/` (Domain, Data/Migrations, Services/ProgressRecorder.cs, Endpoints); contract: `LEARNING_API.md`; `mobile/lib/features/learning/`: progress_screen.dart, question_screen.dart, activity_controller.dart | `backend/tests/LittleExplorers.Learning.Tests/LearningTests.cs`; `mobile/test/features/learning/`activity_flow_test.dart, activity_test.dart, learning_api_test.dart |
| F04-R8 | Done in S5 (mobile): on-device index over the pinned release, word-prefix match, all typed words must match, ranked title start > title words > short answer > tags, Cyrillic and Latin folded together (F03-R8), locked premium questions appear by title with the lock and match on title only, the typed text is never sent, stored or logged (not an event; keyboard learning and suggestions off); mobile tests executed-passed. Not done: web portal port | `mobile/lib/features/learning/`: search_fold.dart, search_index.dart, search_screen.dart, learning_screens.dart (entry button) | `mobile/test/features/learning/`search_fold_test.dart, search_test.dart |
| F04-R9 | In progress (server side in S1; mobile in S2: catalog or entitled `/full`, locked items show title only with a placeholder parent prompt and no purchase action, premium text never cached after sign-out; public catalog shows locked questions by title; full release needs login and entitlement via `IEntitlementReader`, implemented by F06 Billing `EntitlementService` (the stub remains only in a host without a database); corrected 2026-12-30. QA 2026-12-30: gate executed-passed against the real Billing reader on PostgreSQL (anonymous 401, free 403, entitled 200, revoked 403), a free family can no longer favourite a locked question (403); backend and mobile tests executed-passed in the QA run; not independently verified on a device; see `QA_REPORT_F04.md`) | `backend/src/LittleExplorers.Modules.Content/`: Services/ReleaseCatalog.cs, Services/ReleasePublisher.cs, Endpoints/PublicEndpoints.cs, Data/Migrations/*AddReleaseCatalog*; `LittleExplorers.SharedKernel/Entitlements.cs` | `backend/tests/LittleExplorers.Content.Tests/PremiumGateTests.cs`; `mobile/test/features/learning/`content_repository_test.dart, learning_flow_test.dart |
| F04-R10 | Done in S3 (backend) and S4 (mobile): events carry ids, type, language, time and counts only; client id generated once and reused on every retry; persisted queue (file), batches of at most 50, 400/404 dropped, 401/429/5xx/network retried on the next event, app resume or progress screen (no background timer); mobile tests executed-passed; backend tests written, not executed locally, CI is the verification. S6: unsent events of a deleted profile or account are purged from the device (`ActivityController.discardPending`); a failing event store no longer raises an uncaught error | `backend/src/LittleExplorers.Modules.Learning/` (Domain, Data/Migrations, Services/ProgressRecorder.cs, Endpoints); contract: `LEARNING_API.md`; `LittleExplorers.SharedKernel/Profiles.cs`; `mobile/lib/features/learning/`: activity_controller.dart, activity_repository.dart, activity_models.dart | `LearningTests.cs`, `SchemaTests.cs`; `mobile/test/features/learning/`activity_flow_test.dart, activity_test.dart, learning_api_test.dart, hardening_test.dart |
