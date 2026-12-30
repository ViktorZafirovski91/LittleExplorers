# Decision paper 06: a friendlier, kid-first UI

> **Status (2026-12-30): historical option paper.** Viktor chose 'Playful explorer world'; stages 1-3 are merged (PR 91, 93, 97). Font is Nunito with Noto Sans fallback, mascot is a fox (Riki) plus an owl (Mudri) per [FOUNDER_DECISIONS_2026-12-23.md](../../06_PROJECT_TRACKING/FOUNDER_DECISIONS_2026-12-23.md). Open-question and 'nothing implemented' wording below is out of date.
Status: **Proposal, not a decision. Docs only, nothing implemented.** Updated 2026-12-18 with phone, tablet, laptop and PC layouts (section 6) and the child avatar picker (section 7). Decider: Viktor. Date: 2026-12-18. Context: Viktor saw the app in the web preview and finds it not friendly for children (and parents). Related: [DP 05 illustrations (PR 84)](05_QUESTION_ILLUSTRATIONS.md), [DP-C2 font](DP-C2-font.md), [F04 brief](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md), [ADR-0007](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) (S6 accessibility check still open). Mocks: [mocks.html](06_ui_mocks/mocks.html) / [mocks.png](06_ui_mocks/mocks.png).

![mock sketches](06_ui_mocks/mocks.png)

## 1. Why it feels unfriendly today (read from the code and screenshots)
Evidence: `mobile/lib/main.dart:74` is the whole theme (`ThemeData(colorSchemeSeed: Colors.teal, useMaterial3: true)`), so every screen is stock Material 3 with the platform font. Screenshots in the project's `web-preview/` folder.
1. **It looks like an admin app.** One teal tone on a near-white background, outlined buttons, `ListTile` rows with chevrons, 16 px side margins. Nothing says "play" or "wonder".
2. **No images, no character.** The home screen is text only; categories are two grey rows ("Природа / 2 прашања"). The avatar emoji is the only picture. No hero image on a question (DP 05 addresses this).
3. **Small, thin controls.** Outlined pill buttons about 48 px high, 14 px labels, quiz answers as hairline outlines. Fine for adults, weak for a 5-year-old's finger, and nothing is large enough to feel tappable.
4. **Reading text is plain.** Body text is default size and weight; the three age levels look identical, so a 5-year-old gets the same visual density as a 12-year-old.
5. **Feedback is flat.** Quiz answers show a small green check or outline change; no celebration, no encouraging wording, nothing for the child when they finish except a count.
6. **Grown-up things sit in the kid's way.** "Report a problem", "Sources", the lock/settings icons and the language switch share screens with kid content. The profile picker looks like a settings list, with an edit pencil on each row and a FAB "Add child profile" that a child can press.
7. **Parents are served only by default widgets.** The dashboard is functional but undifferentiated; it should feel calm, clear and clearly "adult".
8. **Platform font.** Macedonian glyph quality varies by Android build (see DP-C2).

## 2. Direction: "a bright explorer's world", two rooms
**Two rooms, one app.** *Kids' room* = playful, large, colourful, few choices per screen. *Grown-ups' room* (behind the existing PIN gate: dashboard, settings, profiles, reports, sources) = calm, neutral, information-first. Different look so children know it is not theirs.

