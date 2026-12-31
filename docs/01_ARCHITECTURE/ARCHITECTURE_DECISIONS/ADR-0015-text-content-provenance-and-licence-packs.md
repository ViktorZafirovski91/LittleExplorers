# ADR-0015: Text content provenance and licence packs
Status: **Proposed, not decided** (Viktor has not approved; nothing is implemented) · Date: 2026-12-31 · Deciders: Founder (Viktor), after lawyer input on share-alike
Context documents: [CONTENT_ACQUISITION_PLAN.md](../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/CONTENT_ACQUISITION_PLAN.md), [CONTENT_SOURCES_AUDIT.md](../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/CONTENT_SOURCES_AUDIT.md), founder decisions D1-D7 (2026-12-23), ADR-0004, ADR-0006, ADR-0011, ADR-0012.

## Context
- **Gap (verified in code):** `SourceReference` in `backend/src/LittleExplorers.Modules.Content/Domain/Entities.cs` (lines 95-102) has only `Id`, `QuestionId`, `Citation`, `Url`, `DateChecked`. It is a fact-check citation, not a record of where the text came from or under what licence.
- The merged importer (`tools/content-import`) already produces, per record, `source {dataset, originalId, url, licence, licenceUrl, attribution, pack}`, `adaptationHistory`, `provenance` flags, `verified:false`, `ageBand`, plus per-pack `LICENCE.txt`, `attribution.json`, `release-gates.json`. **The CMS has nowhere to keep any of it**, and no import into the CMS exists.
- D4 accepts a separate CC BY-SA pack with its own licence file and credits, lawyer review before release. D1 requires human review of every record. D2: one age band per single-answer record.
- Images already have a rights register and a publish gate (ADR-0012, F02-R6): publish is blocked without rights data. Text has nothing equivalent.

## Proposal (for decision)
**1. Provenance fields** on a new per-translation (or per-record) `text_provenance` row, owned by the Content module: `source_id` (importer dataset key), `original_record_id`, `original_url`, `licence_id` + `licence_version` (e.g. CC-BY-SA, 3.0), `attribution_text`, `adaptation_history` (list of steps with actor/date: converted, edited, translated, reviewed), `provenance_kind` (human, ai_written, machine_translated, original), `verified` (human review done, by whom, when), `pack_id`, `import_batch_id`. `SourceReference` stays as the fact-check citation.
**2. Licence pack** = named set of records sharing one licence regime (`open`, `sharealike`, later others), with licence text, credits and a flag `must_stay_separable`. Every provenance row points to one pack.
**3. Credits screen** (parent area, MK + EN, plus website): generated from the packs actually present in the installed release; shows licence names, versions, links, attribution lines. Wording from the lawyer.
**4. Interaction with ADR-0004 quiz kinds:** imported records are single-answer (multiple choice, yes/no, explanatory) and do not fit F02's three-layer question. Proposal: model them as **standalone quiz-only records** with one age band (founder decision D2: shown to that band and older), their own provenance, no three layers. ADR-0004 allows only `multiple_choice` | `true_false` as quiz kinds, and quiz items live inside `QuizJson` per translation (ADR-0004:17). So this is a **NEW record type** (including an explanatory single-answer form that has no ADR-0004 equivalent) and needs an **ADR-0004 addendum**; it is not a reuse of existing kinds. To be confirmed in the data-model slice.
**5. Publish gate (ADR-0012 pattern):** release is blocked when any included record lacks provenance, `verified`, age band, or its pack's gates (lawyer sign-off recorded, safety reviewer recorded for agriculture/survival, native MK review for yes/no); switch default blocking; errors name the record and gate.
**6. Release gates:** the importer's `release-gates.json` becomes data in the CMS (gate, status, who, when) instead of a hand checklist.

