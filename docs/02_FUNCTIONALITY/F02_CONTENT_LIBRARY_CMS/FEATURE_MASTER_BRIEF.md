# Feature Master Brief — F02 Content Library and Admin CMS
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F02 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: business plan §7, validation §5, legal checklist §8; decision `../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0002-free-translation-with-founder-review.md`.

## Purpose and value
The product's core asset: a trusted, source-backed, age-adapted question library. The CMS makes authoring, review, translation and publishing repeatable for a one-person team without lowering accuracy.

## Scope / out of scope
**In:** categories; questions with short answer + three cumulative explanation layers (ages 5–7, 8–10, 11–12; each adds to the previous, ADR-0011); per-language translations; source references; learning objective; quiz items; media with rights information; review/publish workflow; reader error reports; versioned content releases consumed by apps.
**Out (MVP):** AI chat, user-generated content, marketplace/partner content, audio production tooling (v1).

## Actors and permissions
Author (draft) · Reviewer (check accuracy/language) · Publisher (release) · Founder/admin (all). One person may hold several roles, but the author of a text must not be the only approver of it when another reviewer exists (**independent review** principle).

## Main user journeys
Author creates a question (source language, 3 levels, sources, quiz) → machine draft translation → automatic checks → founder review → approved → included in a content release → apps download it. A parent reports an error → editor corrects → new release.

## Functional requirements (all Approved)
- **F02-R1** 8 categories (see plan §7 for target counts); a question belongs to exactly one category.
- **F02-R2** A question is language-neutral (id, category, tags, age bands, free-tier flag) with per-locale translations (title, short answer, three cumulative layers, quiz text with a layer per item).
- **F02-R3** Translation status: `machine_draft → founder_checked → approved`; **only `approved` is delivered to children**; method and engine are recorded (original / machine / machine+edited).
- **F02-R4** Automatic checks flag a translation for closer review: back-translation drift, disagreement between two engines, glossary mismatch, number/unit mismatch.
- **F02-R5** Every question stores ≥ 1 source reference with date checked, learning objective, author, reviewer, revision history.
- **F02-R6** Every media asset stores author, licence, territory, duration/expiry and agreement reference (rights register); publishing is blocked if rights data is missing.
- **F02-R7** Publishing creates an immutable, versioned content release per language; apps fetch releases and cache them (F07).
- **F02-R8** Readers can report an error on a question; reports are triaged in the CMS with resolution history.
- **F02-R9** Quizzes: basic multiple-choice/true-false items tied to a question (F04 consumes them).

## Business rules and edge cases
A correction creates a new revision and a new release; previously downloaded content is replaced on next sync. Unapproved languages fall back per F03. Deleting a question that has progress records archives it instead of removing it.

## Dependencies and data ownership
Owns `category`, `question`, `question_translation`, `quiz`, `source_reference`, `media_asset`, `content_report`. Consumed by F03, F04, F07. Auth/roles via F01 account system (editors are separate role).

## Security, privacy, performance
Role-based access in CMS; audit log for publish/approval actions; no personal data of children in content tables; signed content releases. Release build p95 < 60 s for the MVP library (target).

## Acceptance criteria
1. An editor can create a question with three layers, sources and a quiz item, and save as draft.
2. A translation cannot reach `approved` without passing through `founder_checked`; unapproved text is never in a published release (test with a fixture).
3. A flagged translation (e.g., mismatched numbers) is visibly marked in the review queue.
4. Publishing is refused for a question whose media lacks licence/rights data.
5. A published release is retrievable by language and version; an older release remains available.
6. A reported error appears in the CMS and can be resolved with a recorded note, producing a new revision.
7. Author and reviewer identities and dates appear in the revision history.

## Related briefs
F03 Language selection · F04 Discovery & learning · F07 Offline · ADR-0002.