| Area | Proposal | Reason |
|---|---|---|
| **Colour** | Warm cream background; 5 bright, friendly accents (sun yellow, sky blue, leaf green, berry pink, grape purple), one colour per category; deep indigo text. Parent room: neutral blue-grey. | Colour-coded categories aid recognition before reading. Text/background pairs must still reach WCAG AA (4.5:1); to be checked with a contrast tool, not assumed. |
| **Type** | Rounded font (Nunito, per DP-C2, subject to the Cyrillic glyph check). Body 18-20 sp for ages 5-7, 16-18 for older bands; headings bold. Avoid italics (Macedonian italic forms). Respect OS text scaling up to 200 percent. | Early readers need larger, rounder letterforms; scaling is an accessibility baseline. |
| **Tap targets** | Min 48 dp (Android guideline), kid primary actions 56-72 dp; spacing 12 dp+; one primary action per screen, large and bottom-reachable. | Small fingers, one-handed use. |
| **Shape** | Big corner radius (20-28), chunky "pressed-button" shadows, cards as tiles not rows. | Reads as toy-like and tappable. |
| **Mascot / characters** | One small recurring cast (an explorer duo or a fox with a friend) that greets, reacts in the quiz and appears on empty/error states. Same cast as the question illustrations (DP 05) and the child avatars (replace the 8 emojis with 8 drawn characters). No text baked into art. | Brand, emotional warmth, consistency. Also solves emoji looking different per device. |
| **Icons** | Large custom or filled-rounded icons with a text label always beside them (never icon alone); category icons illustrated, not Material line icons. | Pre-readers recognise pictures; labels keep it accessible. |
| **Motion** | Short (150-300 ms) bounces on tap, gentle confetti/stars after a correct answer and a finished quiz, mascot blink/wave. Honour the OS "reduce motion" setting. No auto-playing loops, no flashing. | Delight without distraction; the Master Brief excludes complex animation from the MVP, so this stays at simple implicit animations. |
| **Sound** | Optional: soft tap, "correct" chime, "try again" boop, off by default or one-tap mute on the home screen; remembered per device; no voice-over in MVP. Optional later: read-aloud (TTS) for 5-7 band. | Sound helps engagement but surprises in a classroom or at night; default must be quiet. Read-aloud is a separate feature (needs MK voice quality check). |
| **Feedback tone** | Wrong answer: "Almost! Try again" with the right answer revealed after the second try; never red crosses or scores that shame. Result screen: stars, not percentages. | Encouraging for ages 5-12. |
| **Navigation** | Kid home has max 4-6 big tiles; search is a large button; back is a large labelled button; no hidden gestures. | Predictability for young users. |
| **Accessibility** | Contrast AA, text scale to 200 percent without clipping, TalkBack/VoiceOver labels on every tile, never colour alone (icon + text on right/wrong), reduce-motion, large hit areas, no time pressure. | Closes the open ADR-0007 S6 accessibility item (TalkBack not yet run). |
| **Child safety (unchanged)** | No new data collected. Sound/motion settings are stored on the device only. No free-text child input, no external image/font/sound hosts (bundle assets in the app or use our own CDN). | `CLAUDE.md` child-data rule; F01-R4. |

**Parents:** a distinct, calmer theme: neutral palette, standard controls but larger spacing, a "Grown-ups" label chip, plain wording, "Report a problem" and "Sources" moved here (reachable from the question screen through a small "Grown-ups" sheet behind the gate or a clearly small link, to be decided). The parent PIN gate stays as built (F01).

## 3. Screens to change (from `mobile/lib`)
`main.dart` (theme), `accounts/profile_screens.dart` (profile picker), `accounts/child_home_screen.dart` and `learning/learning_screens.dart` (home, categories), `learning/question_screen.dart`, `learning/quiz_screen.dart` (answers, feedback, result), `learning/favorites_screen.dart`, `progress_screen.dart` ("My progress" as stars), `search_screen.dart`, `accounts/auth_screens.dart` (sign-in, parent side), `dashboard/*` (parent theme), `accounts/ui_helpers.dart` (avatars). Strings in `l10n` stay; new strings (encouraging feedback) need MK/EN review like all copy (ADR-0002).

## 4. Staged plan (estimates, one developer; each stage is independently shippable)
| Stage | Content | Needs from Viktor | Effort |
|---|---|---|---|
| **0. Decide** | Answers to the questions below | style, font, mascot, sound | n/a |
| **1. Theme foundation** | Design tokens (colours, radii, spacing), two `ThemeData` (kid/parent), bundled font, text scale test, contrast check, widget tests | font, palette | 2-3 days |
| **2. Kid shell** | Home with category tiles, big buttons, profile picker restyled, quiz tiles and kind feedback, result stars; emoji avatars stay | style | 4-6 days |
| **3. Character and illustration** | Mascot, drawn avatars and the child's own "Pick your explorer" picker (section 7), empty/error states, question hero image slot (DP 05 data model and CDN) | art source, mascot | art: external (weeks, see DP 05); code 3-4 days |
| **4. Delight** | Simple tap and success animations, optional sound with mute, reduce-motion | sound yes/no | 2-3 days |
| **5. Parent room** | Calm parent theme, move report/sources, dashboard polish | none beyond style | 2-3 days |
| **5b. Adaptive layouts** | Breakpoints, centred max width, two-pane tablet layout, desktop top bar, hover and focus states, keyboard support (section 6) | where to ship (Q12-14) | 1.5-2 weeks |
| **6. Accessibility and device pass** | TalkBack/VoiceOver, text scale 200 percent, contrast, child-height tap test, keyboard-only walkthrough on a laptop and a tablet check; add to [device test plan](../../05_QUALITY/MOBILE_DEVICE_TEST_PLAN.md) | testers, 3 devices, 2-3 children if possible | 2 days + testing |

