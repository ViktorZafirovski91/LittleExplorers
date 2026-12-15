# ADR-0006: Rule-based automatic translation checks (F02-R4, slice 1 of R4)
Status: Accepted (approved by Viktor 2026-12-11) · Date: 2026-12-10 · Deciders: Founder (design questions answered 2026-12-10)

## Context
F02-R4 wants automatic checks that flag a translation for closer review; acceptance 3: a flagged translation (e.g. mismatched numbers) is visibly marked in the review queue (`../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md`). ADR-0002 lists the checks (back-translation drift, two-engine disagreement, glossary/number match) but leaves the engine open. This slice covers only checks that need **no engine**: number/unit, glossary, structure. Drift and disagreement are deferred; we only reserve their place in the model.
Evidence: mk is the source, en derived (`ContentOptions.SourceLanguage`, `Workflow.cs`); `SaveAsync` resets status to `machine_draft` and bumps `Revision` on every edit; quiz is JSON in `QuestionTranslation.QuizJson` (`QuizItem(Kind, Prompt, Options, CorrectIndex)`); `CheckAsync`/`ApproveAsync` are the only status gates; the review queue (`web/projects/cms/.../review-queue.component.ts`) is built client-side from `GET /cms/questions` (`toQueue`) and shows only title/locale/status. Editing mk does not touch en today.

## Options considered
**Where/when:** A) compute on save and persist a result row per revision (`translation_check_result`); B) compute on read from a pure function, persist only reviewer acknowledgements (chosen); C) run only at check/approve time (nothing visible in the queue; fails acceptance 3).
**Effect:** 1) block approval on any flag (founder cannot override a false positive; rules will have false positives, e.g. "one"); 2) warn only (silent, easily ignored); 3) warn + recorded acknowledgement before check/approve (chosen).
**Glossary:** table + CMS CRUD (chosen) vs config file (deploy needed to change a term; no audit trail).

## Decision
1. **Pure `TranslationChecker`** (Content/Services): `Check(source mk, target, glossary) -> Finding[]`, no I/O, no ML, deterministic, each finding carries a human-readable reason with the two excerpts. Computed on read, so it is always current against glossary and source edits; cost is trivial (a few KB per text). Not stored: findings are derived data, avoiding stale rows and a second source of truth.
2. **Finding shape (the extension point):** `{ kind, code, severity, field, message, sourceExcerpt, targetExcerpt }`. `kind` enum: `number_unit`, `glossary`, `structure`, `source_changed` (emitted now); `back_translation_drift`, `engine_disagreement` (reserved, never emitted, may later add `score`). Later engine checks add a producer, not a new pipeline. `severity`: `error | warning | info`.
3. **Rules.** Compared per field (title, short answer, three levels, objective, each quiz prompt/option), mk vs en:
 - Numbers: extract digit tokens; decimal comma = point; a lone separator followed by exactly 3 digits is a thousands separator, spaces/NBSP also; compare as multisets of (value, unit). Missing/extra/different value = `error`. Number words 0-20, tens, hundred, thousand (mk and en dictionaries) are folded into the same multiset; en "one" is ignored as a pronoun; word-only differences are `warning`.
 - Units: fixed table of canonical units with mk Cyrillic, Latin and en spellings (km/км/kilometre, m/м, cm/см, kg/кг, g/г, l/л, °C/°С (Cyrillic С)/степени Целзиусови, %/процент/percent, km/h/км/ч, time: second/minute/hour/day/week/month/year with mk and en spellings; single-letter s/h only directly after a digit; a time unit on one side only is not flagged, e.g. "На 5 години" vs "At age 5"). Same value, different canonical unit, or a unit appearing only in en (e.g. miles, °F, lb) = `error`; spelling variants of the same unit are fine.
 - Glossary: if the mk text contains an active term (case-insensitive, optional `prefix` match mode for Macedonian inflection), en must contain one accepted rendering (case-insensitive word match, optional plural -s). Else `warning`.
 - Structure: en missing a level that mk has, or empty level = `error`; quiz present in only one locale, item count, kind, option count or `CorrectIndex` differing from mk = `error`; each option's numbers are compared like text. Checks of mk itself: empty levels only.
 - `source_changed` (`warning`): new column `question_translation.source_revision_seen` = mk `Revision` when en was last saved; finding when mk's current `Revision` is higher. Backfilled to current mk revision by the migration. mk edits do not reset en status in this slice.
