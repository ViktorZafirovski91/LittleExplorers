# Decision paper C2: bundled font for Cyrillic and Latin (F03-R8, F04)
Status: **Option paper, not a decision.** Decider: Viktor. Date: 2026-12-15. Context: [F03 brief](../../02_FUNCTIONALITY/F03_LANGUAGE_LOCALISATION/FEATURE_MASTER_BRIEF.md) R8 (glyphs ѓ ќ ѕ џ љ њ, fonts bundled so no external requests), [ADR-0007](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) S6 notes (font not picked). Today the app uses the platform default font, which on some Android builds renders Macedonian letters or italic forms poorly.

## Requirements
Full Macedonian Cyrillic plus Latin; licence that allows bundling in a commercial app (SIL Open Font License or Apache 2.0); friendly, legible for ages 5-12; two or three weights; small download; works with Flutter on web later (F01/F05 portal).

## Options
| | A. Noto Sans | B. Nunito | C. Rubik or Comfortaa | D. Platform default (Roboto/system) |
|---|---|---|---|---|
| Licence | OFL | OFL | OFL | Apache 2.0 / system |
| Character | Neutral, very complete | Rounded, friendly, good for kids | Rounded, more playful (Comfortaa is very geometric) | None |
| Macedonian coverage | Designed to cover all Cyrillic; strongest guarantee | Has Cyrillic; check ѓ ќ ѕ џ љ њ in the exact release | Has Cyrillic; same check needed | Varies by device and OS version |
| Reading comfort for early readers | Good | Very good | Rubik good, Comfortaa weaker for long text | Good |
| Size (2-3 weights, subset) | about 300-500 KB | about 150-300 KB | similar | 0 |
| Effort | 0.5 day to bundle, `pubspec` assets, test text-scale | same | same | none |

Caveats common to all: Macedonian uses locale-specific italic letter shapes (б г д п т), so italics should be avoided in kid text or checked on a device; the glyph check must be done on the real font files with a test string, which no one has done yet (to be verified, not assumed). A font licence file must ship in the app's licences page.

## Recommendation
**Option B (Nunito) for headings and body, Noto Sans as the fallback in the font family list** so any missing glyph still renders. Before accepting, run one glyph check of ѓ ќ ѕ џ љ њ in regular, bold and a device screenshot (about 1 hour; part of the device test plan). If Nunito fails the check, use option A.

## What a decision unblocks
Closes F03-R8 font item and the ADR-0007 S6 open item; lets the MK label review and device tests judge final typography; one small developer task (bundle, theme, licence page, widget test with the six letters).

## What we need from Viktor
Choose A, B, C or D, or "recommendation, subject to the glyph check".

**Unverified external facts:** licences, prices, free tiers, language support, package suitability and glyph coverage named in this paper come from general knowledge, not from primary pages checked in this session. Confirm them before deciding.
