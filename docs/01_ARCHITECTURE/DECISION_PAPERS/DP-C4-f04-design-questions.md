# Decision paper C4: the nine open F04 design questions
Status: **Option paper, not a decision.** Decider: Viktor. Date: 2026-12-15. Source: [ADR-0007 "Open questions for the founder"](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) (stays Proposed). Slices S1-S6 were built on the recommended answers, so "if you agree" means no code change; "if you differ" lists what changes. Related: [F04 brief](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md), [LEARNING_API](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/LEARNING_API.md).

**Quick answer sheet:** if you agree with every recommendation, reply "accept all recommendations" and ADR-0007 can move to Accepted with no code change, except Q7 (needs a small backend addition) and the free-tier number in Q2 (data only).

| # | Question | Built today (assumption) | Recommended |
|---|---|---|---|
| 1 | "Meaningfully viewed" | 15 s foreground, or quiz started (`meaningfulViewDuration`, `question_screen.dart`) | Keep |
| 2 | Free-tier size, daily limits | `isFree` per question (data); no daily cap | Keep; set number after pricing tests |
| 3 | Locked item teaser | Title only | Keep title only |
| 4 | Quiz types and pass rules | Multiple choice and true/false, no pass/fail, retakes, "x of y" | Keep |
| 5 | Related questions | Shared tags, then category, max 5 | Keep; curation field later |
| 6 | Rewards and badges | None | None in MVP |
| 7 | Fallback-demand signal (F03-R6) | Not built | Aggregate counter endpoint (option B below) |
| 8 | Raw event retention | 13 months then delete (`EventRetentionMonths`) | Keep; add the line to the privacy policy |
| 9 | Daily question scope | Free questions only | Keep |

## Q1. Meaningfully viewed (F04-R7)
Options: **A.** any of 15 s in foreground, scrolled to the end of the level, or quiz started (built: the 15 s and quiz parts; scroll-to-end is not built). **B.** every open counts. **C.** time only, with a different threshold (10 s or 30 s).
A: honest progress, three small rules; cost to align: add scroll-to-end (about half a day). B: simplest, inflates progress and parent reports (F05 uses this flag). C: one constant change.
Recommend A, with the current 15 s kept and scroll-to-end added later if parents ask. Unblocks: reliable F05 dashboard numbers. Changes if differ: constant or one rule in `question_screen.dart`, backend unaffected (the client sends the flag).

## Q2. Free-tier size and daily limits
Options: **A.** decide the number after pricing tests, no daily cap in MVP, daily question always free. **B.** fixed cap per category now (for example 5 free per category). **C.** daily limit of free questions per day.
A: no rework, but premium value is untested; B: clear paywall, needs a number you have no data for; C: pushes a child out mid-curiosity, conflicts with the product's "never stop a curious child" spirit and is new code and UI.
Recommend A. Payments are deferred anyway, so nothing can be sold yet. Unblocks: nothing urgent; revisit with F06 payments. Changes if differ: data (`isFree`) for B, new backend and UI for C.

## Q3. What a locked item shows
Options: **A.** title only (built). **B.** title plus short answer as a teaser.
A: premium text never leaves the server; weaker conversion pull. B: better conversion, but the short answer becomes public and copyable, and the catalog format changes (ADR-0007 section 2 test asserts no premium `shortAnswer`).
Recommend A until conversion data exists; it is the safer way round (you can reveal more later, not take it back). Changes if differ: catalog builder, its negative test, one mobile widget.

## Q4. Quiz types and pass rules
Options: **A.** current: multiple choice and true/false, no pass or fail, per-item feedback, retakes, "x of y". **B.** add pass mark and stars. **C.** add more item types (ordering, matching).
A fits ages 5-12 curiosity, no pressure; B and C add design and test cost and a self-reported score can be faked (accepted in ADR-0007 section 7 only because nothing depends on it, which B would break). Recommend A. Changes if differ: scoring on the server and a new design review for B; new item kinds in the content model and CMS for C.

## Q5. Related questions
Options: **A.** tags then category, capped at 5, computed on the device (built). **B.** hand-curated lists per question in the CMS. **C.** both: curated first, then computed.
Recommend A now and C later through an optional field in the release (no change to what is built). Cost of B or C: CMS field, release schema change, authoring time per question.

## Q6. Rewards and badges
Options: **A.** none in MVP. **B.** simple streak or "explored N" badges. **C.** full reward system.
Rewards can push compulsive use, which this product avoids, and anything stored per child needs a privacy review; the progress screen already shows explored counts. Recommend A. Changes if differ: new tables and events (closed event list in ADR-0007 section 5 would grow), design work.

## Q7. Fallback-demand signal (F03-R6 "log demand")
Goal: learn how often a child sees fallback text because a translation is missing, without logging a child.
Options: **A.** do not measure. **B.** a separate aggregate counter endpoint, anonymous, per question id and language, no profile id (recommended). **C.** a sixth event type in the existing per-profile event stream.
B: no link to a child, easy to explain in the privacy policy; needs a small backend endpoint, migration and a mobile call (about 2-3 days with tests) and a brief change. C: reuses the pipeline but ties demand to a profile and widens the closed schema. A: zero cost, but no data on which translations to prioritise.
Recommend B. Unblocks: F03-R6 and the postponed "demand logging" item. Needs an approved brief change before anyone builds it.

## Q8. Raw event retention
Options: **A.** 13 months then delete raw events, keep aggregates (built). **B.** 6 months. **C.** 24 months.
Events hold ids only (no names or free text), so the risk is low either way; 13 months allows year-on-year views. Recommend A, and put the retention period in the privacy policy (a legal item already open). Changes if differ: `Learning:EventRetentionMonths` config only.

## Q9. Daily question scope
Options: **A.** free questions only (built; same for everyone, works offline). **B.** any question the profile can open, which makes it differ by plan and breaks "same for everyone".
Recommend A. Changes if differ: daily-question function and its tests on the client.

## What accepting unblocks
ADR-0007 moves to Accepted; Q7 gives F03-R6; Q1 stabilises the F05 numbers; the assumptions stop being "assumptions" in the slice notes. No decision here affects payments, hosting or the portal stack.
