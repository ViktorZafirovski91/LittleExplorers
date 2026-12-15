# Decision paper C1: translation engines for F02-R4 (back-translation and two-engine checks)
Status: **Option paper, not a decision.** Decider: Viktor. Date: 2026-12-15. Context: [ADR-0002](../ARCHITECTURE_DECISIONS/ADR-0002-free-translation-with-founder-review.md) (free machine draft, licence must allow commercial use, not Meta NLLB), [ADR-0006](../ARCHITECTURE_DECISIONS/ADR-0006-f02-r4-automatic-checks.md) (rule checks built; `back_translation_drift` and `engine_disagreement` reserved, never emitted), [F02 brief](../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md) R3/R4.

## What is being decided
Which engine produces the machine draft (mk to en) and which engines power the two automatic checks. ADR-0006 already has the extension point (a new finding producer), so this choice changes no data model. Source language is Macedonian; the weak direction is en to mk, which only matters for the back-translation check.

## Size estimate (assumption, to be checked against real content)
150-200 questions x roughly 2,000-4,000 characters (title, three levels, quiz) = about 0.3-0.8 million characters per pass. A draft pass plus a back-translation pass is about 0.6-1.6 million characters for the whole MVP library, plus re-runs after each edit. Re-translate only changed fields to keep this low.

## Options
| | A. One cloud engine for draft, a second cloud engine for the checks | B. Cloud engine plus a self-hosted open model | C. Self-hosted only | D. LLM API for the draft, one MT engine for the checks |
|---|---|---|---|---|
| Example | Google Cloud Translation + Azure Translator | Azure or Google + Helsinki-NLP Opus-MT (mk-en, en-mk) | Opus-MT, MADLAD-400 (Apache 2.0) | A general LLM API + one MT engine |
| Cost | Free tiers cover the MVP library if re-runs are limited (see note 1); then about 10-20 USD per million characters | Cloud free tier; self-hosting runs on a small CPU server | Server cost only, no per-character fee | Per-token fee, small at this volume, but a recurring bill |
| Licence risk | Provider terms must allow storing output for commercial use (confirm) | Opus-MT is CC-BY 4.0 (attribution needed); cloud terms as A | Opus-MT CC-BY 4.0; MADLAD-400 Apache 2.0 (large, needs a GPU or slow CPU) | Provider terms (confirm) |
| Quality for mk | Good for en to mk and mk to en on common text | Opus-MT is small and noticeably weaker on mk; useful as an independent second opinion, not as a draft | Weakest of the four for a child-facing draft | Often best fluency, risk of "creative" rewrites; needs strict prompts |
| Independence of the two checks | Two vendors, but both neural and trained on similar data | Genuinely different systems, which is what disagreement checks want | Both open, both weak | One engine disagreeing with its own family is less independent |
| Effort | Low: two HTTP clients behind one `ITranslationEngine` port, keys in secrets, 3-5 days including tests | Medium: plus a model-serving container, 6-9 days | Medium-high, hosting-dependent | Low-medium, prompt and guardrail tuning |
| Privacy | Only question text sent, never child data | Same | Nothing leaves our server | Same as A |

Notes: (1) Published free tiers at the time of writing were about 500,000 characters per month for Google Cloud Translation and about 2 million per month for Azure Translator; DeepL's language list should be checked for Macedonian before it is considered. Prices and tiers change, so confirm on the provider pages before deciding ([Google](https://cloud.google.com/translate/pricing), [Azure](https://azure.microsoft.com/en-us/pricing/details/translator/), [Opus-MT mk-en](https://huggingface.co/Helsinki-NLP/opus-mt-mk-en)). These figures were not verified from the pages in this session. (2) NLLB stays excluded by ADR-0002 (non-commercial licence).

## Recommendation (for Viktor to accept or change)
**Option B, staged.** Start with one cloud engine for the draft (the one whose terms you confirm first), and add Opus-MT as the second, independent engine for the disagreement check. Treat both checks as warnings that need an acknowledgement, exactly like ADR-0006, never as automatic approval. Re-evaluate after the first 20 reviewed questions: if reviewers rarely act on the checks, drop the second engine.

## What a decision unblocks
F02-R4 remaining half (drift and disagreement findings), a machine-draft import step in the CMS, a clear line in the privacy policy about which vendors see question text. It does not affect the app or child data.

## What we need from Viktor
Pick an option (or "A then B"), and confirm the chosen vendor's terms allow commercial storage of output. After that a new ADR (or an ADR-0006 addendum) records it and a developer task is cut.

**Unverified external facts:** licences, prices, free tiers, language support, package suitability and glyph coverage named in this paper come from general knowledge, not from primary pages checked in this session. Confirm them before deciding.