Total code about 4.5-6 weeks of one developer (including section 6) plus the art (the long pole). A first visible improvement (stages 1-2 with emoji avatars and no new art) is realistic in about 1.5 weeks, so the app can look friendlier before commissioned art exists. Risks: art style drift if images arrive piecemeal (fix a one-page style guide first, DP 05); font glyph gaps (DP-C2 check); extra string review; Flutter web preview must be re-checked after each stage. Each stage is a normal PR with QA and review; no backend or schema change except DP 05's media tables.

## 5. How this ties to DP 05 (illustrations, PR 84)
Same art direction document should govern both: palette, character cast, line/shape style, "no text in images", 4:3 hero with a safe centre area. Order: decide the style and mascot here, commission the cast and 20-30 hero images first (a "starter set" covering the demo categories), and let the UI stages 1-2 ship with colour tiles and emoji while art is produced. The question-screen mock reserves the hero slot, and list tiles use a 1:1 crop.

## 6. All screen sizes: phone, tablet, laptop, PC
Viktor's addition (2026-12-18): the UI must be friendly on laptop, PC and tablet too, not only on a phone. The Flutter app can run on larger screens (the web target is proposed in [P1, PR 83](../PROPOSALS/P1_FLUTTER_WEB_TEST_TARGET.md); a tablet is the same Android/iOS app), so the design is **one adaptive app**, not separate designs. Sketches (bottom half of the image): tablet landscape, tablet portrait, desktop.

**Breakpoints** (by window width in logical px, not by device name; follows Material 3 window size classes, general knowledge to be confirmed against current Flutter guidance):

| Class | Width | Typical | Layout |
|---|---|---|---|
| Compact | under 600 | phone | One column, bottom-reachable primary action, 2-column tile grid (as the phone mocks) |
| Medium | 600-839 | tablet portrait, small window | One column, max content width 640, 2-3 column tile grid, larger hero image |
| Expanded | 840-1199 | tablet landscape, small laptop | Two panes: categories on the left, questions or the question text on the right; no stack of full-screen pushes |
| Large | 1200+ | laptop, PC | Top navigation bar, centred content column (max about 960), 4-column tile grid, optional side pane for the question list |

**Rules for every size**
- **Max content width:** body text lines about 60-75 characters (reading comfort); content is centred and never stretches edge to edge; backgrounds and the mascot may fill the space.
- **Scale tap targets with the input, not the screen:** keep 56+ dp tiles on touch devices; on desktop keep the same size (a child may use a touch laptop) but add hover and focus states. Text scale and font size rules from section 2 still apply.
- **Orientation:** tablet works in both; on rotation the same question stays open and scroll position is kept; no layout that only works in one orientation.
- **Resizable windows** (web, desktop, split-screen on Android): the layout re-flows live between classes; no fixed pixel widths. A question screen never needs horizontal scrolling at 200 percent text.
- **Images and hero:** DP 05 already generates 480/800/1200 px derivatives; larger classes use the 800 or 1200 width.
- **Kid vs parent rooms:** on large screens the parent dashboard may use a real two-column layout (children list left, details right), tables for reports; the kid room stays tile-based.

