# Decision paper 06: a friendlier, kid-first UI
Status: **Proposal, not a decision. Docs only, nothing implemented.** Decider: Viktor. Date: 2026-12-18. Context: Viktor saw the app in the web preview and finds it not friendly for children (and parents). Related: [DP 05 illustrations (PR 84)](05_QUESTION_ILLUSTRATIONS.md), [DP-C2 font](DP-C2-font.md), [F04 brief](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md), [ADR-0007](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) (S6 accessibility check still open). Mocks: [mocks.html](06_ui_mocks/mocks.html) / [mocks.png](06_ui_mocks/mocks.png).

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
| **3. Character and illustration** | Mascot, 8 avatars, empty/error states, question hero image slot (DP 05 data model and CDN) | art source, mascot | art: external (weeks, see DP 05); code 3-4 days |
| **4. Delight** | Simple tap and success animations, optional sound with mute, reduce-motion | sound yes/no | 2-3 days |
| **5. Parent room** | Calm parent theme, move report/sources, dashboard polish | none beyond style | 2-3 days |
| **6. Accessibility and device pass** | TalkBack/VoiceOver, text scale 200 percent, contrast, child-height tap test; add to [device test plan](../../05_QUALITY/MOBILE_DEVICE_TEST_PLAN.md) | testers, 3 devices, 2-3 children if possible | 2 days + testing |

Total code about 3-4 weeks of one developer plus the art (the long pole). A first visible improvement (stages 1-2 with emoji avatars and no new art) is realistic in about 1.5 weeks, so the app can look friendlier before commissioned art exists. Risks: art style drift if images arrive piecemeal (fix a one-page style guide first, DP 05); font glyph gaps (DP-C2 check); extra string review; Flutter web preview must be re-checked after each stage. Each stage is a normal PR with QA and review; no backend or schema change except DP 05's media tables.

## 5. How this ties to DP 05 (illustrations, PR 84)
Same art direction document should govern both: palette, character cast, line/shape style, "no text in images", 4:3 hero with a safe centre area. Order: decide the style and mascot here, commission the cast and 20-30 hero images first (a "starter set" covering the demo categories), and let the UI stages 1-2 ship with colour tiles and emoji while art is produced. The question-screen mock reserves the hero slot, and list tiles use a 1:1 crop.

## 6. Questions for Viktor (his decisions; recommendation in brackets)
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

**Unverified:** effort figures, contrast outcomes, font glyph coverage and the Android 48 dp guideline are estimates or general knowledge, not measured in this repo; the mocks use emoji and a fallback font as stand-ins.
