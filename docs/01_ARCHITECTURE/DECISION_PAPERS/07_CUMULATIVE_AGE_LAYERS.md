# Decision paper 07: cumulative age-level answers ("layers")

> **Status (2026-12-30): historical option paper.** Viktor approved the recommended model; it is recorded as ADR-0011 (Accepted). Proposal/open-question wording below is out of date; font is decided (Nunito).
Status: **Proposal, not a decision. Docs only, nothing implemented.** Decider: Viktor. Date: 2026-12-18. Context: after reading the demo answers Viktor wants each age range to have its own answer in age-appropriate vocabulary, but **cumulative**: a 5-7 child sees the 5-7 answer; an 8-10 child sees the 5-7 answer plus the 8-10 answer; an 11-12 child sees all three, and so on for higher ranges. Related: [F02 brief](../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md), [F04 brief](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md), [ADR-0004](../ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md), [ADR-0007](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md), [DP 06 kid-friendly UI (PR 85)](https://github.com/ViktorZafirovski91/littleexplorers/pull/85), [DP 05 illustrations (PR 84)](https://github.com/ViktorZafirovski91/littleexplorers/pull/84) (both open at the time of writing, so linked by PR).

## 1. What exists today (read from the code)
- **Three alternative explanations.** `question_translation` has `Level5To7`, `Level8To10`, `Level11To12` (`Domain/Entities.cs:53-55`), all three required, max 2000 characters each (`Workflow.cs:64`). The release payload carries them as `levels: {age5to7, age8to10, age11to12}` (`ReleasePublisher.cs:54`). The mobile `Levels.forBand(band)` returns **one** of them (`models.dart:33`).
- **The app shows one level at a time.** `question_screen.dart` shows title, short answer, a `SegmentedButton` picker (5-7 / 8-10 / 11-12) and the one chosen level text. The default comes from the profile's age band (`defaultBand`, unknown band falls back to 8-10). The child can switch freely (F04-R2, acceptance 1). The picker works the same in the bilingual view (both languages, one picker).
- **Age bands exist in three places:** the child profile (`ageBand`, set by the parent only, F01-R4; the only age-related child data), the question (`AgeBands`, a comma list, currently **metadata only**: nothing in the app filters or sorts by it) and the level fields above.
- **Quiz:** items live inside each translation (`QuizJson`: kind, prompt, options, correct index). There is no band or difficulty on an item; every child gets the same quiz (F04-R5, ADR-0007 section 7).
- **Review and translation:** one translation row per question and locale, one status (`machine_draft → founder_checked → approved`), one revision history; any text change resets approval (ADR-0004). Rule-based checks (ADR-0006) already run per level field (`TranslationChecker.cs`, `level5To7` etc.), so numbers and units are compared per level.
- **CMS:** three textareas "Explanation for ages 5-7 / 8-10 / 11-12" (`translation-panel.component.ts`).
- Search indexes title, short answer and tags only (ADR-0007 section 6), so levels are not searched.

**The key observation:** the storage is already three texts per translation. What changes is their **meaning** (alternatives become additions) and the **display** (one shown becomes a stack). The data model can stay almost unchanged; the real work is authoring rules, the question screen, the quiz and rewriting the existing content.

## 2. Proposal in one picture
Call each text a **layer**: layer 1 is the 5-7 text, layer 2 the 8-10 text, layer 3 the 11-12 text. Each layer is written in the vocabulary of its own age range and **adds** to the layers below it; it does not repeat them.

| Profile age band | Layers shown by default | Extra (tap to reveal) |
|---|---|---|
| 5-7 | 1 | 2, then 3 |
| 8-10 | 1, 2 | 3 |
| 11-12 | 1, 2, 3 | none |

Worked example (English, illustrative wording, not reviewed content), question "Why is the sky blue?":
- **Short answer** (written for the 5-7 reader, everyone sees it): "Sunlight is a mix of colours, and the blue part gets bounced around the sky the most."
- **Layer 1 (5-7):** "Sunlight looks white, but it hides all the colours of a rainbow. When it hits the air, the blue light bounces around like a ball in a pinball machine, so blue comes to your eyes from everywhere in the sky."
- **Layer 2 (8-10, adds):** "Light travels in waves. Blue waves are short and the air's tiny gas pieces knock them about much more than the long red waves. That is why a sunset, when light crosses more air, looks red and orange: the blue has been bounced away."
- **Layer 3 (11-12, adds):** "Scientists call this *Rayleigh scattering*: the amount of scattering grows very quickly as the wavelength gets shorter, so blue light scatters about five times more than red. Violet scatters even more, but the sun gives off less of it and our eyes see it less well."

Sketch of the question screen for an 8-10 child (UI details in section 6):
```
[ hero picture ]                      (DP 05, one per question, no text)
Why is the sky blue?
Sunlight is a mix of colours ...      (short answer)
 (1) The simple story      <layer 1 text>      [fold]
 (2) A bit deeper          <layer 2 text>      [fold]
 [ Want to know even more? ]  (reveals layer 3)
[ Take the quiz ]
```

## 3. Data model
Options for storing layers:

| | A. Keep three columns, change the meaning (recommended now) | B. One ordered list `layers: [{band, text}]` per translation | C. Separate `question_layer_translation` rows |
|---|---|---|---|
| Schema change | None (a column rename is optional and can wait) | One JSON column replaces three text columns; migration | New table, per-layer status possible |
| A fourth band (13+) | New columns plus code in every place that lists them (CMS, checker, workflow, release, apps) | Data only, plus the allowed-band list | Data only |
| Review and history | Unchanged: one status, one revision per translation | Unchanged (snapshots are JSON already) | Per-layer status and revisions: more flexible, more rules and CMS screens |
| Work now | Smallest | Medium | Largest |

**Recommendation:** A for the first version because the founder has stated three bands and there is no production content, with an explicit later step to B if a fourth band is decided (question 4). Either way the contract the apps see is the same ordered list (section 5), so moving from A to B is a backend change only.

Rules (all in the domain, like ADR-0004's workflow rules, not only the UI):
- A translation has the layers of the configured bands in order; layers are **contiguous from layer 1** (no layer 3 without layer 2). MVP keeps today's rule: all three required to save (question 5).
- Layer text is plain text, max 2000 characters each (unchanged). A guidance target, not a rule: layer 1 about 40-70 words, layers 2 and 3 about 50-100 words each (estimate, to be tuned with real questions).
- The **short answer** is shown to every age, so it is written for the lowest band.
- Question-level `ageBands` stays as "recommended for" metadata; it is **not** derived from layers and not used for display. (If a topic only suits 8-10 and up, the author simply starts layer 1 at a gentler level; there is no "no layer 1" case in the MVP. A "hide from 5-7" browse filter is a separate feature, not proposed here.)
- Editing any layer resets the translation to `machine_draft` (as today). No new status values.
- Hard cut-over: there is no production content (only the 20 demo questions), so existing levels are **rewritten as additions**, not migrated automatically (section 8). An automatic migration is impossible anyway: a standalone 8-10 text cannot be split mechanically into "what the 5-7 text did not say".

## 4. CMS authoring, review and translation workflow
- **Authoring screen:** the three textareas get new labels and help text: "Layer 1, ages 5-7: the simple story", "Layer 2, ages 8-10: adds to layer 1, do not repeat it", "Layer 3, ages 11-12: adds to layers 1 and 2". Character counters per layer.
- **Stacked preview:** a "Preview as" switch (5-7 / 8-10 / 11-12) renders exactly what a child of that band sees (short answer plus layers 1..n), so the author and reviewer read the text the way the child will. This is the main tool against the new failure mode: a layer that makes no sense after the layer below it.
- **Review checklist (added to the CMS review notes or the F02 review guidance):** (1) layer 1 read alone is complete and correct for a 5-7 reader; (2) layers 1+2 read as one text without repeated sentences; (3) layers 1+2+3 likewise; (4) vocabulary of each layer fits its band; (5) the quiz items match the layers (section 7). Review time per question grows, estimate +20 to +30 percent versus reading three independent texts, because the stacks must be read three times.
- **Rule-based checks (ADR-0006):** the existing per-field checks keep working unchanged (numbers and units per layer against the source language, empty layer). Proposed small additions, advisory only (warning, not blocking): a layer that starts with the same sentence as the layer below; a quiz item whose `layer` is missing or above the question's layer count; quiz layer numbers that differ between source and translation (the same repeated-answer risk ADR-0004 already notes for the correct index).
- **Translation (ADR-0002, DP-C1):** machine translation runs per layer so layer boundaries survive; a translated layer must contain the same facts as its source layer (the reviewer compares layer by layer). Reading level is language-specific: a good 8-10 sentence in Macedonian is not the same length in English, so the word-count guidance is per language and the founder (or a Macedonian-language reviewer) judges vocabulary. An advisory readability score (for English only, as no reliable Macedonian one is known to me) is optional (question 11).
- **Roles and history:** unchanged. One translation, one status, one revision list; the diff view should show which layer changed.

## 5. Release format and delivery
- Each question in the release carries an ordered list: `layers: [{ "band": "5-7", "text": "..." }, { "band": "8-10", "text": "..." }, { "band": "11-12", "text": "..." }]`. The list order is the stacking order; `band` tells the app which layers belong to which profile band, and a future fourth band is just another entry.
- Transition: for one release cycle the payload **also** keeps `levels {age5to7, age8to10, age11to12}` with the same strings, so builds that read `levels` (including any test build already installed) do not crash. Caveat: an old build shows a single layer on its own, which for layers 2 and 3 reads like a fragment; harmless for a demo, and no store build exists yet (ADR-0007 S2 note). `levels` is removed in the following release.
- Size: same amount of text as today, probably less (additions do not repeat), so ADR-0007's size risk does not grow. The quiz gains one small integer per item (section 7).
- Catalog and premium gate (ADR-0007 section 2): `layers` is not in the locked-question allow-list, so premium questions stay title-only with no change (the allow-list is fail-safe). Checksums and ES256 signing cover the exact bytes served, so layers are signed like any other field.
- No new endpoint, no new child data. Needs an addendum to ADR-0004 (payload shape) and an amendment to ADR-0007 sections 1 and 7 once approved.

## 6. How the app shows the layers
Options for presentation:
1. **Stack, own band and below open (recommended).** Layers 1..n (n = profile band) are shown top to bottom, simplest first, each under a small labelled divider. Higher layers wait behind one button "Want to know even more?" that reveals the next layer. This is Viktor's rule (everything below and including my band is visible) plus a curiosity door upward.
2. **Strictly locked.** A child sees only layers up to their band; nothing above. Simplest, but removes the free switching F04 acceptance 1 has today, and a curious 7-year-old cannot read the 8-10 layer.
3. **Accordion, only layer 1 open.** Everything collapsed under "Learn more" headers. Least reading load, but contradicts "should also be visible".

**Recommendation:** option 1, with these details (all to be confirmed, questions 1-3, 7):
- **Order:** simplest first, so every child starts where the 5-7 text starts and the 11-12 reader sees the foundation before the depth.
- **Labels:** the child sees steps, not ages, for example a 1-2-3 stairs icon with "The simple story", "A bit deeper", "The big picture" (placeholder wording, MK and EN to be reviewed). Reason: an 11-year-old should not be reading a block that says "for ages 5-7". The parent room and the CMS keep the age ranges. Today's age-labelled picker goes away.
- **Collapse:** every layer can be folded with a labelled button (not icon only); folded state is remembered in memory for that question view only, like the level choice today. The default is open, as requested.
- **Reveal:** revealing a higher layer is one tap, one layer at a time, no setting. It reveals text only; it changes nothing about the profile, the quiz or the stored age band.
- **Reading load for 11-12:** three layers can be 200+ words. Mitigations: visual rhythm between layers (spacing, step badge), body size per band from DP 06 (18-20 sp for 5-7, 16-18 older), 200 percent text scale kept, and the stacked preview in the CMS so authors keep layers short.
- **Default for an unknown band:** unchanged (8-10).
- **Bilingual view (F03-R4, parent setting):** each language block shows its own stack; the same layers are open in both, and one fold/reveal control per layer level acts on both languages so the child compares like with like. On wide screens (DP 06 section 6) the two languages can sit side by side, one layer row per level. A language without an approved translation uses the existing fallback label and shows that language's layers. Because all layers belong to one translation, both languages always have the same layer count.
- **Accessibility:** each layer is a labelled group for screen readers ("Layer 2 of 3: A bit deeper"); the reveal and fold buttons have text; focus order follows reading order.

### Ties to the UI redesign (DP 06, PR 85)
- DP 06 lists "the three age levels look identical" as a defect. Layers answer it: one step colour/badge per layer, the category colour stays on the tile.
- The kid-room rule of "one primary action per screen, few choices" suits this design: the picker (three choices) is removed and replaced by a stack plus one optional button, which is simpler than today.
- Stage 2 (kid shell) of DP 06 touches `question_screen.dart` and `quiz_screen.dart`, the same files. To avoid doing the screen twice, the layers work for the mobile question screen should be built **inside or right after DP 06 stage 2**, using the new tokens; backend and CMS parts have no overlap with DP 06 and can go first.
- The two-pane layout (expanded and large classes) puts hero, title and short answer left and the layer stack right.

### Ties to the illustrations (DP 05, PR 84)
- The hero image is per question and language-neutral, shared by all layers; its per-language alt text describes the picture, so it is unaffected by layers. The image sits above the short answer, as in the DP 06 mock.
- The style guide should be tested on the 11-12 reader too, because that child sees the picture next to the third layer: the art must not feel babyish. (Recommendation to add to the style-guide brief.)
- Per-layer pictures (for example a diagram that appears with layer 3) are **not** proposed; the media model could allow it later (a nullable media id per layer) and would add art cost per layer.

## 7. Quizzes, progress and age bands
Today every child gets the same quiz, and the quiz may test content the child has not been shown (a 5-7 child never reads layer 3). With cumulative layers that becomes a visible defect, so quizzes need to know which layer an item belongs to.
- **Proposal:** each quiz item gets `layer` (1, 2 or 3 = the lowest layer needed to answer it). The app shows items whose `layer` is at most the **profile's band layer** (5-7: layer 1 items; 8-10: layers 1-2; 11-12: all). Peeking at a higher layer (section 6) does not change the quiz.
- This is "quiz difficulty per band" without writing three quizzes: a higher band gets more items, not different versions of the same item. Alternative: a full quiz per band (three times the quiz effort, rejected for now; question 6).
- **Authoring rule:** at least one item for layer 1; ideally one item per layer, at most about 6 items in total (estimate). A question with items only for layer 1 simply gives older children the same short quiz.
- **Storage:** `layer` becomes a field of `QuizItem` inside `QuizJson`, default 1 for old items; validation 1..layer count; quiz stays inside the translation, so it goes through the same review (ADR-0004 implementation note). The layer number must be the same in every language (advisory check, section 4).
- **Progress and events (ADR-0007 sections 3 and 5):** no schema or event change: `quiz_completed` still sends `correct` and `total`. Side effect to accept or fix: the server resets `best` when a quiz's size changes (ADR-0007 S3 note), so after a parent moves a child from band 5-7 to 8-10 the "best result" of questions with extra items restarts. This is acceptable (the child is doing a bigger quiz); a stricter fix would add the layer count to the event, a closed-schema change that needs a privacy review (question 10).
- **Age band use, summarised:** the profile band decides (a) how many layers open by default, (b) which quiz items appear, (c) body text size per DP 06. It is still set by the parent only (F01-R4), still the only age data stored, and no new field is collected. Question-level `ageBands` stays unused for display.

## 8. Content effort
All figures are planning estimates (no measurement), assuming the author is a solo founder with a Macedonian reviewer and machine-assisted English.
- **Per new question:** about the same writing as today (three texts), but they are written as a sequence and read three times in preview. Estimate 20-40 percent more authoring and review time per question than three independent texts, because additions must be planned together. Per-question quiz grows from about 1-3 items to about 3-6.
- **Existing 20 demo questions (MK and EN):** each needs layer 1 kept or tightened, layers 2 and 3 **rewritten as additions**, quiz items tagged with a layer and a few added. Estimate 20 to 40 minutes per question including English, about 7-13 hours for 20 questions, plus review. This is a separate content task after the model is approved; the local demo app on Viktor's PC is not touched by this paper and keeps working until a new release is published and the app is updated.
- **At scale (150-200 questions):** roughly 60-120 hours of authoring and review on top of the research and source work already planned; the layering rule is also an argument for AI-assisted first drafts, always followed by the independent review ADR-0002 requires.
- **Option to lower effort (question 5):** allow a question to be published with layer 1 only (or layers 1-2), adding the rest later. Cheaper to launch, but older children see short answers on those questions.

## 9. Staged plan (each its own task and PR, after Viktor decides)
| Stage | Content | Estimate |
|---|---|---|
| **L0 Decide** | Answers to the questions below; ADR (next free number) amending ADR-0004 (payload, layer rules) and ADR-0007 (sections 1 and 7); brief changes (below) | 0.5 day |
| **L1 Backend** | Layer semantics and validation, quiz item `layer`, release `layers` plus transitional `levels`, advisory checks, tests (including premium catalog and signing still passing) | 1.5-2 days |
| **L2 CMS** | Relabelled fields, stacked "Preview as", quiz layer selector, history diff per layer, specs | 1-1.5 days |
| **L3 Mobile** | Layers stack with fold/reveal, step labels (MK/EN), quiz filtering by band, bilingual layout, widget tests; best built with DP 06 stage 2 | 2-3 days |
| **L4 Content** | Rewrite the 20 demo questions as layers (MK and EN), review, publish a new release | about 1-2 days of Viktor-plus-agent time |
| **L5 QA** | Independent QA over the acceptance list below, device check of reading length at 200 percent text | 1-2 days |
L1 and L2 can run in parallel with DP 06 stage 1; L3 follows L1 and should be merged with, or right after, DP 06 stage 2. Total about 6-9 days of code plus the content task.

**Brief changes needed (approved requirements, so Viktor's approval first):** F04-R2 ("one explanation level... can switch to another level") becomes "layers up to the profile's band, higher layers on request"; F04 acceptance 1 (switch per view) is replaced by the acceptance list below; F02-R2 and F02 acceptance 1 ("three levels") say "three layers, each adding to the previous"; F04-R5 gains the layer filter.

**Proposed acceptance criteria:** (1) a 6-year-old profile sees the short answer and layer 1 only, and "Want to know even more?" reveals layer 2, then 3; (2) an 8-10 profile sees layers 1 and 2 in order and can reveal 3; (3) an 11-12 profile sees all three; (4) the same layers appear in the bilingual view and in the fallback language; (5) a 5-7 profile's quiz contains no item whose layer is above 1, an 11-12 profile's contains all; (6) the CMS preview matches the app for each band; (7) a premium question still reveals only its title in the anonymous catalog; (8) no new child data is stored or sent (event schema test still green).

## 10. Risks
- **Content drift:** layers that repeat or contradict each other. Mitigation: stacked preview, review checklist, advisory check.
- **Reading load for the oldest band** (three layers) and **a babyish first layer** for an 11-12 reader. Mitigation: step labels instead of ages, collapse, DP 06 type sizes, and an option (question 7) to start folded for 11-12.
- **Per-language reading level** is hard to check in Macedonian without a tool; depends on the reviewer.
- **Rework of two screens** if the layers screen is built before the redesign. Mitigation: sequence with DP 06 stage 2.
- **Older clients** reading `levels` see one layer alone; mitigated by the transition period, no store build exists yet.

## 11. Questions for Viktor (decisions are his; recommendations in brackets)
1. **Order of the stack:** simplest first, then 8-10, then 11-12 [yes, simplest first]; or newest (hardest) first?
2. **May a younger child reveal higher layers** with one tap [yes, one layer at a time, text only], or should higher layers stay hidden until the parent changes the age band?
3. **How are layers labelled to the child:** age ranges as today, or step names with a 1-2-3 icon and no ages [step names; ages only in the parent room and CMS]? The exact words (MK and EN) are for you and the reviewer.
4. **Are three bands final?** You wrote "and so on for higher ranges": is a 13+ band planned? [Keep three now; if a fourth is likely within a year, go to option B in section 3 at the same time as the layers.]
5. **Must every question have all three layers before it can be published** [yes for the MVP, as today], or may a question go live with layer 1 (or 1-2) and gain layers later?
6. **Quiz:** one quiz with each item tied to a layer, bigger quiz for older bands [recommended], or a separate quiz per band (three times the writing)?
7. **Should the earlier layers start open for an 11-12 child** [open, foldable, as you asked], or folded to reduce reading?
8. **Content:** shall the 20 demo questions be rewritten into layers once the model is approved (draft by an agent, your or the reviewer's approval), and may the release keep sending the old `levels` for one cycle [yes both]?
9. **Brief changes:** do you approve changing F04-R2, F04 acceptance 1, F02-R2 and F04-R5 as listed in section 9 (needed before any code)?
10. **Quiz progress when the quiz size changes** (age band changed by the parent): accept the reset of the best result [yes for now], or extend the event with the layer count (needs a privacy review)?
11. **Reading-level help for authors:** want an advisory readability score for English layers in the CMS [optional, low priority], knowing there is no reliable equivalent for Macedonian?
12. **Timing against the redesign:** build the mobile layers screen together with DP 06 stage 2 [recommended], or now on the current look and again later?

Not decided here and not affected: payments, portal stack, offline, hosting, email, translation engine, font, signature verification (all remain with Viktor as listed in the project's open decisions).

## Sources
Repository files cited above (read 2026-12-18); PR 84 and PR 85 documents (open, read from their branches). Effort and word-count figures are estimates, not measurements.
