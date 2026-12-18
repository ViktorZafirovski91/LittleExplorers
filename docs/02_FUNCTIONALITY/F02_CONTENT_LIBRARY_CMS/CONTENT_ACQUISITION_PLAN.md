# Plan: €0 content library from existing records (DRAFT, docs only)

Status: **Draft proposal. Nothing is downloaded, generated or imported into the app. Do not merge before Viktor decides.**
Supersedes the earlier "generate and rewrite" plan (history in git). Source licences and samples: `CONTENT_SOURCES_AUDIT.md`. Importer tooling: separate PR (`tools/content-import/`, tools only).

## 1. Viktor's rules (2026-12-18)
1. Only **existing** questions and answers from cleared, free sources. **No AI-generated content, no paid translation, €0.**
2. Only sources that are free to use; Viktor downloads the files himself (by the weekend) and attaches them. We do not fetch datasets.
3. Keep **languages in separate files** and **content types separate** (explanatory, multiple_choice, boolean); never pretend they are equivalent.
4. Every record keeps source dataset, original id, URL, licence and attribution, adaptation history, and `verified: false` until a human checks it.

## 2. What this changes
- Dropped: "write newly worded answers" and the AI draft / AI fact-check pipeline. Records are imported **as published**, converted only in format (and category mapping), never reworded.
- Consequence: BY-SA text is then copied **verbatim**, so share-alike duties apply to that content (section 5, Viktor's legal decision).
- Consequence: the app's current model (three age layers per question, ADR-0004, DP 07) does not fit existing single-answer records. Needs a decision (D2).

## 3. Checks of the pasted €0 plan against the audit
| Claim | Finding |
|---|---|
| Jigyasa Simple: 473, Apache-2.0, commercial OK | **Verified** (card, metadata). **But the answers were written by an AI model** (Gemma) with automatic checks only (card). That conflicts with "no AI-generated content" (D1). |
| OpenTriviaQA 49.6K, "commercial use permitted" | Count 49,716 and licence CC BY-SA 4.0 **verified in the original repo**. The pasted note that a Hugging Face mirror says CC BY 4.0 is **unverified** (not fetched); follow the original. Dataset id `kth8/OpenTriviaQA` and its category names are **unverified**; the original repo's categories are `animals, for-kids, general, geography, science-technology` (no "nature"). |
| BoolQ-MK 3,270, CC BY-SA 3.0 | **Verified** (card). Test split only, passages from Wikipedia, **machine-translated by Google** (conflicts with "no AI/machine translation" in spirit, D1). Label meaning is not documented on the card (samples suggest 1 = yes). |
| OpenBookQA-MK 500, licence unclear | **Verified: no licence** on the card. Sample text is poor (broken placeholders). **On hold, not in any release.** |
| Oak: OGL v3.0, commercial use allowed, API + bulk | **Verified** on Oak's licensing page for **Collection 2** only (published after 1 Sep 2022); Collection 1 is non-commercial; third-party images/videos excluded. API key and file format **not seen yet**. |
| "Oak provides quiz questions, misconceptions, explanations" | Plausible, **unverified until files arrive**. |
| "Verified fields id, question, answer, topic" (Jigyasa) | **Verified.** |
| Fix list "Wikidata CC0" | Unchanged: unverified here (page did not load). |

## 4. What each language can realistically reach
Raw dataset size is not usable size. Estimates below are **not measured** unless stated.
| Language / type | Source | Raw | Realistic usable |
|---|---|---|---|
| EN explanatory | Jigyasa Simple | 473 (measured) | ~400 after dedupe and a child-safety read (mostly physics 215, chemistry 120, biology 87) |
| EN explanatory + quiz | Oak Collection 2 | unknown | unknown until files arrive; likely curriculum-style lessons and multiple-choice quizzes, not "why" Q&A |
| EN multiple choice | OpenTriviaQA (BY-SA) | 49,716 (measured), five relevant categories ~7,100 | ~300-600 child-suitable (most is pop-culture trivia); only if Viktor accepts BY-SA |
| MK boolean | BoolQ-MK (BY-SA) | 3,270 | likely a few hundred child-suitable (many topics are adult: tax, TV); not measured |
| MK multiple choice | OpenBookQA-MK | 500 | **0 until licence cleared** |
| MK explanatory | **none** | 0 | **0** |
So: **English can reach roughly 700-1,000 mixed records (explanatory ≤ ~400-800 depending on Oak); Macedonian explanatory stays at 0; Macedonian boolean a few hundred at best.** The "1,000 per language" target is not supported by free existing content. Different content types and languages must not be added together to claim 1,000 bilingual questions. Options in D3.

## 5. Licensing consequences (decisions for Viktor, section 9)
- **Open pack** (Apache-2.0, OGL, CC0): ship with attribution; no share-alike.
- **Share-alike pack** (CC BY-SA 4.0/3.0: OpenTriviaQA, BoolQ-MK, any Wikipedia text): kept as a **separate content package with its own licence file and attribution**; the app shows credits per pack. Whether embedding this package in a proprietary app/backend triggers share-alike on more than the package itself is a **lawyer question**; the safe design isolates it.
- **Hold**: OpenBookQA-MK; **excluded**: ScienceQA, MadSci, Britannica, SFT, Alpaca-MK.

## 6. Survival without electricity/internet and agriculture, with no AI writing
No dataset in the list covers these. Existing human-written, free sources to evaluate (**all are unverified leads: check licence and file format first**):
- **Oak Collection 2** lessons and quizzes (geography, science, design and technology; farming, food, water, materials topics). OGL, credit per lesson.
- **Wikipedia / Wikibooks / Wikijunior** (CC BY-SA, share-alike pack): kid-oriented pages on agriculture, crops, water, navigation, preserving food.
- **US government public-domain publications** (USDA, extension services, emergency-preparedness sites): usually public domain, but each item must be checked; some are written for adults.
- **UK government pages under OGL** (e.g. farming/food education pages): licence per page.
- **Avoid**: FAO documents (often CC BY-NC-SA, non-commercial), Boy-Scout-style old handbooks (public domain but outdated and unsafe for children).
Method: select existing passages, keep them unmodified with attribution, attach as **explanatory** records (title taken from the source heading, no invented question text). Child-safety rules in audit section 5 apply: items with fire, knives, wild food, untreated water or medical advice are excluded rather than rewritten; safety reviewer signs off. Expect **a few dozen** records per topic, not hundreds.

## 7. Pipeline (all local, free, no AI)
`attached raw files -> intake check (licence file, checksum, manifest) -> converters (format only) -> dedupe -> screen (keyword flags, never rewrite) -> validate -> export JSON per language and type -> human review (verified:false -> true) -> CMS import (later task)`
Importer: `tools/content-import/` (separate PR): per-dataset converters, JSON schema, licence manifest, dedupe, screening, validation, attribution export. Hold/excluded sources go to a quarantine folder, never to output.
Output layout: `output/<pack>/questions-<lang>-<type>.json` plus `attribution.json`.

## 8. Review
Existing text still needs people: child-safety read, fact check (esp. Jigyasa's AI answers), Macedonian language read (machine-translated BoolQ-MK). Sampling: read all of the first 100 per source, then flagged items plus 20%. Hours cannot be estimated until counts are known (about 1-2 minutes per record).

## 9. Decisions for Viktor
- **D1** Jigyasa answers are AI-written and BoolQ-MK is machine-translated. Does "no AI-generated content" mean we only add none ourselves (then they stay in), or exclude those too (then English explanatory drops to ~0 plus Oak)?
- **D2** How should single-answer records fit the model: one layer shown to all ages, or map to a band; and where DP 07 stands (PR 86).
- **D3** What to do about the Macedonian gap: ship MK as UI plus a boolean pack only; hand-written original content (is human writing allowed?); or recruit a native contributor/community translators for Jigyasa/Oak (conflicts with "no translation"?).
- **D4** BY-SA: accept a separate share-alike pack, and approve a lawyer review before first release.
- **D5** Oak: approve credit per lesson, and email to Oak asking about commercial subscription use via API (I can draft).
- **D6** OpenBookQA-MK stays on hold unless OpenBookQA/translation rights are confirmed.
- **D7** Two new categories (survival, agriculture) and safety rules (audit section 5); safety reviewer.