## Decisions (founder, 2026-12-09)
- Slice 1 = F02-R1, R2, R3, R5, R7, R9 (backend first, then CMS screens). R4, R6, R8 follow in later slices.
- Editors sign in with the same account system plus staff roles (Author, Reviewer, Publisher, Admin).
- Source language: Macedonian; English is machine-translated and reviewed.
- Design: `../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md`.

## Open questions
- Translation engines: confirm commercial terms of the chosen free tier and an open-source second engine.
- Content pack format and size limits for offline.
- Who are the first subject reviewer and Macedonian language reviewer (even if founder)?
- Illustration approach and licensing source.
- Hosting/storage for media; CDN choice.

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F02-R1 | In progress (backend and CMS screens built; independently verified, re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Domain/Entities.cs (Category), CmsEndpoints.cs ; CMS: `web/projects/cms/src/app/`: pages/categories.component.ts | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R2 | In progress (backend and CMS screens built; independently verified, re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Entities.cs (Question, QuestionTranslation) ; CMS: `web/projects/cms/src/app/`: pages/question-editor.component.ts | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R3 | In progress (backend and CMS screens built; independently verified, re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Services/Workflow.cs (incl. ArchiveAsync/RestoreAsync) ; CMS: `web/projects/cms/src/app/`: pages/translation-panel.component.ts, pages/review-queue.component.ts | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R4 | In progress (slice 1, ADR-0006: rule-based number/unit, glossary, structure and source-changed checks; built, backend; re-QA 2026-12-11: executed-passed incl. real PostgreSQL, gaps G1/G2 fixed, see QA_REPORT_F02_REQA.md. Back-translation drift and engine disagreement not started; backend tests executed-passed in re-QA) | `backend/src/LittleExplorers.Modules.Content/`: Services/TranslationChecker.cs (pure checker), Services/TranslationChecks.cs (report, summaries, acknowledgement), Services/Workflow.cs (409 `checks_unacknowledged` gate on check/approve, `SourceRevisionSeen`), Endpoints/CmsEndpoints.cs (`GET /cms/questions/{id}/translations/{locale}/checks`, `POST .../checks/acknowledge`, `GET/POST /cms/glossary`, `PUT /cms/glossary/{id}`, `POST /cms/glossary/{id}/deactivate`; `checks` on `GET /cms/questions` summaries), Domain/Entities.cs (GlossaryTerm, TranslationCheckAck), Data/Migrations/*AddTranslationChecks*, *AddTranslationCheckAckUniqueIndex* (unique ack per translation, revision, fingerprint) | `backend/tests/LittleExplorers.Content.Tests/TranslationCheckerTests.cs`, `TranslationCheckApiTests.cs` |
| F02-R5 | In progress (backend and CMS screens built; independently verified, re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Workflow.cs (TranslationRevision), SourceReference ; CMS: `web/projects/cms/src/app/`: pages/question-editor.component.ts (sources), translation-panel (revision history) | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R6 | In progress (ADR-0012 slice I2, backend only, placeholder art only: `media_asset` register, upload with rights validation, publish gate; not independently verified; rights/expiry review built; QA executed 2026-12-30, see QA_REPORT_F02_R6.md; independently reviewed; QA defects D1 (flag/missing fields) and D2 (upload copy) fixed after review; Publisher cannot withdraw by design (media.write); placeholder/ai_assisted assets with an expiry are listed (intended); no-expiry rows sort last and are cut first by the 500 cap: `GET /api/v1/cms/media/rights-review` (expired, expiring within 1-365 days, commissioned/licensed with missing rights fields; read-only, publish rules unchanged) and CMS page `/media/rights-review` with Withdraw; CMS upload screens (I3) are in the media library) | `backend/src/LittleExplorers.Modules.Media/`, `backend/src/LittleExplorers.Modules.Content/Services/ReleasePublisher.cs` (image checks), `Data/Migrations/*AddImageFields*` | `backend/tests/LittleExplorers.Content.Tests/ImageTests.cs`, `RightsReviewTests.cs`; `web/projects/cms/.../rights-review.component.spec.ts` |
| F02-R7 | In progress (backend and CMS screens built; payload signing added per ADR-0004 addendum, executed in re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Services/ReleasePublisher.cs, Services/ReleaseSigning.cs (signer + verify helper), Endpoints/PublicEndpoints.cs, Data/Migrations/*AddReleaseSignature* ; CMS: `web/projects/cms/src/app/`: pages/releases.component.ts | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`, `SigningTests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R8 | In progress (backend and CMS inbox independently QA'd 2026-12-15, no blocking defects: `QA_REPORT_F02_R8.md`; mobile reader report button built, not yet run: `mobile/lib/features/learning/report_repository.dart`, `report_dialog.dart`, `question_screen.dart`) | `backend/src/LittleExplorers.Modules.Content/`: Services/ReportService.cs, Services/ReportRateLimit.cs, Endpoints/ReportEndpoints.cs, Domain/Entities.cs (ContentReport, ContentReportEvent), Data/Migrations/*AddContentReports* ; CMS: `web/projects/cms/src/app/`: pages/report-inbox.component.ts, core/report-count.service.ts | `backend/tests/LittleExplorers.Content.Tests/ReportTests.cs`, `ReportQaTests.cs`, `ReportPostgresTests.cs` (needs `LE_TEST_PG`); mobile: `mobile/test/features/learning/report_test.dart` (not executed); CMS: `web/projects/cms/src/app/**/*.spec.ts` |
| F02-R9 | In progress (backend and CMS screens built; independently verified, re-QA 2026-12-11, see QA_REPORT_F02_REQA.md) | `backend/src/LittleExplorers.Modules.Content/`: Workflow.cs (QuizJson validation) ; CMS: `web/projects/cms/src/app/`: pages/translation-panel.component.ts, shared/quiz.ts | `backend/tests/LittleExplorers.Content.Tests/F02Tests.cs`; CMS: `web/projects/cms/src/app/**/*.spec.ts` |

F02-R8 tracked follow-ups: (1) retention purge job: clears the reader note of resolved/rejected reports 12 months after closing, keeps counts (founder decision 2, ADR-0005; `ReportNotePurger`, test `Purge_clears_notes_…`, executed and passed in QA_REPORT_F02_R8.md); (2) reader report button: mobile built (no revision sent, the release data has none per question); web reader and F05-R5 parent entry still open. The CMS inbox (ADR-0005) is built and was run live once against the real API for: an anonymous and a signed-in report filed, listed in the inbox, an HTML reader note shown as plain text, Resolve disabled until a new revision existed, and resolved with a note after an edit. Not run live: triage, the 409 conflict path, and the Author and Publisher role views (covered by unit specs only).

Question archive (F02-R2/R3 area, task B3): `POST /cms/questions/{id}/archive` and `/restore` (Reviewer/Admin; each adds an `archived` or `restored` history entry per translation; status and revision are kept, repeat calls record nothing). Code: Services/Workflow.cs (`ArchiveAsync`, `RestoreAsync`), Endpoints/CmsEndpoints.cs; CMS: pages/question-editor.component.ts (archive/restore with confirmation, edit controls hidden while archived), pages/question-list.component.ts (Show archived). Tests: F02Tests.cs (`Restoring_*`, `Archiving_*`; backend not executed here, no .NET SDK), pages/question-archive.spec.ts, core/api-client.spec.ts (CMS 74/74 executed-passed).

CMS notes: CMS tokens live in `sessionStorage` (readable by scripts on the page, an XSS trade-off); roles come from `GET /auth/me` (the earlier probing of write endpoints was removed after QA D2). Archiving a question is Reviewer/Admin only and adds an `archived` history entry to each translation (QA D3; safest reading of ADR-0004, which gives Authors no removal of approved content).
