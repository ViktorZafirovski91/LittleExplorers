# Content sources: licence audit, samples and mapping (DRAFT, docs only)

Date: 2026-12-18. Companion to `CONTENT_ACQUISITION_PLAN.md`. Nothing here is imported into the app.
Viktor's list of sources (2026-12-18) was checked on dataset cards, repo licence files and site pages. **This is a technical reading of licences, not legal advice; the final call is Viktor's (and a lawyer's), see section 7.**
Method: GitHub repos cloned and counted; Hugging Face (HF) cards and sample files read; Oak licensing page read. Wikipedia/Wikidata licences are from general knowledge (their pages did not load): **verify**. Britannica terms did not load (site blocked): verdict is an assumption.

> **Update 2026-12-18 (later): Viktor decided on a €0 plan with existing records only (no AI generation, no rewriting, no paid translation). Wording about "rewriting" and "new answers" in sections 3, 6 and 8 below is superseded by `CONTENT_ACQUISITION_PLAN.md`.** The licence verdicts and measured samples still apply.

## 0. Decision 2026-12-18 (Viktor): only free-to-use sources
Viktor: "go only with those that are free to use"; he will download the downloadable content himself by the weekend and attach it. **We do not fetch the datasets; import work starts from his attached files.**
Applied to this audit:
| Group | Sources | Handling |
|---|---|---|
| **In** (free, clear terms) | Jigyasa Simple (Apache-2.0); Oak National Academy Collection 2 (OGL v3.0, credit per lesson; Collection 1 excluded); Wikidata (CC0, verify) | Seeds and, where licence allows, text; still rewritten into our 3-layer format and fact-checked |
| **Free but with duties, held** | Wikipedia, OpenTriviaQA, BoolQ-MK (CC BY-SA) | Used **only as fact references and topic ideas, no text copied**, so no share-alike duty arises. Any verbatim use waits for Viktor's legal decision (section 7/8) |
| **Out** | ScienceQA (NC), MadSci (all rights reserved), Britannica, OpenBookQA-MK (no licence), Macedonian SFT, Macedonian Alpaca (mixed/unclear upstream terms) | Not downloaded, not used, not listed as sources in the app |
Because of this the realistic seed pool is smaller: Jigyasa ~400 usable, Oak Collection 2 (unmeasured until the files arrive), Wikidata/Wikipedia-backed original topics. The 1,500 allocation in section 8 is cut accordingly: **Oak-based and Jigyasa-based topics plus original curated ones (Wikipedia/Wikidata-backed, incl. survival and agriculture); the OpenTriviaQA/BoolQ-MK-derived share (~250) moves to "original curated" unless Viktor clears BY-SA.** Expect the cleared seeds to be well under 1,500; the rest is original writing.

### Intake of Viktor's attached files (plan)
1. Viktor attaches each download with its source URL and the **licence text or dataset card** in the same folder; I never fetch datasets.
2. Intake check per file: licence file present and matches the verdict above, checksum recorded, row count and schema compared with this audit; anything out of the "In" group is quarantined (not read into any seed sheet).
3. Raw files stay outside the app repo (project files folder); a manifest (source, licence, URL, date, checksum, verdict) is committed as docs only.
4. Oak: confirm each lesson is Collection 2 and keep title and link for the credit; skip third-party images/videos.

## 1. Verdict per source
Verdicts: **A** = usable with attribution; **B** = topics/facts only, new wording; **C** = not usable (can still inspire nothing beyond a public topic idea).

| Source | Licence found | Size and language | Verdict |
|---|---|---|---|
| HF `vrishv/jigyasa-simple` | Apache-2.0 (card + metadata) | 473 Q&A, English, kids science. Synthetic (written by Gemma from seed questions), **no human fact-check** (stated on card) | **A** for questions; answers **B** (must be fact-checked and rewritten into 3 layers). Credit author. |
| Oak National Academy (thenational.academy) | **Collection 2** (published after 1 Sep 2022): Open Government Licence v3.0, commercial use allowed, credit "title, Oak National Academy, link, OGL v3.0". **Collection 1**: non-commercial only. Third-party images/videos have their own licences. | UK curriculum lessons and quizzes, English. Count not measured (bulk access not tried) | **A** for Collection 2 text with per-item credit, **C** for Collection 1 and third-party media. Prefer **B** (rewrite) anyway. Per-lesson check of collection needed. |
| `uberspot/OpenTriviaQA` (GitHub) | CC BY-SA 4.0 (repo `LICENSE`) | 49,716 multiple-choice trivia, English; mostly entertainment (music 5,579, TV 5,230, movies 4,313, ...) | **B**. Share-alike would bind our question set if copied. Use facts and topics, rewrite. |
| `lupantech/ScienceQA`, HF `derek-thomas/ScienceQA`, scienceqa.github.io | **CC BY-NC-SA 4.0** (repo `LICENSE-DATA`; HF card conflicts: tag says cc-by-sa-4.0, text says NC). Code MIT. | 21,208 problems (10,876 text-only), grades 1-12: natural 11,487, social 4,350, language 5,371; English | **C**: NonCommercial blocks a paid kids app. Use only its public topic outline (biology, physics, chemistry, earth science, geography, economics...) as curriculum inspiration. |
| HF `LVSTCK/boolq-mk` | CC BY-SA 3.0 (card) | 3,270 yes/no + Wikipedia-style passage, Macedonian, **Google-machine-translated** via Serbian from BoolQ; test split only | **B**: facts and true/false ideas, not text. Machine MK needs native review anyway. |
| HF `LVSTCK/openbookqa-mk` | **No licence on card**; derived from OpenBookQA via Serbian version, machine translated | 500 MCQ, Macedonian | **C** (licence unclear, quality poor: broken placeholders, e.g. a "drops" answer option; question 1139 asks which item hurts a heart). Possibly a Macedonian science-vocabulary reference only. |
| HF `LVSTCK/sft-mk` | MIT (card) but mixes Alpaca, Dolly, UltraChat, Capybara, Platypus and GPT-4o synthetic data | ~113k instruction/chat rows, Macedonian | **C** for content (mixed upstream terms incl. NC and AI-vendor terms; not Q&A for kids). Use as language reference at most. |
| HF `milanvelinovski/mk-alpaca-cleaned` | Apache-2.0 on card; upstream Stanford Alpaca data is not clearly commercial, translation method undocumented | 51,756 instruction rows, Macedonian | **C**. |
| MadSci Network archive (madsci.org) | "© 1995-2000 MadSci Network. All rights reserved." | Archive of expert answers 1995-2003, 25 subject areas incl. Agricultural Sciences and Zoology; grade bands K-3 to 10-12; "thousands" (no count) | **C** (needs written permission). Subject list is useful as a category idea only. |
| Britannica reference libraries | Commercial encyclopaedia, rights reserved (terms not read; site blocked) | n/a | **C** (assumed). Fact-check reference only, never copy. |
| Wikipedia / Wikimedia (open-the-knowledge) | Text CC BY-SA (4.0); images vary per file (verify) | Millions of articles, MK and EN | **A**/**B**: best fact source; each question links the article in `source_reference`. Rewriting in own words avoids share-alike on our text; verbatim reuse needs attribution + SA. |
| Wikidata (SPARQL) | CC0 (verify) | Structured facts (animals, planets, countries, plants, crops, dates), labels in MK and EN | **A**: free to use, no attribution legally required (we credit anyway). Not tested: query endpoint was not sampled. |
| HF datasets (general listing) | Per dataset | n/a | Each dataset must pass this same check. |

## 2. What the samples showed (measured here)
- **jigyasa-simple** (473): topics physics 215, chemistry 120, biology 87, astronomy 25, technology 17, Earth science 9. 432 start with why/how/what, 147 start with "Why". Answers average ~65 words. Good style match for WHY?, but heavily physics/chemistry, thin on animals, body, history, geography, and unchecked by humans.
- **OpenTriviaQA** relevant categories: animals 1,366, science-technology 2,486, geography 842, history 1,645, for-kids 759 (mostly pop culture: cartoons, fairy tales). Only ~280 questions across these five start with why/how. It is trivia ("which of these..."), US/English-centric, some questions are not suitable for children. Realistic child-suitable and convertible: **~300-600** after filtering (estimate, not hand-checked).
- **ScienceQA**: 26 curriculum topics (biology 4,098, physics 3,215, geography 2,956, chemistry 1,194, earth science 1,152, economics 682, us-history 510, ...); mostly drill-style ("Complete the sentence"). Not usable anyway.
- **openbookqa-mk / boolq-mk**: machine-translated, noisy Macedonian; not publishable without a full native rewrite.

## 3. Realistic yield (honest)
None of the sources is a ready bank of 1000 "why" questions with answers. As **topic seeds** after dedupe and child-safety filtering: jigyasa ~400, OpenTriviaQA ~300-600, Oak Collection 2 topics (unmeasured), Wikidata/Wikipedia for unlimited fact-based topics (animals, body, space, countries, plants). So **1000+ topics are realistic; 1000 ready answers are not**: every answer is newly written (3 layers, MK first) and fact-checked against Wikipedia/Wikidata/Oak. The licence questions below decide how much of the English seed text may be reused.

## 4. Mapping to app categories
| App category (target) | Seeds from |
|---|---|
| Space and universe (120) | jigyasa astronomy 25, Wikidata (planets/moons), Wikipedia, OpenTriviaQA science |
| Animals and wildlife (180) | OpenTriviaQA animals 1,366 (filter), Wikidata taxa, jigyasa biology |
| Human body (120) | jigyasa biology, Wikipedia; sensitive: specialist review |
| Nature and Earth (150) | jigyasa Earth science, Oak geography/science, Wikipedia |
| History and civilizations (100) | OpenTriviaQA history 1,645 (filter), Wikipedia; sensitive |
| Science and physics (130) | jigyasa physics 215 + chemistry 120, Oak |
| Geography and world (100) | OpenTriviaQA geography 842, Wikidata |
| Technology and inventions (100) | jigyasa technology 17, OpenTriviaQA, Wikipedia |
| **NEW: Living without electricity and internet** | Wikipedia, Oak (design technology, geography), own curriculum; no dataset covers it |
| **NEW: Farming and agriculture** | Wikipedia/Wikidata (crops, livestock, soil), Oak, MadSci subject list as idea only; FAO/other agency material needs its own licence check (several are NC) |

Adding two categories raises the plan from 1000 to roughly **1,150-1,250** questions (proposal: ~80-100 for survival, ~120-150 for agriculture); requires approval of the category list (F02 category table, ADR-0004 allows new categories as data).

## 5. Child-safety rules for "Living without electricity and internet"
Concept framing: **knowing how people lived and managed**, not a survival manual for children.
- Allowed for all ages: why we need light and heat, how people kept food from spoiling (drying, salting), how a compass and the sun and stars show directions, weather signs, how people sent messages before the internet, how a water well or filter works in principle, how to stay calm and ask a grown-up.
- Allowed only in 8-10 and 11-12 layers, **with an "Ask an adult / do together with an adult" label**: simple practical steps that carry little risk (making a sundial, a simple compass with magnet, keeping a safe emergency kit).
- **Never** (any age): lighting fires or using matches/lighters, knives, traps and hunting, eating wild plants/mushrooms/insects, drinking untreated water, chemical purification doses, medical treatment beyond "call an adult and the emergency number", electrical or gas work, leaving home alone/going into wilderness.
- Each such question needs reviewer sign-off by a safety-qualified person (not only language review) and a "not a substitute for adults or emergency help" note. Layers follow PR 86 (cumulative: the 5-7 layer is always concept-only).
- Agriculture: no pesticide/chemical handling, machinery or animal-handling instructions for children; focus on how things grow and where food comes from; also Macedonian farming (peppers, grapes, apples) as local interest.

## 6. Pipeline update (raw vs rewritten) and credits
```
RAW (never shipped, kept outside the app, with licence copy and URL)
  -> TOPIC SEEDS (sheet: topic, source id, licence, verdict)
  -> REWRITTEN (our wording, 3 layers, MK first, new quiz)  -> fact-check vs open source -> review workflow
  -> CMS import (machine_draft) with provenance
```
- Add provenance to each record: `provenance_kind` = original | rewritten_from_open | open_verbatim; `provenance_source` (id/URL); `provenance_licence`. (Needs an ADR addendum; **not done here**.)
- Rule: only **rewritten** or **original** text ships by default. `open_verbatim` (CC BY-SA, OGL) only if Viktor accepts the attribution and share-alike duties; **CC BY-NC(-SA) and unlicensed sources never enter even as seeds beyond topic names**.
- **Credits screen** (Settings / parent zone, MK + EN): "Sources and licences" listing Wikipedia/Wikimedia (CC BY-SA, article links), Wikidata (CC0), Oak National Academy (OGL v3.0, with per-lesson title/link in the question's sources), OpenTriviaQA/BoolQ-mk if used (CC BY-SA, link). Per-question sources already exist (F02 `source_reference`). Credits also appear on the website. Exact wording per licence to be provided by the lawyer.
- Keep a **rights register** of every raw source (F02-R6 media register is the nearest home; text register is new).

## 7. Questions for Viktor (legal decisions are his; see also section 8)
1. Accept CC BY-SA obligations (OpenTriviaQA, BoolQ-mk, Wikipedia text) for any text copied verbatim, or rewrite everything (recommended: rewrite)?
2. Use Oak National Academy Collection 2 under OGL with per-lesson credit? (clearly commercial-friendly; Collection 1 excluded)
3. Approve the two new categories and the survival safety rules (section 5), including a safety reviewer?
4. Does the lawyer review the licence reading above before any import (recommended before the first batch)?
5. May I ask MadSci/Britannica for written permission, or drop them (recommended: drop)?
6. Allow HF/Wikidata/Oak network access for bulk downloads in a later task (the host allow-list for this session was approved on 2026-12-18)?
7. Provenance fields and credits screen: approve an ADR addendum + small F02/F07 task?

## 8. Cross-check of the second research summary (pasted by Viktor, 2026-12-18)
The summary is a lead list. Each claim below was checked against the actual card or licence file.

| Claim in summary | Check | Status |
|---|---|---|
| Jigyasa Simple, 473, EN, Apache-2.0, commercial yes | Card and HF metadata: Apache-2.0, 473 rows. Card says answers were **not human-checked** (synthetic). | **Verified** (licence and size); content accuracy unverified |
| Oak Academy, large, OGL, commercial yes | Oak licensing page: Collection 2 (after 1 Sep 2022) OGL v3.0 commercial OK; **Collection 1 is non-commercial**; third-party media excluded. "Large" not measured. | **Verified with limits** (not all Oak content) |
| BoolQ-MK 3,270, MK, BY-SA 3.0, commercial yes | Card: cc-by-sa-3.0, 3,270, test split only, Google machine translation. Commercial use is allowed under BY-SA, **share-alike applies to adaptations**. | **Verified**; quality and SA duties open |
| OpenBookQA-MK 500, verify | Card has **no licence field**; chain is OpenBookQA -> Serbian MT -> Macedonian MT. | **Unverified** (stay out until provenance is clear; upstream OpenBookQA licence not checked) |
| Macedonian SFT 103K+, verify records | Card: MIT, ~113k rows (103k train + 10.4k test), mix of Alpaca, Dolly, UltraChat, Capybara, Platypus, GPT-4o synthetic. Upstream licences differ per component. | **Unverified per record** (MIT label does not cover upstream terms) |
| Macedonian Alpaca 51.8K+ | Card: Apache-2.0, 51,756 rows, method undocumented, derived from Stanford Alpaca. | **Unverified** (upstream terms not cleared) |
| Wikidata CC0 | General knowledge; page not loaded. | **Unverified here** (well-known; verify at use) |
| Wikipedia BY-SA obligations | General knowledge; page not loaded. | **Unverified here** |
| ScienceQA 12.7K+ non-commercial | Repo `LICENSE-DATA` is CC BY-NC-SA 4.0; HF tag conflicts (cc-by-sa-4.0). Total 21,208 (12.7k is only the train split). | **Verified: not usable** |
| OpenTriviaQA 49.6K, BY-SA 4.0 | Repo: CC BY-SA 4.0, 49,716 questions. | **Verified** (licence); only a fraction fits kids |

**Priority order adopted** (from the summary, adjusted to what was verified): (1) Oak Collection 2, Jigyasa Simple, BoolQ-MK as seed sources; (2) Wikidata and Wikipedia to expand subjects and support bilingual facts; (3) OpenBookQA-MK and SFT only after provenance checks (currently **not cleared**); ScienceQA excluded.

**Share-alike is a legal decision for Viktor.** CC BY-SA allows commercial use but adaptations must be shared under BY-SA. Open questions for a lawyer: does an app's question set count as an adaptation if it rewrites facts in new words (facts are not copyrightable, wording is); does the whole question library or the whole app fall under SA if it embeds BY-SA text; how to display the licence in the app. Recommended default stays: **rewrite, do not embed BY-SA text verbatim.**

**Contact Oak:** email Oak National Academy asking whether its content/API may be used in an international, subscription-based children's app, with attribution as in their licensing guide. Their published terms already support commercial use for Collection 2; written confirmation lowers the risk. (Viktor sends or approves the message; I can draft it.)

**First library target: ~1,500 questions as an allocation, not a count of cleared records.** Proposal (to be filtered and rights-checked per record): Oak-based topics ~350, Jigyasa seeds ~350, OpenTriviaQA/BoolQ-MK-derived facts ~250, original curated (incl. survival and agriculture, Wikipedia/Wikidata-backed) ~550. These numbers are a plan, not measured availability; the realistic yield is in section 3.

**Record schema (proposal, replaces the example in the summary; extends ADR-0004, needs an ADR addendum):**
```json
{
  "id": "WHY-0001", "slug": "why-does-the-moon-shine", "category": "space",
  "ageBands": ["5-7","8-10","11-12"], "difficulty": 1,
  "translations": {
    "mk": {"title": "...", "short": "...", "layers": {"5-7":"...","8-10":"...","11-12":"..."},
           "quiz": [], "status": "machine_draft", "reviewer": null, "checkedAt": null},
    "en": {"...": "same shape", "method": "machine"}
  },
  "provenance": {"kind": "rewritten_from_open", "sourceUrl": "...", "sourceId": "js-0001",
                 "licence": "Apache-2.0", "attribution": "...", "retrievedAt": "2026-12-18"},
  "sources": [{"citation": "...", "url": "...", "dateChecked": "..."}],
  "scientificReviewer": null, "safetyReviewer": null,
  "publicationStatus": "draft",
  "image": {"asset": null, "licence": null, "attribution": null}
}
```
Existing F02 already stores translations, status, sources and age layers; **new fields**: `provenance.*`, `scientificReviewer`, `safetyReviewer` (survival topics) and per-image licence (F02-R6). The summary's flat `ageRange [5,8]` and single `answer` do not match the current three-layer model and are not adopted.

**Deliverables list (summary section 8) mapped:** download links (done: in this audit's sources), schemas and samples (section 2), licence assessment (sections 1, 8), age-suitable lists and import-ready JSON (**later task**, after Viktor's legal answers and DP 07), deduplication and QC (plan sections 4-6).
