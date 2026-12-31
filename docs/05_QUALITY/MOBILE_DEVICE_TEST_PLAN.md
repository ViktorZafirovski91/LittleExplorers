# Mobile device test plan (verification debt)
Status: Draft v1 · 2026-12-15 · Owner: QA / Viktor as tester · Docs only, no decisions settled.

Purpose: nothing has run on a real device yet (widget tests only, see `../06_PROJECT_TRACKING/DEFERRED_AND_POSTPONED.md` section 5). This plan lets one person run every built mobile slice on real phones and record honest results. It **links to** requirements, it does not restate them: F01 `../02_FUNCTIONALITY/F01_ACCOUNTS_PROFILES/FEATURE_MASTER_BRIEF.md`, F03 `../02_FUNCTIONALITY/F03_LANGUAGE_LOCALISATION/FEATURE_MASTER_BRIEF.md`, F04 `../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md` and [ADR-0007](../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md), F05 `../02_FUNCTIONALITY/F05_PARENT_DASHBOARD/MOBILE_SLICE_PLAN.md` and `R5_REPORT_PICKER_PROPOSAL.md`. Checklist sections for release gates live in [RELEASE_QUALITY_CHECKLIST.md](RELEASE_QUALITY_CHECKLIST.md), [CHILD_PRIVACY_CHECKLIST.md](CHILD_PRIVACY_CHECKLIST.md).

Result vocabulary (as in `README.md`): **Pass / Fail / Blocked / Not executed**. Pass needs the actual observation; never mark Pass from reading the code.

## 1. Scope
In: F01 data export and cancel-deletion, sign-up/sign-in/profiles/PIN (the base for everything), F04 browse, read, levels, search, quiz, favourites, progress, daily question, premium lock, F05 dashboard and report picker, F02-R8 reader report button, F03 language picker, language switch, bilingual view and the Settings switch.
Out (not built or decision-blocked, do not test): payments and purchase, release signature verification, offline use beyond the cache behaviour in 4.3, web portal, push, email confirmation deep link, F03-R6 demand logging, font choice.

## 2. Devices and OS versions
Pick the smallest set that covers the risk; record the exact model and OS in the results table.
| ID | Device class | OS | Why | Required |
|---|---|---|---|---|
| A1 | Mid-range Android, 3-4 GB RAM, ~2020-2022 (e.g. Samsung A-series, Redmi Note) | Android 12 or 13 | Master Brief performance target (< 2 s first question) is stated for mid-range Android; TalkBack | Yes |
| A2 | Low-end Android, 2 GB RAM or lower | Android 10 or 11 | Worst case for memory, cache size, Cyrillic rendering | Yes |
| A3 | Current Android flagship or Pixel | Android 14 or 15 | Newest behaviour (back gesture, permissions, edge-to-edge) | Yes |
| A4 | Android tablet (optional) | any | Layout of the three-level and bilingual stacked view | No |
| I1 | iPhone, small screen (SE class) | iOS 15 (project minimum, `IPHONEOS_DEPLOYMENT_TARGET = 15.0`) | Oldest supported iOS, small viewport | Yes if iOS is in scope |
| I2 | Current iPhone | latest iOS | VoiceOver, current behaviour | Yes if iOS is in scope |
Android minimum comes from the Flutter default (`flutter.minSdkVersion`); record the build's actual minimum SDK and drop A2 if it does not install. Test **portrait first**, then rotate once (TC-F04-07). Languages on every device: system language Macedonian once, English once (picker/R3 behaviour differs).

