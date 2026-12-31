# Content plan: Agriculture and Survival categories (launch together)

Status: **Plan (docs only).** Nothing is downloaded, written, imported or released. Implements Viktor's decision **D7** ([FOUNDER_DECISIONS_2026-12-23.md](../../06_PROJECT_TRACKING/FOUNDER_DECISIONS_2026-12-23.md)): the two categories launch **together**, risky items are **excluded, not rewritten**, and a **named safety reviewer signs off**. Background and source leads: [CONTENT_ACQUISITION_PLAN.md](CONTENT_ACQUISITION_PLAN.md) and [CONTENT_SOURCES_AUDIT.md](CONTENT_SOURCES_AUDIT.md) (replace the draft in PR 87; this plan stands alone). Requirement home stays [F02 brief](FEATURE_MASTER_BRIEF.md); this file is the content plan only.

## 1. Rules inherited from decisions (not re-opened here)
| Decision | Effect on these categories |
|---|---|
| D7 | Both categories ship in the same release; neither is released before the safety reviewer is named and has signed off. |
| D1 | AI-written or machine-translated source records are allowed, **every record human-reviewed**. |
| D2 | Each single-answer record gets **one age band** (shown to that band and older, ADR-0011). Humans assign it in review. |
| D3 | Macedonian = UI plus the yes/no pack only. **Macedonian agriculture/survival explanatory content: 0 for now.** Reopening needs Viktor. |
| D4 | CC BY-SA material goes only in the separate share-alike pack; lawyer review before first release. |
| D5 / D6 | Oak is **undecided** and OpenBookQA-MK is on hold: **no record from either enters this plan's counts or output.** |

## 2. Scope
- **Categories:** "Farming and agriculture" and "Living without electricity and internet" (**proposal, needs Viktor's approval**; working names; final names and Macedonian labels are an editor/native-reviewer call, not set here). They raise the category count from 8 to 10: F02-R1 and the project brief still say 8, so they need a one-line update when the first record is approved (follow-up F1).
- **Framing:** knowing how people grow food and managed without modern services. **Not a survival manual for children.**
- **Language:** English only at launch (D3).
- **Target size (estimate, not measured):** a few dozen published records per category at first; no 1,000-per-category goal. Counts are known only after intake.

## 3. Safety rules (child-safety, binding)
**Excluded, never reworded** (item is dropped from the pipeline): lighting fires, matches or lighters; knives and cutting tools; traps, hunting, fishing for food; eating wild plants, mushrooms or insects; drinking or purifying untreated water (including chemical doses); medical treatment beyond "call an adult and the emergency number"; electrical or gas work; leaving home alone or going into wilderness; pesticide or chemical handling; machinery; handling large animals.

**Allowed (concept level):** why we need light, heat and clean water; how food was kept from spoiling (drying, salting, cellars); how a compass, the sun and the stars give direction; weather signs; how messages travelled before the internet; how a well or a filter works *in principle*; how seeds, soil, sun and water make crops; where food comes from; local farming (peppers, grapes, apples).
**Allowed only in age band 8+ with an "do it together with an adult" label:** low-risk activities (growing cress, a sundial, a magnet compass, a family emergency kit list).
Boundary cases (for example a well or filter explanation, an emergency kit list) go to the safety reviewer, who decides. Every record in these two categories carries a short "not a substitute for adults or emergency help" note, and the youngest band is concept-only (enforced by reviewer judgement; no automated check).

## 4. Sources (leads, all unverified until checked)
Only existing, human-readable, licence-cleared text, kept as published with attribution; no invented question wording (titles come from the source).
| Source lead | Licence (to verify per item) | Pack |
|---|---|---|
| Wikipedia / Wikibooks / Wikijunior pages on crops, soil, water, navigation, food preservation | CC BY-SA | Share-alike pack (D4) |
| US government public-domain material (USDA, extension, emergency-preparedness pages) | Usually public domain; check each item, often written for adults | Open pack |
| UK government pages under OGL (farming and food education) | OGL v3.0 per page | Open pack |
| Oak National Academy Collection 2 | OGL v3.0 | **Not used while D5 is open** |
| Existing AI-written or machine-translated records | Per source | Allowed by D1 with human review |
**Avoid:** FAO and similar documents (often non-commercial), old scout handbooks (outdated, unsafe for children). Excluded sources never enter, even as seeds.

## 5. Pipeline and review gates
`intake (licence file, URL, checksum) -> format conversion only -> dedupe -> keyword safety screen (flags, never rewrites) -> human content read -> safety reviewer sign-off -> age-band assignment -> publish (draft -> review -> published)`
- The keyword screen only **flags**; a human decides. Flagged and excluded items are logged with the reason (no child data involved).
- **Safety reviewer:** a named, safety-qualified person (not only a language reviewer). Signs off **every** record in both categories, and the exclusion list in section 3. The CMS must record who signed off. Today the review workflow has no safety-reviewer field (follow-up F2, needs a small ADR addendum/F02 task; the earlier audit proposed `safetyReviewer` and provenance fields).
- Fact check every AI-written source record against an open reference (D1).
- Sampling (provisional, Viktor may change it): read 100% of the first 50 records, then 100% of anything flagged plus 20% of the rest; **safety sign-off is never sampled**.
- Credits: each record keeps source, original id, URL, licence, attribution and `verified: false` until a human checks it; the app credits screen lists the packs.

## 6. Release gate (all must hold before either category is published)
1. Safety reviewer named by Viktor and recorded in the repo.
2. Every published record signed off by that reviewer, recorded in the CMS (**requires follow-up F2 first**); exclusion list applied.
3. Licence per record documented; the share-alike pack (if used) has its lawyer review (D4).
4. Both categories included in the same content release (no half launch).
5. English only; no Macedonian explanatory content added (D3).

## 7. Follow-ups and open items
| Id | Item | Owner |
|---|---|---|
| F1 | Update F02-R1 and the project brief from 8 to 10 categories; category names (EN, MK) | Viktor / editor |
| F2 | Safety reviewer field and sign-off in the CMS (ADR addendum) | architect, then developer |
| F3 | Name the safety reviewer; name the lawyer (D4) | **Viktor** |
| F4 | Importer support for these categories (task: `tools/content-import/`, after the content-plan direction is settled) | developer |
| F5 | Verify each lead's licence and file format (needs Viktor to attach files or allow fetching) | Viktor |
Not decided here and left open: Oak (D5), guide names, portal stack, offline, email, payments.
