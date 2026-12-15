# Macedonian label review (for a native speaker)

Status: waiting for a reviewer. Nothing here changes any translation; corrections come back as a list and are applied in a separate change.

**Sheet:** [MK_LABEL_REVIEW_SHEET.csv](MK_LABEL_REVIEW_SHEET.csv), 170 rows: 168 mobile app labels plus the 2 Macedonian defaults in the CMS (the CMS screens themselves are English only). Open it in Excel or Google Sheets (UTF-8, Cyrillic shows correctly).

## Instructions for the reviewer
1. Read each row as a child or parent using the app would. The app is for children aged about 4-12 and their parents; parent-only screens (settings, dashboard, account deletion, export) address adults.
2. For every row fill **Verdict**: `OK`, `Change` or `Unsure`. If `Change` or `Unsure`, write the wording you would use in **Correction and comment**, and why if it is not obvious.
3. Check: correct spelling and grammar (standard Macedonian, not a literal translation of the English); natural, friendly tone; the same word for the same thing everywhere (profile, question, quiz, favourites, parent); text fits on a phone button (short is better); nothing sounds scolding to a child.
4. Words in `{curly braces}` (column "Keep unchanged in text") are filled in by the app (a name, a number). Keep them exactly as written; you may move them within the sentence. Plural rows use ICU form such as `{count, plural, =1{...} other{...}}`; keep that structure and give each form.
5. Key names (`mobile:...`) are internal. Do not edit them or the English column. If a row's English looks wrong, say so in the comment.
6. Return the sheet to Viktor. Whoever applies the corrections edits `mobile/lib/l10n/app_mk.arb`, runs the Flutter tests, and can re-generate a fresh sheet with `python3 scripts/gen_mk_label_review.py`; the script refuses to overwrite a sheet that holds verdicts, so archive the completed sheet first (for example in `docs/05_QUALITY/MK_LABEL_REVIEW/completed/`).

## Reviewer details to record (once, when done)
Reviewer name or role: ____ · Date: ____ · Dialect or register notes: ____

## Scope notes
- Source: `mobile/lib/l10n/app_mk.arb` (168 keys, all with an English counterpart in `app_en.arb`) and the true/false defaults in `web/projects/cms/src/app/pages/translation-panel.component.ts`.
- Not included: question and answer content (reviewed through the CMS translation workflow, ADR-0004), legal text (terms, privacy policy) and any translation-engine output. Which engines to use is Viktor's open decision and is not touched here.
- Labels marked in CURRENT_STATUS as needing a native check (report button, bilingual view) are part of this sheet.