4. **Acknowledgement, never silent.** Table `translation_check_ack` (id, translation_id, revision, findings_fingerprint, actor_id, actor_name, note, at), append-only. Fingerprint = SHA-256 of sorted `kind|code|field|excerpts`. `CheckAsync` and `ApproveAsync` return 409 `checks_unacknowledged` while any `error`/`warning` exists without an ack matching the current `Revision` and fingerprint (any edit, glossary change or new finding invalidates it). `info` never gates. Ack needs role Reviewer/Admin and a note of ≥ 10 characters; self-acknowledgement is allowed (single founder, as in ADR-0004) and recorded. A clean translation needs no ack.
5. **Glossary:** `glossary_term` (id, mk_term, en_accepted JSON array, match_mode exact|prefix, note, active, updated_by/at, unique on lower(mk_term)). Authors read; Reviewer/Admin create/update/deactivate (no hard delete, history stays explainable). Empty at start; no seed data is invented.
6. **API** (`/api/v1/cms`): `GET /questions/{id}/translations/{locale}/checks` -> `{ revision, sourceRevision, findings[], maxSeverity, acknowledgement: {by, at, note}|null, requiresAcknowledgement }`; `POST .../checks/acknowledge {note}`; `GET/POST/PUT /glossary`, `POST /glossary/{id}/deactivate`. `GET /questions` translation summaries gain `checks: { errors, warnings, acknowledged }` so the queue needs no extra calls.
7. **CMS UI:** queue and question list show a badge ("2 errors", "1 warning", "acknowledged") using text plus icon, not colour alone (accessibility rules); queue sorts flagged first; translation panel lists findings grouped by severity with both excerpts and an Acknowledge form (note required) that enables Check/Approve; new Glossary page (Reviewer/Admin edit).
8. **Tests:** unit tests of the checker with table-driven cases (comma/point decimals, thousands, Cyrillic/Latin unit spellings, Cyrillic С in °С, number words, quiz index drift, glossary prefix, false-positive guards); API tests: save mismatched en -> flagged in list; check/approve 409 until ack; ack invalidated by an edit and by a glossary change; mk edit -> `source_changed`; role checks; glossary CRUD. Angular: badge/queue sort/ack form specs.
9. **Migration** `AddTranslationChecks` (additive): two new tables, one nullable-then-backfilled column. No change to releases or public endpoints.
**Out of scope:** back-translation drift, two-engine disagreement and any engine call; auto-fixing text; resetting en when mk changes; other locales than mk to en; ML/semantic checks; glossary import/export; per-term severity.

## Consequences
+ Mismatched numbers are visibly flagged in the queue today, with no engine and no paid service; reasons are explainable to a non-technical reviewer.
+ Findings are never stale and need no backfill when rules or glossary change.
+ Overrides are auditable (who, when, why) without blocking the single founder.
− Computed on read: queue cost grows with library size (fine for the MVP; cache or persist later if lists exceed a few thousand translations).
− Heuristics give false positives (number words, inflected glossary terms); acknowledgement is the pressure valve, and the rules need tuning from real content.
− Ack friction on every flagged text; `prefix` matching is approximate for Macedonian morphology.
Would change if: false positives dominate (relax gating to warn-only), the engine ADR adds scored checks (then persist results per revision), or a second reviewer joins (then consider block-until-second-reviewer).

## Founder decisions (2026-12-10)
1. Gating: warn plus acknowledge. Check and Approve return 409 until a Reviewer/Admin acknowledges the findings with a note (min 10 characters); self-acknowledgement is allowed (and recorded) while the founder is the only reviewer.
2. Severities: number/unit and structure mismatches are errors; glossary mismatch and `source_changed` are warnings. Errors and warnings both require acknowledgement; info never gates.
3. Editing the Macedonian source does not reset the English; it adds the `source_changed` warning only.
4. Glossary starts empty (no invented terms); Reviewers/Admins maintain it in a CMS page. Number words 0-20 and tens are included in v1.

## Related
F02 brief (R4, acceptance 3) · ADR-0002 (checks, engine open question) · ADR-0004 (workflow, revisions, quiz JSON) · ADR-0005 (reports share the queue area)