## 3. Prerequisites and build
1. **Build type matters.** Use a **debug or profile** build for the functional runs (section 4): `cd mobile && flutter run --dart-define=API_BASE_URL=http://<LAN address of the backend host>:5000` (physical phone on the same Wi-Fi; `10.0.2.2` is only for the Android emulator). Setup commands: `../../SCAFFOLD.md` steps 1-3.
2. **Release build check (TC-00).** The `INTERNET` permission is now in the main Android manifest (added after this plan's first draft; a Flutter test guards it), but `API_BASE_URL` is still plain `http` (hosting/https is Viktor's open decision); Android release builds block cleartext and iOS App Transport Security blocks `http` by default. Expect a **release** build to still fail network calls to an `http` address on Android (cleartext blocked) and on iOS (ATS) until hosting is decided. Run TC-00 once and report the exact error. **To get a release build working before hosting exists, use a temporary https tunnel: [RELEASE_TESTING_OVER_HTTPS_TUNNEL.md](RELEASE_TESTING_OVER_HTTPS_TUNNEL.md)** (builds with `--dart-define=API_BASE_URL=https://<tunnel>`; no repository change, no hosting decision).
3. Backend and PostgreSQL running, with `Identity__Email__OutboxPath` set so the confirmation/reset emails appear as files; and see step 5 for the profile limit (SCAFFOLD.md and `mobile/test_live/f01_live_test.dart` still mention `DefaultProfileLimit`, which the real entitlement service ignores).
4. **Content:** at least one published release in both `mk` and `en` with: >= 3 categories; >= 12 questions; at least 2 premium (`isFree=false`) and 10 free; at least one question approved in `mk` only (for fallback), one in both; at least one with a quiz of each type (multiple choice, true/false); one with sources. Publish through the CMS (see `docs/02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/`).
5. **Premium state and profile limit.** With a database connection string the real entitlement service is active (ADR-0009): `Identity__DefaultProfileLimit` and `Learning:AllPremiumOpen` are then ignored (they only work on the stub, without a connection). Free allows **1 profile**, so account B needs a **Family** plan (4 profiles; Premium also allows only 1), given by an **Admin grant** (`POST /api/v1/billing/admin/families/{familyId}/grants`, F06-R9, expiry required). A Family or Premium grant unlocks premium content in TC-F04-10 and revoke it to re-lock. Alternatively run the backend without a connection string and use the stub flags. Default is "free". Keep premium off for the lock tests (TC-F04-09) and unlock only for TC-F04-10. Staff accounts get no special access.
6. Test accounts: A = fresh account (never used), B = account with two child profiles (one 6-8, one 9-12). Use nicknames, never real child names (child privacy rule in `CLAUDE.md`).
7. Tools: phone screen recording, `adb logcat` / Xcode console for crashes, a way to toggle airplane mode, a stopwatch or screen recording with timer for TC-PERF.

## 4. Test cases
Format: steps, then expected. "MK/EN" means check once in each app language.

### 4.0 Build sanity
| ID | Steps | Expected |
|---|---|---|
| TC-00 | Build and install a **release** build (`flutter build apk --release` / iOS release); for an https address see [the tunnel guide](RELEASE_TESTING_OVER_HTTPS_TUNNEL.md). Launch, register or sign in. | Record result. Known risk: no network from the app (see section 3.2). Report exact error. Not a pass until sign-in works. |
| TC-01 | Install debug/profile build. Cold start 3 times. | App opens to the sign-in or language picker, no crash, no red error screen, app title "WHY?" shown. |

### 4.1 Base flows (F01 account, profiles, PIN, language picker F03-R1/R2)
| ID | Steps | Expected |
|---|---|---|
| TC-F01-01 | First launch with system language Macedonian, no account. | Language picker "Choose your language" / MK equivalent shown, `Македонски` and `English` selectable, Continue works, choice remembered after app restart. |
| TC-F01-02 | Register account A: email, password < 10 chars. | Password help text shown, not accepted. |
| TC-F01-03 | Register with a valid password, terms box **not** ticked. | "Please accept the terms to continue." |
| TC-F01-04 | Register with terms ticked. Open the backend outbox file, copy account ID and code, confirm in the app. | "Almost there" screen, then "Email confirmed". Wrong code gives "That code didn't work." |
| TC-F01-05 | Sign in with the confirmed account. First time: create the parent PIN (4 digits). | PIN prompt appears; non-4-digit refused; after creation the profile list "Who is playing?" opens. |
| TC-F01-06 | Add a child profile: nickname, avatar, age band, learning language. Add a second until the limit. | Profile appears; at the limit "Your plan has reached its limit of child profiles." is shown; no crash. |
| TC-F01-07 | Edit, then delete a profile (confirm dialog). | Changes kept; delete asks to confirm; list updates. |
| TC-F01-08 | Parent gate: from child home tap "Parent area"; enter wrong PIN 3-5 times. | "Wrong PIN."; after repeated failures "Too many tries" lock message; correct PIN works after the wait. |
| TC-F01-09 | Forgot password: request reset, use code from outbox, set a new password, sign in. | "If an account exists, we sent an email." then "Password changed". |
| TC-F01-10 | Kill the app while signed in, reopen. Then toggle airplane mode and reopen. | Session persists; with no network a clear "Can't reach the server" style message, no endless spinner or crash. |
| TC-F01-11 | Sign out, sign in on the second device with the same account. | Profiles identical on both devices. |