**Mouse and keyboard (laptop, PC, tablets with a keyboard)**
- **Hover:** tiles lift and buttons brighten; cursor changes to a pointer on tappable things. Hover never carries information that touch users cannot get (no hover-only tooltips for essential text).
- **Visible focus:** a thick, high-contrast focus ring (3-4 px, at least 3:1 against its surroundings) on every focusable element, in the kids' and parent rooms; logical Tab order (reading order); Shift+Tab backwards.
- **Keys:** Enter/Space activates, Esc goes back or closes a dialog, arrow keys move between answer tiles and tiles in a grid, `/` jumps to search. Shortcuts are additions, never the only way; no shortcut can trigger anything destructive. The parent PIN gate must be fully keyboard usable.
- **Pointer:** all interactions work with a single click (no drag-only or long-press-only actions); scroll wheel and trackpad scroll everywhere; right-click does nothing special.
- **Screen readers:** semantics and labels as in section 2 (VoiceOver, TalkBack, NVDA/JAWS on desktop). Caution from P1: Flutter web differs in keyboard and accessibility behaviour and cannot stand in for the device accessibility checks.

**Platform scope (to be decided, see questions 12-14):** Flutter makes the larger layouts cheap to build; what is open is *where they ship*. Tablets (Android/iPad) ship with the app. Desktop browsers need a public web build of the child app, which P1 explicitly does **not** propose (P1 is a local test target only) and which touches hosting (DP-03), security (tokens in browser storage) and offline (DP-02). So the proposal designs the layouts now but ships a public web or desktop app only if Viktor decides so.

**Effort (estimates):** an adaptive-layout foundation (a `ScreenClass` helper, a centred max-width wrapper, a two-pane scaffold, a navigation bar variant, focus and hover theming) is about 3-4 days on top of stage 1; applying it screen by screen adds about 0.5-1 day per main screen (home, question, quiz, profiles, favourites, search, dashboard: about 4-5 days); keyboard and focus pass plus tests at 3 window sizes about 2 days. Total about 1.5-2 weeks, done in two places in the plan below.

## 7. Choosing my own character (avatar)
Viktor's addition (2026-12-18): each child must be able to select their own avatar.

**What exists today (read from the repo).** A picker already exists but is grown-up shaped: `ProfileFormScreen` (`profile_screens.dart`) shows 8 emoji `ChoiceChip`s (`avatars` in `models.dart`: fox, owl, bear, cat, dog, panda, lion, frog). The profile stores one short key (`Avatar`, max 32 chars); the server accepts only keys from a configured allowlist (`ProfileEndpoints.cs`, test `Avatar_must_be_one_of_the_allowed_choices`). Emoji look different on every OS, so the "character" is not under our control. The child reaches the picker only through the pencil on the profile list, which in the code does not ask for the PIN; whether a child should be able to edit name, age and language there is a separate question (see below).

