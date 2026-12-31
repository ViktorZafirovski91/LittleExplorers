# Content acquisition plan v2 (existing records, reviewed by people)

Status: **Plan (docs only), replaces the draft in PR 87.** Nothing is downloaded, imported into the app or released. Old text: git history of PR 87's branch. Licences: [CONTENT_SOURCES_AUDIT.md](CONTENT_SOURCES_AUDIT.md) (all licence facts are **author claim, unverified**). Tool: [tools/content-import](../../../tools/content-import/README.md) (merged). Categories: [CONTENT_PLAN_AGRICULTURE_SURVIVAL.md](CONTENT_PLAN_AGRICULTURE_SURVIVAL.md). Provenance proposal: [ADR-0015](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0015-text-content-provenance-and-licence-packs.md) (Proposed).

## 1. Decisions applied ([FOUNDER_DECISIONS_2026-12-23](../../06_PROJECT_TRACKING/FOUNDER_DECISIONS_2026-12-23.md))
| Id | Decision | What it changes here |
|---|---|---|
| D1 | AI-written / machine-translated sources allowed, **every record human-reviewed** | Jigyasa and BoolQ-MK stay in; no record skips review (gate G1) |
| D2 | One age band per single-answer record, shown to that band and older (ADR-0011) | Importer leaves `ageBand` null; a human sets it (gate G2) |
| D3 | Macedonian = UI + yes/no pack only | No MK explanatory content, no AI/paid/volunteer translation, no community translators |
| D4 | Separate CC BY-SA pack accepted; **lawyer before first release** | `sharealike` pack, own `LICENCE.txt` and credits (gate G4) |
| D5 | Oak **undecided**, no email drafted or sent | Oak is out; no converter, no counts |
| D6 | OpenBookQA-MK on hold | Quarantine only |
| D7 | Agriculture + survival launch together; risky items excluded, not rewritten; named safety reviewer | Gate G5; neither category ships alone |

## 2. Sources (licences: author claim, unverified; details in the audit)
| Source | Claimed licence | Lang / type | Pack | State |
|---|---|---|---|---|
| Jigyasa Simple | Apache-2.0 | en / explanatory (AI-written, per card) | open | In (D1) |
| OpenTriviaQA | CC BY-SA 4.0 | en / multiple choice | sharealike | In, lawyer first |
| BoolQ-MK | CC BY-SA 3.0 | mk / yes-no (machine translated) | sharealike | In (D3), native review |
| Oak National Academy | OGL v3.0 (Collection 2 only) | en | open | **Out until D5** |
| OpenBookQA-MK | none stated | mk / MCQ | none | Hold (D6), quarantine |
| ScienceQA, MadSci, Britannica, sft-mk, mk-alpaca-cleaned | NC / reserved / mixed | - | - | Excluded |
Agriculture/survival leads (Wikipedia, public-domain government pages, UK OGL pages): unchecked leads, see the category plan. **No source maps to those two categories yet**, so the importer's safety screen filters nothing today.

## 3. Pipeline: importer vs human/CMS
| Stage | Importer (`tools/content-import`) | Human / CMS must do |
|---|---|---|
| Intake | Reads files from `datasets/raw/<source>/`; refuses `excluded`, quarantines `hold` | Viktor downloads files with licence text; checks the licence matches the audit |
| Convert | Format only, never rewrites or translates; keeps source, original id, URL, licence, attribution, history, `verified:false` | Nothing |
| Dedupe | Exact + near duplicates (skipped under 5 words), open pack wins; to `output/rejected/` | Spot-check rejects |
| Screen | Keyword flags (`flags`); agri/survival risky items to `rejected/unsafe.json` | Read every flag; safety reviewer owns the exclusion list |
| Validate | Schema, per-pack agri+survival togetherness | - |
| Packs | `output/<pack>/questions-<lang>-<type>.json`, `attribution.json`, `LICENCE.txt`, `release-gates.json` (statuses always `open`, nothing enforces them) | Close gates by hand |
| Review | Nothing | Facts, child suitability, age band, MK language (yes/no), safety sign-off |
| Load into CMS | **Nothing: no CMS import exists.** Records do not fit F02's three-layer question yet | New task after ADR-0015 and a model decision for single-answer records (standalone quiz records, ADR-0004) |

