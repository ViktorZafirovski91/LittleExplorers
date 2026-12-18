# Content sources: licence audit, samples and mapping (DRAFT, docs only)

Date: 2026-12-18. Companion to `CONTENT_GENERATION_PLAN.md`. Nothing here is imported into the app.
Viktor's list of sources (2026-12-18) was checked on dataset cards, repo licence files and site pages. **This is a technical reading of licences, not legal advice; the final call is Viktor's (and a lawyer's), see section 7.**
Method: GitHub repos cloned and counted; Hugging Face (HF) cards and sample files read; Oak licensing page read. Wikipedia/Wikidata licences are from general knowledge (their pages did not load): **verify**. Britannica terms did not load (site blocked): verdict is an assumption.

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

## 7. Questions for Viktor (legal decisions are his)
1. Accept CC BY-SA obligations (OpenTriviaQA, BoolQ-mk, Wikipedia text) for any text copied verbatim, or rewrite everything (recommended: rewrite)?
2. Use Oak National Academy Collection 2 under OGL with per-lesson credit? (clearly commercial-friendly; Collection 1 excluded)
3. Approve the two new categories and the survival safety rules (section 5), including a safety reviewer?
4. Does the lawyer review the licence reading above before any import (recommended before the first batch)?
5. May I ask MadSci/Britannica for written permission, or drop them (recommended: drop)?
6. Allow HF/Wikidata/Oak network access for bulk downloads in a later task (the host allow-list for this session was approved on 2026-12-18)?
7. Provenance fields and credits screen: approve an ADR addendum + small F02/F07 task?