### 4.2 F01 export and cancel-deletion (R6, PR 32)
| ID | Steps | Expected |
|---|---|---|
| TC-F01-12 | Settings (via PIN) -> "Export family data" -> "Prepare export". | Readable text with account, child profiles, consent records; no password or tokens; large export scrolls. MK/EN. |
| TC-F01-13 | Tap "Copy to clipboard"; paste into a notes app. | "Copied."; pasted text matches the screen; no real child name present beyond the nickname. |
| TC-F01-14 | Export with network off. | Error with "Try again"; Try again works when the network returns. |
| TC-F01-15 | Settings -> "Delete account": wrong password, then correct password. | "Incorrect password." then deletion-requested message; signed out or kept per behaviour; message mentions 30 days. |
| TC-F01-16 | Sign in again, Settings -> "Cancel account deletion". | "Done. If a deletion was pending, it is cancelled and your account stays." Account still works after restart. The button is shown only while a deletion is pending (with the scheduled date); after cancelling it disappears. If it is missing right after a request, check the server is reachable (it is hidden when the status call fails). |
| TC-F01-17 | With no deletion pending, tap "Cancel account deletion". | Same neutral message, no error, no state change. |

### 4.3 F04 browse, read, levels, locks (S1, S2)
| ID | Steps | Expected |
|---|---|---|
| TC-F04-01 | Fresh install, signed in, **network on**; open a child profile. | "What do you want to explore?" lists categories with question counts; loads within the time in TC-PERF. |
| TC-F04-02 | Fresh install, signed in, **network off**, never loaded. | "Connect to the internet once so the questions can load." with Try again; no crash. |
| TC-F04-03 | After a good load, enable airplane mode, force-close, reopen, open a category and a question. | Cached content works; no error. |
| TC-F04-04 | Open a category, open a question. Read the three levels with the level picker (age bands). | Each level shows different text; default level matches the child's age band; "What you will learn" and "Where this comes from" present when data exists; switching level does not lose scroll position badly or crash. |
| TC-F04-05 | Open a question that exists only in the other language. | Text shown with the label "Shown in <language>." (F03 fallback). |
| TC-F04-06 | "More to explore" related questions: tap one, then back. | Opens the related question; back returns to the previous one. |
| TC-F04-07 | Rotate the phone on category list, question and quiz. | Layout adapts, no overflow stripes, no lost state. |
| TC-F04-08 | Increase system font size to maximum and display size large. | Text readable, no clipped buttons, level picker still operable (also section 6). |
| TC-F04-09 | **Premium off.** Find a premium question in a category. | Shown as locked: title only, no answer text; tapping gives "Premium question ... Ask a grown-up" dialog; no purchase button or link anywhere in the child area; TalkBack/VoiceOver reads "<title>, locked". |
| TC-F04-10 | Unlock premium (Admin grant, or the stub flag if running without a database), pull/refresh content in the app. | The previously locked questions open and show full text. Revoking the grant (or flag) re-locks them after refresh. |
| TC-F04-11 | Publish a new release in the CMS while the app is open; reopen the app. | New version picked up (cache replaced), no stale mix; the old version is never re-adopted. |