**Proposal**
- **Who picks:** the child, from a kid-friendly "Pick your explorer!" screen opened by tapping their own character on the kid home (phone: full-screen sheet; tablet: centred dialog; desktop: dialog with keyboard picking; sketches at the bottom of the image). A parent sees the same picker when creating a profile and can still change it.
- **What a child may change without the PIN:** the avatar only. Name, age band and languages stay in the grown-ups area behind the PIN gate (F01). This means the pencil on the profile list should move behind the gate or be split into "change my character" (kid) and "edit profile" (grown-up). Settling that touches F01 behaviour, so it is a decision for Viktor (question 16).
- **The set:** a curated, drawn set, same cast and style as the mascot and illustrations (DP 05): start with the existing 8 animals redrawn (so existing profiles keep their keys and nothing migrates), grow to 12-16 over time. Diverse, friendly, nothing scary, no real people, no text. Optional "bonus" characters unlocked by finishing quizzes (greyed in the tablet sketch) is a motivation idea, not a requirement; it would need a stored unlock count (child data) so it is off unless Viktor wants it.
- **How it is chosen:** large tiles (min 64 dp, 4 per row on phone, 6-8 on larger screens), live preview on top, selected one marked with a check and a ring (not colour alone), one big "That's me!" button; tap on a tile selects, nothing saves until the button; Esc or Close cancels. A tiny pop animation (respecting reduce-motion).
- **Storage:** unchanged data model: profile field `avatar` = a stable key (for example `fox`), server-validated against the allowlist. New characters are added to the allowlist (config, no schema change, as `varchar(32)` fits) and the artwork ships **inside the app bundle** (SVG or PNG assets, a few KB each), so the picker works offline and loads no external image. Avoid putting avatar art on the CDN or in the content release: avatars are needed at sign-in before any release exists, and app-store builds control the set. Cost: a new character needs an app update; unknown keys from a newer server must fall back to a default character, never crash (client test).
- **Safety (no exceptions):** curated set only. **No photo upload, camera, gallery, drawing or free-text avatar for children.** No profile pictures of real people, no avatar URLs, no external images; matches F01-R4 (a child profile has no photo) and the child-privacy checklist. Avatars are not shown to other users because there are no social features.
- **Parent controls:** the parent can change any child's avatar; and can turn off "child may change own character" in settings if they want (default on) [Viktor to confirm]. Parent PIN is needed for everything except picking from the set.
- **Accessibility:** each tile has a spoken name ("Fox, selected"), a visible focus ring, works with keyboard (arrows, Enter, Esc), size 64 dp, never colour-only selection, names translated to MK and EN (new strings need native review).
- **Tie to PR 84 and the mascot:** the avatars and the mascot are one cast drawn in the same commission; the greeting character on the home screen can be the child's own avatar, with the mascot as guide. This gives the art brief a concrete first deliverable: 8-12 avatar drawings (square, transparent background, readable at 48 px and 120 px).
- **Effort (estimates):** picker screen and tests 2-3 days; moving the profile edit behind the gate or splitting it 1 day (needs F01 decision); asset bundling and fallback 0.5 day; art 8-12 drawings are part of the commission (see DP 05), not code. Fits in stage 3 of the plan, with an emoji-based picker restyle already possible in stage 2.

## 8. Questions for Viktor (his decisions; recommendation in brackets)
1. **Style:** playful bright "explorer world" as sketched [recommended], softer pastel/storybook, or minimal-modern with small touches? Show me an example app or two you like.
2. **Colour:** accept the five-accent palette on cream, or give brand colours/logo if you have them?
3. **Font:** confirm DP-C2 Nunito (with Noto Sans fallback) [recommended].
4. **Mascot:** do you want one? Animal (fox, owl, other), a pair of child explorers, or none? Name and personality? [recommended: one animal plus one friend, matching the existing fox/owl avatars]
5. **Avatars:** keep emoji for now and replace later [recommended] or wait for drawn avatars?
6. **Sound:** none in MVP, optional with mute (default off) [recommended], or on by default?
7. **Read-aloud for ages 5-7:** later feature (needs a Macedonian voice check) or out of scope?
8. **Age-band look:** one look for all bands [recommended], or a younger (5-7) and an older (11-12) variant?
9. **Parent room:** is a separate calm theme right, and should "Report a problem" and "Sources" live behind the gate?
10. **Priority:** do the quick theme (stages 1-2) now while art is commissioned, or hold the UI until art exists?
11. **Review:** can you run the sketches past a few children and parents (or your own) before stage 2?

12. **Where must the larger layouts ship?** Tablets only (same app) [recommended first], or also a public web version for laptops/PCs (needs hosting, DP-03)?
13. **Desktop app or browser?** Browser only, a Windows/Mac desktop app later, or not needed?
14. **Which devices matter most for your first users** (phone, tablet, family laptop)? This sets the order of the stages.
15. **Keyboard shortcuts:** keep to the basic set above [recommended], or none beyond Tab/Enter/Esc?

16. **Child permissions:** may a child change only their avatar without the PIN, with name/age/language behind the PIN [recommended]? This moves or splits the profile edit pencil (today it opens the full form).
17. **Avatar set:** start with the 8 existing animals redrawn [recommended], or a new set? How many at launch (8, 12, 16)?
18. **Unlockable bonus characters** by finishing quizzes: yes or no [recommended: no for now]?
19. **Parent switch** "child can change own character" in settings, default on [recommended]?
20. **Drawn avatars shipped in the app bundle** (needs an app update to add characters) [recommended] or loaded from the server later?

**Unverified:** effort figures, contrast outcomes, font glyph coverage and the Android 48 dp guideline are estimates or general knowledge, not measured in this repo; the mocks use emoji and a fallback font as stand-ins.