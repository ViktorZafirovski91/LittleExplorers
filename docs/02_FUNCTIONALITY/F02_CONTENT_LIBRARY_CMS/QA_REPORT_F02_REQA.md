# Independent re-QA: F02 translation workflow (slice 1, R8, R4 rule-based checks)
Date 2026-12-11 · Reviewed: master @ a7777cd (PR 46 merged) · Scope: F02 backend (Content module), CMS, ADR-0004/0005/0006. Earlier report: slice 1 QA (D1-D7, now fixed). Requirements: `FEATURE_MASTER_BRIEF.md`.

## Executed (this session, a .NET 8 SDK and a local PostgreSQL 16 were available)
| Check | Result |
|---|---|
| `dotnet build -warnaserror` | executed-passed, 0 warnings |
| `dotnet test` (SQLite) | executed-passed: Architecture 21, Api 3, Identity 26, Learning 39, Content 139 (147 after this PR's 8 new cases) |
| `ng build cms`, `ng test cms` (headless Chromium) | executed-passed, 88 of 88 |
| `dotnet ef migrations has-pending-model-changes` (Content) | executed-passed |
| All 6 Content migrations applied to an empty PostgreSQL 16 database, Down of `AddTranslationChecks` and Up again | executed-passed (**closes the known gap**: the migrations had never run on PostgreSQL) |
| `AddTranslationChecks` backfill on seeded legacy rows (mk rev 4, en rev 2) | executed-passed: en got `SourceRevisionSeen` = 4, mk stays null |
| `ProtectReleases` trigger: UPDATE of payload, DELETE, second catalog write refused; first catalog backfill allowed | executed-passed |
| Live API on PostgreSQL (Admin, Reviewer, Author accounts): save mk/en, mismatch flagged, check/approve 409 `checks_unacknowledged`, short note 400, Author ack 403, ack then check then approve (independent reviewer) 200, edit invalidates ack, mk edit gives `source_changed`, glossary create/duplicate (case-insensitive) 409/Author 403/anon 401, 404s, 6 parallel acks (all 200), 6 parallel first saves (2x200, 4x409, no 500) | executed-passed |
| Adversarial probing of `TranslationChecker` (about 60 mk/en pairs, performance on 100 KB text, hostile digit strings) | executed; findings below. No crash, worst case 0.4 s for 100 KB |
Not executed: CMS in a real browser against the live API; load/p95 target; the Flutter app (outside F02 scope except R8 button, covered by its own tests).

## Requirements
| Req | Verdict | Evidence |
|---|---|---|
| R1, R2, R3, R5, R7, R9 | PASS (earlier D1-D6 fixes confirmed) | Live: concurrent first save now 409 not 500 (D1); archive Reviewer/Admin only with history entry (D3); `/auth/me` used by the CMS (D2); publish without change 409 and release immutability enforced by a trigger that works on PostgreSQL (D5) |
| R4 rule-based checks (ADR-0006) | PASS with gaps G1, G2 (fixed here) and L1-L4 (documented) | Gating, ack invalidation by edit, `source_changed`, roles and glossary behave as the ADR says, on PostgreSQL |
| R8 reports | NOT re-verified: only the existing passing backend tests ran; no live R8 probing | |
| ADR-0006 conformance | PASS | Pure checker (no I/O), derived on read, append-only acks, migration additive |

## Findings
| ID | Sev | Finding | Status |
|---|---|---|---|
| G1 | Medium | A dropped minus sign passed silently: `-18 °C` vs `18 °C` gave no finding (ADR: "different value = error"). | Fixed in this PR with tests |
| G2 | Medium | A changed scale word passed silently: `2 милиони` vs `2 billion`, or `2 милиони` vs `2`. | Fixed in this PR with tests (милион/милијарда, million/billion; not "билион", which is 10^12 in Macedonian and ambiguous) |
| L1 | Low | Units table has no time units (минути, часови, денови, години, weeks, months), so `5 минути` vs `5 hours` passes. Adding them would make `На 5 години` vs `At age 5` and `Во 2024 година` vs `In 2024` false positives, so this is a tuning decision, not a defect. | Open, recommend tuning from real content |
| L2 | Low | Same numbers in swapped places (`3 цвета и 4 лисја` vs `4 flowers and 3 leaves`) pass: comparison is a multiset per field (ADR design). | Documented limitation |
| L3 | Low | False positives (acknowledge resolves them): `км/ч` vs `km per hour`, fractions `1/2` vs `half`. | Documented |
| L4 | Low | Six parallel identical acknowledgements wrote 4 duplicate rows (no unique index on translation, revision, fingerprint). Append-only and harmless to gating; the "idempotent" comment is not strictly true under a race. | Fixed: unique index `UX_translation_check_ack_revision_fingerprint` (migration `AddTranslationCheckAckUniqueIndex`, removes existing duplicates), acknowledge tolerates the race; tests added (CI to verify) |
| L5 | Info | CI and tests run on SQLite; this pass is the first PostgreSQL run of the releases/translation-checks migrations. Consider a CI job with a PostgreSQL service container so migrations and the trigger are exercised on every PR. | Open (CI change, not done here) |
| L6 | Info | CMS not exercised in a browser against the live API; Admin has no 2FA (F01 scope); migrations are not applied at startup. | Known |

## Verdict
F02 slice 1 (R1-R3, R5, R7, R9) and R4 meet their requirements and ADRs. No Critical or High finding. The "not independently verified" note can be removed; traceability may read "verified (re-QA 2026-12-11)". G1/G2 are fixed in the accompanying PR; L1-L5 are recommendations for Viktor or a later slice.