## Options: keeping BY-SA text separable
| Option | How | + | - |
|---|---|---|---|
| A. Pack flag per record/translation | One database and one release, records tagged with `pack_id`; credits and export filter by pack | Smallest change, cheapest | Weakest separation: one payload mixes licences; relies on lawyer view that tagging suffices |
| B. Separate DB schema | `content_sharealike` schema, own tables; app merges at read time | Clear storage boundary, easy to delete/export a pack | Two schemas, cross-schema joins forbidden by module rules, more migration work |
| C. Separate release channel | Distinct signed release per pack and language; app downloads and shows them as separate content packages | Strongest separation in what ships to devices; licence file travels with the pack | Largest change: ADR-0004 release, F07 offline cache, app merge logic, signing and versioning per channel |
Recommendation (to be confirmed with the lawyer): start with A plus the ability to emit per-pack payload files, keep C open; decide after question 2 of the audit is answered.

## Migration impact
New tables only (`licence_pack`, `text_provenance`, optional standalone record table); no change to existing rows; existing demo content gets pack `original`/none. Release payload gains optional `provenance` summary and `pack` per item (additive). Two documents are involved: `ReleasePublisher` signs the full `PayloadJson` and then builds a second, anonymous `CatalogJson` with its own checksum and signature (`ReleaseCatalog.Build`, ADR-0007 section 2; `ContentRelease` in `Entities.cs`). Both are signed, so any new field is covered by the signature of the document that carries it. In the catalog, `ReleaseCatalog` keeps only an allow-list (`id`, `categoryId`, `tags`, `ageBands`, `isFree`, `title`) for non-free items: premium items are title-only, so `pack`/provenance fields on them are **not** in the catalog unless the allow-list is changed (a deliberate decision, since the credits screen may need pack names for premium items); free items keep every field. Pack and provenance fields therefore live in the full release; the catalog carries them only for free items. Option C (separate channel per pack) implies **two signed documents per channel** (full + catalog), i.e. four per pack and language. Mobile tolerance: `Release.fromJson` and `Question.fromJson` (`mobile/lib/features/learning/models.dart`) read named keys only, so extra keys appear to be ignored on a code read; this is **not covered by a test** and ADR-0011 does not state it, so treat it as an assumption to test in S4.

## Test plan
Unit: provenance validation (required fields, licence version present), publish gate refuses missing provenance/gates. Integration (SQLite + PostgreSQL job): import fixture batch from the importer output, round-trip, per-pack credits generation. Contract: release JSON snapshot, signature still verifies. Importer-to-CMS: schema match against `record.schema.json`. Mobile/CMS: credits screen shows only packs present. Child-privacy checklist run (no child data involved).

## Slices (rough effort, **estimates, not measured**)
| Slice | Content | Estimate |
|---|---|---|
| S1 | Entities, migration, provenance + pack tables, validation | 2-3 days |
| S2 | CMS import endpoint/CLI for importer output, standalone single-answer record type | 3-5 days |
| S3 | Publish gate + gate records (sign-offs, safety reviewer field, ADR-0012 style switch) | 2-3 days |
| S4 | Release payload fields + per-pack payload option | 2-4 days |
| S5 | Credits screen (mobile, web) + CMS provenance display | 2-3 days |
| S6 | Tests, QA, docs | 2-3 days |
Option C would add an unestimated amount (ADR-0004/F07 rework).

## Consequences
+ Licence duties become checkable data; publish can be blocked mechanically; credits are generated. − More schema and gates; blocks release of imported text until built; share-alike separation depends on a legal answer not yet given.

## Open questions
**Viktor:** approve this direction and the provenance field list? Standalone single-answer record type acceptable? Which separation option to start with? Who records gate sign-offs in the CMS (roles)? Priority against other work?
**Lawyer (unnamed):** Does tagging records (A) suffice, or is separate storage/channel (B/C) needed? Can BY-SA 3.0 and 4.0 records share one pack? What exact credits wording and placement? Retention of licence evidence and checksums?

## Related
ADR-0004, ADR-0006 (checks pattern), ADR-0011, ADR-0012, F02 brief R5/R6/R9, tools/content-import, CHILD_PRIVACY_CHECKLIST.
