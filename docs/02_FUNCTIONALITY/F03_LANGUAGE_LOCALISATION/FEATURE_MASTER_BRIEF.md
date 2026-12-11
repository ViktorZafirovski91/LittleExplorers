# Feature Master Brief — F03 Language Selection and Localisation
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F03 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: plan §3 (language selection), business plan §2/§10, founder requirement "the app should have language selection".

## Purpose and value
Macedonian + English is the product's differentiator and the basis for international expansion. Language is a property of the child profile, not just the device, and adding a language must be data work, not a rewrite.

## Scope / out of scope
**In:** first-launch language picker; per-profile *app language* and *learning language*; bilingual side-by-side view; in-place language switch on a question; fallback labelling; UI string localisation (mobile, web, CMS); Macedonian Cyrillic support (fonts, search); locale-prefixed web URLs.
**Out (MVP):** languages beyond MK/EN, audio narration per language (v1), right-to-left languages (layout must not block them later).

## Actors and permissions
Parent sets language per profile (and parent/portal language); child may switch language on a question within the languages enabled for the profile.

## Main user journeys
1. First launch: pick language (named in its own script) → proceed to onboarding.
2. Parent sets app language and learning language per child; optionally enables bilingual view.
3. Child opens a question, taps the language chip → same question appears in the other language.
4. A question not approved in the chosen language shows in the other language with a label.

## Functional requirements (all Approved)
- **F03-R1** First-launch screen lists supported languages by native name (Македонски, English), pre-selected from device locale, changeable later.
- **F03-R2** Each child profile has `app_locale` and `learning_locale` (defaults equal); parent can change both.
- **F03-R3** Locale resolution order: profile learning language → profile app language → device locale → English.
- **F03-R4** Bilingual view shows the question and explanation in both languages (side by side or toggle).
- **F03-R5** Switching language on a question keeps the child on the same question (stable language-neutral id, F02-R2).
- **F03-R6** If no `approved` translation exists in the chosen language, show the available language with a "not in your language yet" label and log demand; never show unapproved text.
- **F03-R7** All UI strings come from locale resource files (ICU plurals); no hard-coded strings in code (Flutter ARB; Angular i18n/Transloco).
- **F03-R8** Macedonian: fonts support ѓ ќ ѕ џ љ њ; search handles Cyrillic and Latin transliteration (e.g., "zosto" finds "зошто").
- **F03-R9** Web routes carry the locale (`/mk/…`, `/en/…`) with correct `hreflang` for public pages.
- **F03-R10** Layout uses logical start/end (not left/right) so a future RTL language doesn't require redesign.

## Business rules and edge cases
Parent legal/consent pages follow the parent's language. Changing learning language does not reset progress (progress is per question id). Locale codes are BCP-47 (`mk`, `en`).

## Dependencies and data ownership
Depends on F01 (profile fields), F02 (translations and statuses). Used by F04, F05, F07. Owns locale resource files and locale settings.

## Security, privacy, performance
No personal data involved beyond profile language fields. Switching language < 500 ms from local cache (target). Fonts bundled to avoid external requests.

## Acceptance criteria
1. On a fresh install with an MK device locale, the picker is pre-selected to Macedonian; the user can change it.
2. A parent can set different app and learning languages for two profiles; each profile keeps its own.
3. Switching language on a question keeps the same question and progress.
4. With a question approved only in MK, an EN-profile sees it in MK with the label (and no unapproved EN text anywhere).
5. Searching "zosto" returns questions about "зошто".
6. All Macedonian special letters render correctly on a low-end Android device and in the web app.
7. A hard-coded-string scan of the UI code finds none outside resource files.

## Related briefs
F01 Accounts/profiles · F02 Content library · F04 Discovery.

## Open questions
- Third language to validate in interviews (Albanian suggested; unvalidated).
- Should the parent portal/legal text support more languages than the app?
- Bilingual layout design (side by side vs toggle) — needs UX testing.
- Font choice and licence; search transliteration rules for edge letters.

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F03-R1 | In progress (mobile done; web not started) | `mobile/lib/features/language/language_ui.dart`, `mobile/lib/core/locale_store.dart`, `SessionController.chooseLanguage/setAppLanguage` | `mobile/test/features/language_test.dart` |
| F03-R2 | In progress (mobile form existed from F01, defaults now follow chosen language; backend fields exist) | `mobile/lib/features/accounts/profile_screens.dart` | `language_test.dart` (defaults, content language per profile) |
| F03-R3 | In progress (mobile done; web/backend n/a) | `mobile/lib/features/language/locale_resolution.dart` (`resolveLanguage`), `SessionController.contentLanguage` | `language_test.dart` |
| F03-R4 | In progress (mobile: "Both" option on the question screen shows the two versions stacked with one shared level picker; layout decision toggle+stacked still wants UX testing; parent on/off setting built: Settings switch behind the parent PIN, on by default, device-only, hides "Both"; web not started) | `mobile/lib/features/learning/question_screen.dart` (`_QuestionText`), `library.dart` (`versions`), `core/bilingual_store.dart`, `bilingual_scope.dart`, `settings_screen.dart`, `SessionController.bilingualEnabled` | `mobile/test/features/learning/bilingual_test.dart`, `mobile/test/features/bilingual_setting_test.dart` |
| F03-R5 | In progress (mobile: language switch on the question screen swaps text in place, same id, level and favourite kept; only languages with approved text are offered; web not started) | `question_screen.dart`, `library.dart` (`versions`) | `bilingual_test.dart` |
| F03-R6 | In progress (mobile resolver and label only; demand logging needs a backend endpoint, not decided; no content screens yet, F04) | `locale_resolution.dart` (`chooseContentLanguage`), `language_ui.dart` (`NotInYourLanguageLabel`) | `language_test.dart` |
| F03-R7 | In progress (mobile: new strings in ARB; web/CMS not started) | `mobile/lib/l10n/app_*.arb` | scan of `mobile/lib` found no hard-coded UI strings (manual grep) |
| F03-R8 | In progress (search folding done on mobile in F04 S5: Cyrillic and Latin spellings share one skeleton, "zosto" finds "зошто", acceptance 5; font choice and licence still open for the founder, bundled font not added) | `mobile/lib/features/learning/search_fold.dart`, `search_index.dart` | `mobile/test/features/learning/`search_fold_test.dart, search_test.dart |
| F03-R9 | Not started | – | – |
| F03-R10 | In progress (mobile: new code uses `EdgeInsetsDirectional`; existing `EdgeInsets.only(top/bottom)` are direction-neutral) | `language_ui.dart` | manual grep only |
