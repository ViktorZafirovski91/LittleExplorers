# Content importer (tools only)

Converts **existing, cleared** question datasets into one JSON format. Python 3.9+, standard library only, no network, no AI, nothing is imported into the app.
Plan and licence audit: `docs/02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/CONTENT_ACQUISITION_PLAN.md` and `CONTENT_SOURCES_AUDIT.md`.

## Workflow
1. Put the files you downloaded in `datasets/raw/<source-id>/` (not committed; see `.gitignore`), next to the dataset's licence text or card.
2. `python -m content_import.cli list` shows sources, licence status and expected file names.
3. `python -m content_import.cli run --raw datasets/raw --out output` converts, screens, dedupes, validates and writes:
   - `output/<pack>/questions-<lang>-<type>.json` (pack = `open` or `sharealike`)
   - `output/<pack>/attribution.json`, `output/<pack>/LICENCE.txt` (per-pack licence notice and credits, PR 95 D4), `output/rejected/*.json` (duplicates, invalid), `output/quarantine/*.json` (hold sources)
4. `python -m content_import.cli validate --out output` re-checks any output (exit code 1 on errors).
Run tests: `python -m unittest discover -s tests` (from this folder).

## Rules built in
- Format conversion only: **text is never reworded or translated**. Every record keeps source, original id, URL, licence, attribution, adaptation history, `verified: false`.
- Languages and content types are separate files (`explanatory`, `multiple_choice`, `boolean`).
- Licence status comes from `licences/manifest.json`: `cleared` -> output; `sharealike` -> separate pack; `hold` -> quarantine only; `excluded` -> refused.
- Screening marks records with `flags` (sensitive keywords) for human review; it never deletes or edits text.
- Oak National Academy is **undecided** (PR 95 D5): no Oak source or converter. Do not add one until Viktor decides.
- Founder decisions of 2026-12-23 (PR 95): every record has `ageBand` (null on import: `5-7`, `8-10`, `11-12`; a human assigns one band per record). Macedonian is yes/no only. Share-alike stays in its own pack. Agriculture and survival categories launch together: risky items (fire, knives, wild food, untreated water, medicine) are moved to `output/rejected/unsafe.json`, never rewritten, and `validate` fails if only one of the two categories is present. Each pack gets `release-gates.json` listing open sign-offs (human review of every record, age bands, lawyer for share-alike, named safety reviewer, native Macedonian review). The screen matches word-start stems (plurals and inflections) and only applies to records whose category is `agriculture` or `survival`; no source feeds those categories yet, so nothing is filtered until a category mapping exists. Gate statuses are written as `open` and are a human checklist: nothing in the tools enforces or reads them. `validate` checks agriculture/survival togetherness per pack and language.
- `run` does not clear `--out`: delete old output first, or `validate` will also check stale files.
- Near-duplicate detection is skipped for questions under 5 words (exact matches still removed); open-pack records are deduped first so they win over share-alike ones.
