# Content importer (tools only)

Converts **existing, cleared** question datasets into one JSON format. Python 3.9+, standard library only, no network, no AI, nothing is imported into the app.
Plan and licence audit: `docs/02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/CONTENT_ACQUISITION_PLAN.md` and `CONTENT_SOURCES_AUDIT.md`.

## Workflow
1. Put the files you downloaded in `datasets/raw/<source-id>/` (not committed; see `.gitignore`), next to the dataset's licence text or card.
2. `python -m content_import.cli list` shows sources, licence status and expected file names.
3. `python -m content_import.cli run --raw datasets/raw --out output` converts, screens, dedupes, validates and writes:
   - `output/<pack>/questions-<lang>-<type>.json` (pack = `open` or `sharealike`)
   - `output/<pack>/attribution.json`, `output/rejected/*.json` (duplicates, invalid), `output/quarantine/*.json` (hold sources)
4. `python -m content_import.cli validate --out output` re-checks any output (exit code 1 on errors).
Run tests: `python -m unittest discover -s tests` (from this folder).

## Rules built in
- Format conversion only: **text is never reworded or translated**. Every record keeps source, original id, URL, licence, attribution, adaptation history, `verified: false`.
- Languages and content types are separate files (`explanatory`, `multiple_choice`, `boolean`).
- Licence status comes from `licences/manifest.json`: `cleared` -> output; `sharealike` -> separate pack; `hold` -> quarantine only; `excluded` -> refused.
- Screening marks records with `flags` (sensitive keywords) for human review; it never deletes or edits text.
- Oak National Academy converter is **not written yet**: its file format has not been seen. Add it when a sample is attached.
- `run` does not clear `--out`: delete old output first, or `validate` will also check stale files.
- Near-duplicate detection is skipped for questions under 5 words (exact matches still removed); open-pack records are deduped first so they win over share-alike ones.
