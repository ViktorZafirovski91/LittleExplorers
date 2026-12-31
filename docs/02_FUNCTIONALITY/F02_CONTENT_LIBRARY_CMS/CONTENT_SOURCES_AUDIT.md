# Content sources: licence reference

Status: **Reference only (docs).** Technical reading, **not legal advice**. Every licence, version and count below is an **author claim, unverified**: it was taken from dataset cards and repo files as read in December 2026 by earlier drafts, none of it re-checked here, and the importer's `tools/content-import/licences/manifest.json` repeats the same claims. A lawyer must confirm before any release (D4). Plan: [CONTENT_ACQUISITION_PLAN.md](CONTENT_ACQUISITION_PLAN.md).
The earlier audit (3-layer rewrite plan, 1,500-question allocation, AI seed ideas, samples) was superseded by decisions D1-D7 and is **not kept here**; it stays recoverable in git history of PR 87's branch (`pr87src`).

## Per-source table
| Source | Claimed licence (version) | Attribution wording (as in importer manifest) | Obligations if used | Status | Needs a lawyer |
|---|---|---|---|---|---|
| Jigyasa Simple (HF `vrishv/jigyasa-simple`) | Apache-2.0 | "Jigyasa Simple by Vrishvardhan Sharma, Apache-2.0. Answers were written by an AI model and not human-checked." | Keep licence and notice; state changes | Cleared (open pack), unverified | Confirm AI-written answers carry no extra upstream terms |
| OpenTriviaQA (GitHub `uberspot/OpenTriviaQA`) | CC BY-SA **4.0** | "OpenTriviaQA (uberspot and contributors), CC BY-SA 4.0." | Credit, link licence, mark changes, share adaptations under BY-SA 4.0 | Share-alike pack, unverified | Yes (D4); a Hugging Face mirror reportedly says CC BY 4.0, unverified, follow the original |
| BoolQ-MK (HF `LVSTCK/boolq-mk`) | CC BY-SA **3.0** | "BoolQ-MK (LVSTCK), adapted from BoolQ via Aleksa Gordic's Serbian version, CC BY-SA 3.0. Machine translated." | Credit, link, mark changes, share adaptations under BY-SA 3.0 (or a listed compatible licence) | Share-alike pack, unverified | Yes; upstream BoolQ licence chain and machine translation not checked |
| Oak National Academy | OGL v3.0 for Collection 2 only; Collection 1 non-commercial; third-party media separate | not in manifest (D5 undecided) | Per-lesson credit and OGL link | **Out** (D5 open, no email drafted) | If reopened: written permission for a subscription kids' app |
| OpenBookQA-MK (HF `LVSTCK/openbookqa-mk`) | none on card | none | Unknown | **Hold** (D6), quarantine | Only if licence and OpenBookQA upstream are cleared |
| ScienceQA | CC BY-NC-SA 4.0 (HF tag conflicts) | - | Non-commercial | Excluded | No |
| MadSci archive | All rights reserved | - | Permission needed | Excluded | No |
| Britannica | Rights reserved (assumed, terms unread) | - | - | Excluded | No |
| LVSTCK/sft-mk | MIT on card, mixed upstream | - | Upstream terms differ | Excluded | No |
| milanvelinovski/mk-alpaca-cleaned | Apache-2.0 on card, Alpaca upstream unclear | - | - | Excluded | No |
| Wikipedia / Wikibooks / Wikijunior; Wikidata | CC BY-SA (version unverified); Wikidata CC0 (claim) | not in manifest | BY-SA for text; images vary per file | Leads only for agri/survival | Yes if text is copied |
| US government / UK OGL pages | Per page | not in manifest | Per page | Leads only, unchecked | Per item |

## Questions for the lawyer (share-alike pack)
1. **Version difference:** the pack mixes CC BY-SA **3.0** (BoolQ-MK) and **4.0** (OpenTriviaQA). Can one pack carry both, or must they be split per version? May 3.0 and 4.0 content be combined or re-licensed in either direction (we make no claim; the lawyer decides)?
2. **Single database / one release payload vs separate pack:** the CMS stores all text in one database and a release is one signed JSON per language ([ADR-0004](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md)). Does storing or shipping BY-SA records in that database or payload make the whole database, the release payload, or the app an "adaptation" that must be shared? Is a separate release channel or database schema needed, or is a per-record pack flag with its own licence file enough? (Options: [ADR-0015](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0015-text-content-provenance-and-licence-packs.md).)
3. Wording and placement of credits in a children's app (parent-area credits screen, website).
4. Whether yes/no records (facts and a label) are protected adaptations at all.
5. Whether AI-written (Jigyasa) and machine-translated (BoolQ-MK) text changes anyone's rights.
6. Oak, only if D5 reopens: commercial subscription use and credit.
