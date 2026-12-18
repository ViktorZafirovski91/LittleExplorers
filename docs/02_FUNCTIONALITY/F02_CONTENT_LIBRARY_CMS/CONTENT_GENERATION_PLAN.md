# Plan: building the 1000-question library (DRAFT, docs only)

Status: **Draft proposal. Nothing is generated or imported. Do not merge before Viktor decides.**
Requirements live in `FEATURE_MASTER_BRIEF.md` (F02) and `ADR-0004`; the 1000 target and category split are from `docs/WHY_Concept_and_Implementation_Plan.html` (section 3). Not copied here.

## 0. Source material (open point)
Viktor asked to use existing "1000 Why" guides, "the most modern version". **No such guide, book list or question list exists in the repo, the project files or the project chat history searched** (searched: whole repo incl. docs and concept HTML; `/mnt/project-files` incl. `uploads/hearth` (only screenshots); project chat start to 2026-12-10 and all thread titles). Only mention: the concept doc says the idea is inspired by the book "1000 зошто – 1000 затоа" and that its **text, illustrations, cover and branding must not be reused**, with a legal review gate.
This plan therefore works with any source list Viktor names (section 2) and does not depend on a specific book.

## 0b. Update 2026-12-18 (Viktor's answer to D1/D2)
Viktor named the sources and asked for all available questions, plus two new sections (survival without electricity/internet, agriculture). Result: **`CONTENT_SOURCES_AUDIT.md`** (per-source licence verdict, measured samples, category mapping, safety rules, pipeline/credits update, legal questions). Key facts: ScienceQA is NonCommercial (not usable), MadSci/Britannica not reusable, OpenTriviaQA/BoolQ-mk are CC BY-SA (facts and topics, rewritten), jigyasa-simple Apache-2.0 (473 seeds), Oak Collection 2 is OGL with attribution, Wikipedia/Wikidata are the main open fact sources. Realistic: **1000+ topics, not 1000 ready answers**; all answers are rewritten and verified. Raw -> seed -> rewritten pipeline is defined in the audit (section 6).

**Update 2026-12-18 (later): Viktor limits sources to free-to-use ones and will attach the downloads himself by the weekend.** Only Jigyasa, Oak Collection 2 and Wikidata feed seeds; CC BY-SA sources are fact references only; the rest are dropped. See `CONTENT_SOURCES_AUDIT.md` section 0 (including the intake checks). No dataset is fetched by us.

## 1. Principle: topics from guides, wording from us
- A guide supplies **topic and structure only**: question titles as ideas, grouping, age suitability. Titles are rephrased; every answer, quiz and example is newly written for WHY?.
- No copying or close paraphrasing of book text, no copying illustrations. A bare list of question topics is generally not protected as text, but a near-verbatim list of someone's selected and arranged questions can be. **Licence / legal question = Viktor's decision (D1).**
- Each record stores `source_reference` (F02, at least one) pointing to a **factual** source (encyclopaedia, NASA, WHO, museum), never to the guide's text.

## 2. Building the catalogue (the question list)
1. Viktor names the guides/editions to use (D2). Provide as files or titles; I extract **topics only** into a working sheet (`topic_id, category, rough_question_idea, source_guide, age_hint`). Working sheet stays out of the app repo until the licence answer (D1).
2. Fill gaps and dedupe against the target split: Space 120, Animals 180, Human body 120, Nature and Earth 150, History 100, Science 130, Geography 100, Technology 100 (=1000). Target ~1,100 ideas to survive dedupe and rejection.
3. Per topic: child-style question in MK (source language, ADR-0004), slug, tags, age bands, free/premium flag, difficulty 1-3.
4. Gate 1 (Viktor): approve the catalogue sheet by category before any drafting.

## 3. Content shape (per question)
Follows ADR-0004 and DP 07 (PR 86, cumulative layers, **if accepted**; if not, the three independent levels): title, short answer, three age layers (5-7, 8-10, 11-12), learning objective, 1+ source, 1-2 quiz items (multiple choice / true-false), MK first, EN machine-translated per ADR-0002. Reading-level targets per layer enforced by the existing auto-checks (ADR-0006). Illustrations are separate (PR 84).