## 4. Yield: measured, not promised
No "1,000+" target. Raw counts from the dataset cards are **author claims, unmeasured**: Jigyasa 473, OpenTriviaQA 49,716, BoolQ-MK 3,270. Real yield exists only after Viktor's files go through `run`. Per source *s* and language/type:
- `raw_s` = records read; `dup_s` + `invalid_s` = rejected; `unsafe_s`; `quarantined_s`.
- `candidates_s = raw_s - quarantined_s - dup_s - invalid_s - unsafe_s` (matches `cli.py`: quarantined records are split off first, then unsafe, then duplicates, then invalid; output = input - those four).
- `flagged_s` = candidates with `flags`; `reviewed_s` = candidates a human has read.
- `publishable_s = reviewed_s - rejected_in_review_s` (suitable, age band set, gates closed).
- **Headline yield** = `sum(publishable_s)` per (language, content type, pack), never added across languages or types. Also report `publishable_s / raw_s`.
Proposed yield target: **Viktor to set after the first measured run** (open decision).

## 5. Macedonian scope (D3)
UI + BoolQ-MK yes/no only, after native review (gate G6). MK explanatory count stays **0**. No new MK text, no translation of other sources. Label mapping of BoolQ-MK (1 = yes?) is unverified: the native reviewer checks it on a sample first.

## 6. Review effort model (all inputs are ASSUMPTIONS to measure in a pilot of 100 records)
Roles (unnamed, **Viktor to name**): **Safety reviewer** [name], **Native MK reviewer** [name], **Lawyer** [name]; plus the editor (Viktor today) for facts and age band.
`hours_total = sum over stages of (records_in_stage x minutes_per_record / 60)` (hours per 100 records = `100 x minutes_per_record / 60`; the pilot records minutes per record and the table below is derived from it) with `records_in_stage` from section 4 (candidates, flagged, publishable).
`cost = sum(hours_role x rate_role)`; rates unknown. Sampling is not allowed for D1 review (every record).
| Stage (per 100 records) | Role | Hours per 100 (assumption) |
|---|---|---|
| Fact + child-suitability read (all) | Editor | A1 = to measure |
| Age-band assignment | Editor | A2 = to measure |
| MK yes/no language + label check | Native MK reviewer | A3 = to measure |
| Agri/survival sign-off (all records) | Safety reviewer | A4 = to measure |
| Licence pack + credits review (once per pack) | Lawyer | fixed hours, quote needed |
The earlier draft's "1-2 minutes per record" is an unmeasured guess; the pilot replaces A1-A4 with timed values.

## 7. Release gates
**From the importer's `release-gates.json`** (`release_gates()` in `quality.py`; written per pack, statuses always `open`; **conditional per pack**, a pack only gets the gates that apply to it): G1 `human_review_every_record` (always) · G2 `age_band_assigned_per_record` (always) · G4 `lawyer_review_share_alike` (only if the pack has sharealike records) · G5 `named_safety_reviewer_signoff` (only if it has agriculture/survival records) · G6 `native_macedonian_review` (only if it has `mk` records).
**Plan additions, not in the importer's file:** G3 licence file and credits per pack (the importer does write `LICENCE.txt` and `attribution.json`, but there is no gate entry; the credits screen needs ADR-0015) · G7 CMS can store provenance and the publish gate checks it (ADR-0015, not built).

## 8. Risks
Unverified licences and BY-SA 3.0 vs 4.0 mix; share-alike reach into the one app/database (lawyer); AI-written answers can be wrong (full fact read); BoolQ-MK passages/labels noisy; review time unmeasured; reviewers unnamed; keyword screen has no category mapping yet; the importer's keyword flag screen is **English-only** (`screen()` in `quality.py`): Macedonian records only get a `not_screened:mk` flag, so MK content is not screened at all, which matters because the MK yes/no pack is the only MK content (native review, G6, is the only check); single-answer records do not fit the CMS today; stale `output/` files fool `validate`.

## 9. Open decisions for Viktor
1. Oak in or out (D5), and, if reopened, who would email Oak. 2. Name the three roles (safety reviewer, native MK reviewer, lawyer). 3. Approve ADR-0015 (provenance + licence packs) as the next architecture step. 4. Yield target (after the measured run). 5. Does MK yes/no ship after native review? 6. Review budget (hours/cost). 7. Attach the downloaded files so the first measured run can happen.