### 4.4 F04 search (S5)
| ID | Steps | Expected |
|---|---|---|
| TC-F04-12 | Open search, type a Cyrillic word that is in a title, then the Latin spelling (e.g. "zosto" for "зошто"). | Both find the same questions; typing is smooth (no lag per keystroke). |
| TC-F04-13 | Type nonsense. | "No questions found. Try another word." |
| TC-F04-14 | Search for a word that matches a locked premium question (premium off). | Result shown by title only, locked; opening shows the premium dialog. |
| TC-F04-15 | Clear the field; close and reopen search. | "Clear" works; there are **no recent searches** stored (by design). |
| TC-F04-16 | Cyrillic rendering check: read MK text with letters ѓ ќ љ њ џ ѕ ј on every device. | All glyphs render, none as boxes/tofu. Record device (font decision is open; this is evidence for it). |

### 4.5 F04 quiz, favourites, progress, daily question (S3, S4)
| ID | Steps | Expected |
|---|---|---|
| TC-F04-17 | "Try a quiz" on a multiple-choice question: pick wrong, then next one right. | Immediate feedback ("Not quite. The right answer is ..." / "That's right!"); "Question x of y"; Next / "See how I did". |
| TC-F04-18 | Finish the quiz. | "You got x of y right."; no pass/fail wording; "Try again" and "Back to the question" work; retake allowed any number of times. |
| TC-F04-19 | True/false quiz question. | Two choices, feedback as above. |
| TC-F04-20 | Back out in the middle of a quiz. | No crash; returning to the question works; the unfinished quiz is not counted as finished in progress. |
| TC-F04-21 | Tap the heart on a question; open "My favourites"; remove it. | Added and removed; list updates; survives restart; offline tap gives "That didn't work. Check your internet and try again." (no silent loss). |
| TC-F04-22 | Add favourites until the limit (the limit is 500, `Learning:MaxFavoritesPerProfile`; lower it in backend config to test, otherwise mark N/A) | "You have a lot of favourites already. Remove one to add another." (optional, mark N/A if the limit is impractical to reach by hand). |
| TC-F04-23 | Progress screen after exploring 3 questions in 2 categories and finishing 1 quiz twice. | "Questions explored", "Quizzes finished", "Categories explored", "Favourites" counts match what you did; "By category x of y"; "Best: x of y - Last: x of y" correct. A brand new profile shows "Nothing here yet". |
| TC-F04-24 | "Question of the day" card on the category list. | Shown, opens a real question; the same one all day, a different one the next day (check next day or change device date). |
| TC-F04-25 | Two profiles on one phone: explore as profile 1, switch to profile 2. | Progress, favourites and the queue are separate per profile; no cross-leak. |
| TC-F04-26 | Do activity with network off, then turn it on and open the app. | Activity is queued and sent later once (no duplicates in progress counts), no crash; confirm with the dashboard (4.6). |
| TC-F04-27 | Delete a profile that has queued unsent activity, then go online. | Nothing from the deleted profile is sent or reappears; no error screen. |
| TC-F04-28 | Privacy: with a proxy or `adb` network capture while searching, quizzing, reading. | No search text, no child name, no free text, no location in any request; events carry only ids and closed fields (see `CHILD_PRIVACY_CHECKLIST.md`). Mark Not executed if no capture tool. |

