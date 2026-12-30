# ADR-0011: Cumulative age-level answers ("layers")
Status: **Accepted** (Viktor approved the recommended model on the decision card for proposal [PR 86](https://github.com/ViktorZafirovski91/littleexplorers/pull/86), 2026-12-23). Amends [ADR-0004](ADR-0004-f02-content-model-and-release.md) (payload, rules) and [ADR-0007](ADR-0007-f04-learning-module.md) sections 1 and 7 (display, quiz). Full options and reasoning: the proposal paper in PR 86 (`DECISION_PAPERS/07_CUMULATIVE_AGE_LAYERS.md`, not merged).

## Decision
- A translation keeps its three text columns (`Level5To7`, `Level8To10`, `Level11To12`). Their **meaning** changes: they are **layers 1, 2, 3**, each written in the vocabulary of its band and **adding** to the layers below (no repetition). No schema change.
- A child sees the layers up to their profile band: **5-7: layer 1; 8-10: layers 1+2; 11-12: layers 1+2+3**. Unknown band: 8-10 (unchanged). The short answer is shown to everyone and is written for the lowest band.
- Higher layers stay one tap away ("Want to know even more?"), one layer at a time, text only; this changes nothing stored. Every layer can be folded (default open).
- Release payload: each question carries `layers: [{band, text}, ...]` in stacking order (simplest first). `levels {age5to7, age8to10, age11to12}` stays for one release cycle with the same strings, then is removed (follow-up).
- Quiz item gets `layer` (1..3, default 1 = lowest layer needed). The app shows items with `layer <=` the profile's band layer. Quiz stays inside the translation (same review).
- Labels shown to the child are step names ("The simple story", "A bit deeper", "The big picture"), not age ranges; ages stay in the CMS and the parent room.
- Authoring and review: all three layers still required to save (unchanged); CMS labels say each layer adds to the ones below; CMS gets a "Preview as" band switch.
- No new child data, no new event fields, premium catalog unchanged (`layers` is not in the locked allow-list).

## Assumptions taken from the paper's recommended answers (Viktor may still change)
Order simplest first; step labels not ages (exact MK/EN wording is placeholder and needs the native reviewer); three bands final (a 4th band would move to a list column later); all three layers required; one quiz with per-item layer; earlier layers open for 11-12; unchanged quiz "best" reset when quiz size changes; no readability score; mobile built now on the current look (the later UI redesign will restyle the same widgets).

## Consequences
Content: the 20 demo questions must be rewritten as additions (separate content task, not in this change); until then their old independent texts read as stacked repeats. Old app builds read `levels` and still work.