## 4. Generation pipeline (to CMS import format)
```
catalogue sheet (approved) -> draft (Claude, MK) -> auto-validate -> fact-check pass -> JSON import file
   -> CMS import (status machine_draft, method=machine, author=ai) -> existing review workflow
```
- **Draft:** one batch = one category chunk of 25 topics. Prompt gets topic, age rules, glossary, tone guide, banned-topic list. Output strict JSON per question.
- **Auto-validate (script):** schema, three layers present, length and reading level per band, quiz has exactly one correct option, source present, duplicate/near-duplicate check, banned words, no scary or graphic content, numbers/units against glossary.
- **Fact-check pass:** a second, independent Claude call that sees only the answer and must cite a reputable source and flag any claim it cannot support; disagreement => human review. This reduces, not replaces, human checking.
- **Import:** needs a **new small tool** (no bulk import exists today; staff API is per-record). Proposal: a CLI/endpoint under the staff role that takes the JSON, creates question + MK translation + quiz + sources in `machine_draft`, idempotent by `slug`. This is an implementation task and needs its own work package and, if it adds an endpoint, an ADR addendum (D3).
- **Translation:** existing ADR-0002 flow (engines still an open decision, DP-C1). Drafts stay `machine_draft`; nothing reaches children unapproved.

## 5. Review workflow (nothing auto-publishes)
`machine_draft -> founder_checked -> approved` (ADR-0004). Per batch of 25, in this order:
1. **Child-safety scan** (script + human skim): violence, death, body, religion, politics, fear tone, age appropriateness.
2. **Subject/fact review** against the recorded sources; sensitive categories (human body, history) get extra care.
3. **Native Macedonian language review**: grammar, natural child-friendly wording, science terms. Viktor is the single point of failure (ADR-0002); a native MK reviewer is still awaited from the label-sheet task. Cap weekly hours.
4. **English check** (quick read of flagged texts, per ADR-0002).
5. Approve -> included in next release.
Report error button and the R8 loop stay the safety net after release.

## 6. Quality sampling and metrics
- Gate per batch: reviewer reads **100% of the first 3 batches**, then **all flagged items + 20% random sample**; if the random sample shows >10% needing substantive change, the next batch goes back to 100% and the prompt is fixed first.
- Track per batch: rejection rate, edit rate, review minutes per text, auto-check failures, fact-check disagreements. Stop rule: two batches in a row with edit rate >30% means pause and revise prompts.
- Pilot first: **one category, 25 questions** end to end (Gate 2), then scale.

## 7. Batch plan and release
| Phase | Scope | Gate |
|---|---|---|
| P0 | decisions D1-D3, catalogue sheet | Viktor |
| P1 | import tool + validators | dev, qa, reviewer |
| P2 | pilot 25 Qs (Space) | Viktor/native reviewer verdict |
| P3 | ~150 Qs (MVP target in concept) | capacity-based release |
| P4 | remaining ~850 in ~35 batches of 25, one category at a time | sampling gate each batch |
Release stays **capacity-based**: publish only what reviewers verified; the library can ship at 150 and grow.

## 8. Effort and cost (estimates, not measured)
- **Drafting by Claude:** ~1.5-2k output tokens per question (MK, 3 layers, quiz) plus fact-check and retries => a few million tokens for 1000 questions; likely **tens of dollars** at API pricing (verify current prices). Wall time: hours of compute, spread by batches.
- **Human review is the real cost.** Concept assumes ~2 min per text. 1000 questions x ~6 texts in MK = ~6,000 texts ~ **200 h** at 2 min, plus EN quick read (~100 h). At full depth (fact check) more. This is why section 6 sampling exists. Options: paid native reviewer per approval (concept says none in MVP, Viktor decides), community reviewers for free Premium, or smaller library first.
- Engineering: import tool + validators ~3-5 agent tasks.

## 9. Risks
Hallucinated facts (mitigated: sources, fact-check pass, human review); samey/low-quality MK (native review, style guide + glossary); copyright similarity to the guide (original wording, similarity check against the guide text if licensed copy exists, D1); reviewer bottleneck; child-safety slips (scan + report button).

## 10. Decisions for Viktor
- **D1** (answered 2026-12-18: sources named; remaining legal questions in `CONTENT_SOURCES_AUDIT.md` section 7) Licence/legal: OK to use named guides for topics only? Legal review before marketing the "1000" phrase (existing gate).
- **D2** Which guides/editions/files exactly are "the most modern version"? Provide title/file.
- **D3** Approve building the bulk import tool (staff-only, idempotent, `machine_draft` only).
- **D4** Review capacity: who is the native MK reviewer, hours per week, paid or not?
- **D5** Layers: wait for DP 07 (PR 86) decision before generating (affects every record).
- **D6** Pilot category (proposal: Space).