### 4.6 F05 parent dashboard and report picker (M1, M2)
The web portal dashboard is not a device test: it is covered by `mobile/test/portal/portal_dashboard_test.dart` and `scripts/web_portal_e2e.js` (see ADR-0014 notes); browsers other than Chromium are not yet checked.
| ID | Steps | Expected |
|---|---|---|
| TC-F05-01 | From the profile list tap the dashboard icon; enter the PIN. | Parent gate first; wrong PIN blocks; the dashboard "Family dashboard" opens only after a correct PIN. A child cannot reach it without the PIN. |
| TC-F05-02 | Account B with two profiles, activity in each (use TC-F04-23 data). | One card per child: explored, quizzes, categories, last activity; counts match what was done. |
| TC-F05-03 | Switch the period 7 days / 30 days / All time. | Counts update; "Nothing explored in this period." for an empty period; no crash. |
| TC-F05-04 | Recent favourites and recent quizzes lists. | Match actual favourites and quiz scores ("x of y"); empty states "No favourites yet." and "No quizzes in this period." |
| TC-F05-05 | Last activity after only a quiz (no question opened). | Shows the quiz time, not "No activity yet." (PR 66 fix). |
| TC-F05-06 | New profile with no activity. | "No activity yet." and zeros, no error. |
| TC-F05-07 | Dashboard with network off. | "This child's activity could not be loaded." per child, rest of the screen works. |
| TC-F05-08 | Edit profile / language from the dashboard; "Account settings and deletion" button; "Export" from the dashboard. | Each reaches its screen within 3 taps from the dashboard; changes saved; no second PIN prompt required inside the same visit (note behaviour). |
| TC-F05-09 | Report picker: tap "Report a problem with a question" on a child's card. | List of the questions that child opened, newest first, "Last opened: <date>", locked premium not listed, search field "Search opened questions". |
| TC-F05-10 | Pick a question, choose a reason. | Six fixed reasons, no free-text field, "Thank you! We will have a look."; picker row marked "Reported" for this visit (resets when leaving, by design). |
| TC-F05-11 | Report with network off, and the 11th+ report in a short time. | Failure message "That didn't work..."; rate limit "You have sent a lot of reports. Please try again later." |
| TC-F05-12 | Child with no opened question. | "Nothing to report yet: this child has not opened a question." |
| TC-F05-13 | Check the CMS report inbox after TC-F05-10. | The report shows code, reason and language only; no child, family, account or note data. |

### 4.7 F02-R8 reader report button (child area)
| ID | Steps | Expected |
|---|---|---|
| TC-R8-01 | On a question screen, tap "Report a problem"; pick each of the six reasons over several runs. | Dialog "What is wrong?" with six reasons; sent confirmation; nothing typed; second report on the same question handled without crash. |
| TC-R8-02 | Same with network off. | Failure message, dialog can be retried or closed. |
| TC-R8-03 | Read the MK labels of all six reasons. | Native speaker confirms wording is natural and correct. Verification debt. |

### 4.8 F03 language, bilingual view, Settings switch (R4, R5)
| ID | Steps | Expected |
|---|---|---|
| TC-F03-01 | Change app language and a child's learning language (Settings/profile edit). | UI labels switch immediately; question text follows the learning language; setting survives restart. |
| TC-F03-02 | On a question approved in both languages, use the language switch (learning language / other language / "Both"). | Same question id, same level and same favourite state after switching; only languages with approved text are offered. |
| TC-F03-03 | Choose "Both". | Two stacked versions of the text with **one** level picker; both stay in sync when the level changes; readable on the small phone (A2, I1). Record opinion on layout (UX testing is open). |
| TC-F03-04 | Quiz in Both mode and in the other language. | Quiz works, feedback in the shown language; no mixed or empty options. |
| TC-F03-05 | Settings (PIN) -> "Show both languages" **off**. Open a question. | "Both" option is gone; single-language switch still works. Turn it on: "Both" is back. |
| TC-F03-06 | Restart the app and use a second profile after toggling the switch. | The setting stays (device-wide, not per profile, by assumption); it is never sent to the server (optional network check). |
| TC-F03-07 | Fallback label in Both mode for an mk-only question. | "Shown in ..." label shown once and understandable; no blank second column. |
| TC-F03-08 | MK UI labels on all screens above. | Native speaker check of every Macedonian string; list wrong ones with screen name. |

## 5. Performance and stability
| ID | Steps | Expected |
|---|---|---|
| TC-PERF-01 | On A1 and A2, profile build, warm cache: from tapping a question in the list, measure until the text is readable (screen recording at 60 fps, count frames). 5 runs. | Median < 2 s (Master Brief target). Report median and worst of 5. |
| TC-PERF-02 | Cold start to category list, cached content, 3 runs. | Record the time; no target set, used as a baseline. |
| TC-PERF-03 | Search typing with a 100+ question release (larger release if available). | No visible lag; no dropped-frame jank while typing. |
| TC-PERF-04 | Use the app 15 minutes (browse, search, quiz, favourite, dashboard) without a crash; check memory in Android Studio/Xcode if available. | No crash, no ANR, no growing memory trend. Crash-free target 99.5% is measured later with real traffic, not here. |
| TC-PERF-05 | Cached release disk size. | Record the cache size on disk for the test release; the release download for 1,500 questions should stay < 8 MB (S6 tripwire). |
| TC-PERF-06 | Interruptions: background the app 5 min, incoming call, lock screen, low battery mode, switch Wi-Fi to mobile data. | App resumes in the same place or a sensible one; no crash; requests resume. |

## 6. Accessibility basics (ADR-0007 S6 open item)
| ID | Steps | Expected |
|---|---|---|
| TC-A11Y-01 | TalkBack (A1) and VoiceOver (I2): sign in, pick a profile, open a question, change the level, favourite, take a quiz, open search. | Every control has a spoken name (icon buttons use tooltips), focus order is logical, selected level and quiz feedback are announced, locked items read "<title>, locked". |
| TC-A11Y-05 | TalkBack (A1): parent area, dashboard (F05). Swipe through a child card; switch 7 / 30 / all days. | Each line is read on its own (name and age, last activity, each number as "<label>: <n>", favourites, quizzes "<title>, x of y"); the period switch is announced once as one line (period plus each child's numbers), not once per card. |
| TC-A11Y-02 | System font size maximum, bold text on, display size large. | No clipped or overlapping text; buttons still tappable. |
| TC-A11Y-03 | Touch targets: heart, level segments, quiz answers, avatar choices. | Comfortable for a child's finger (>= 44-48 dp, judge visually); list any too small. |
| TC-A11Y-04 | Colour contrast in sunlight and dark mode / high contrast. | Text and quiz right/wrong are distinguishable without colour alone. |

## 7. Execution notes
- Run order: TC-00, 4.1, 4.3, 4.4, 4.5, 4.8, 4.6, 4.7, 4.2, 5, 6. Reuse the same accounts; keep screen recordings of every Fail.
- A Fail is a defect: file it as `Dxx` with device, OS, build, steps, expected, actual and a recording; do not fix inside the test run. Severity on the `code-review` scale.
- Anything not run is **Not executed** with the reason (no device, no iOS, no capture tool). Do not leave blanks.
- No real child data: nicknames only, test email addresses only. Do not paste real tokens or passwords into reports.

## 8. Results table (copy per device and fill in)
Tester: ______  Date: ______  Device: ______  OS: ______  Build (commit, type, `API_BASE_URL`): ______  Language(s): ______

| Test | Result (Pass / Fail / Blocked / Not executed) | Notes, defect id, recording |
|---|---|---|
| TC-00 | | |
| TC-01 | | |
| TC-F01-01 .. TC-F01-11 | | one row per case when filling in |
| TC-F01-12 .. TC-F01-17 | | |
| TC-F04-01 .. TC-F04-11 | | |
| TC-F04-12 .. TC-F04-16 | | |
| TC-F04-17 .. TC-F04-28 | | |
| TC-F05-01 .. TC-F05-13 | | |
| TC-R8-01 .. TC-R8-03 | | |
| TC-F03-01 .. TC-F03-08 | | |
| TC-PERF-01 median / worst (s) | | |
| TC-PERF-02 .. TC-PERF-06 | | |
| TC-A11Y-01 .. TC-A11Y-04 | | |

Summary per device: passed ___ / failed ___ / blocked ___ / not executed ___. Defects opened: ______. Go/no-go for the next step (beta preparation): ______ (decision by Viktor).

## 9. What this plan closes
Executing it and recording the results allows removing the "no device has run the Flutter UI" line from `CURRENT_STATUS.md` and the first two bullets of section 5 in `DEFERRED_AND_POSTPONED.md` (performance < 2 s on mid-range Android, accessibility pass, Macedonian label check), once results are recorded in `docs/05_QUALITY/` or a QA report and linked from there. It does not settle any open decision; results on Cyrillic rendering (TC-F04-16) and layout (TC-F03-03) are evidence for the font and bilingual-layout decisions, which stay Viktor's.
