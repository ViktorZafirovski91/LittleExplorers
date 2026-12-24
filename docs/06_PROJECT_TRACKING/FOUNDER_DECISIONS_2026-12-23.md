# Founder decisions, 2026-12-23
Recorded from Viktor's answers on decision cards in the project chat. Docs only: nothing here is implemented. Proposal PRs (87 content plan, 84 illustrations paper, 85 UI paper, 89 illustrations ADR, 86 age layers; all open, not on master) stay unmerged until their authors fold these in. Anything not listed is still open, except D1 and D6 which are noted for context.

## Content plan (PR 87)
| Id | Decision | Follow-up |
|---|---|---|
| D2 | Each single-answer imported record is mapped to **one age band** (shown to that band and older, per the cumulative layers of PR 86). | Importer adds a reading-level band per record; humans assign it in review. |
| D3 | Macedonian launches as **UI plus the yes/no pack only**. No AI, paid or volunteer translation, no new written content for now. | Macedonian explanatory content stays at 0 until reopened. |
| D4 | A **separate share-alike pack** (CC BY-SA) is accepted, with its own licence file and per-pack credits. **A lawyer review is required before first release.** | Lawyer not yet named. |
| D5 | **Oak: undecided.** Viktor withdrew his first answer. No email to Oak is drafted or sent. | Open. |
| D6 | OpenBookQA-MK stays **on hold** (no licence). | Unchanged. |
| D7 | **Agriculture and survival categories launch together**, with safety rules: risky items (fire, knives, wild food, untreated water, medical advice) are excluded, not rewritten, and a **named safety reviewer signs off**. | Reviewer not yet named; no release of these categories before that. |
Earlier the same day Viktor decided D1: existing AI-written or machine-translated sources may be used, with human review of every record. Still open from PR 87: the guide names.

## Illustrations (ADR draft in PR 89; its number ADR-0011 clashes with the merged cumulative-age-layers ADR-0011 and must be renumbered)
- **Scope:** category images plus the 150-200 MVP questions; later questions may publish without an image.
- **Offline:** images **online-only** in the first release; offline prefetch (slice I6) follows the offline decision.
- **Premium:** free users see **title only** for premium questions, as today (no protected image delivery needed yet).
- **Budget:** **get illustrator quotes first**; no ceiling set. Engineering proceeds with placeholder art.
- Still open: licensing terms and legal reviewer, AI for published images, brand/approvals, priority.

## UI (PR 85) and font
- **Mascot:** one animal plus a friend, as proposed in the PR 85 paper (fox and owl avatars exist in the app per that paper); personality open. **Names (Viktor, 2026-12-24): the fox is Riki and the owl is Mudri.** Not shown in app text yet (no mascot speech); how the names are written in Macedonian Cyrillic is not decided.
- **Font:** **Nunito with Noto Sans fallback** (DP-C2), subject to the glyph check of ѓ ќ ѕ џ љ њ on the real files in regular and bold; if it fails, Noto Sans.

## Hosting (paper 03)
- **App on a cheap EU host with a managed PostgreSQL database** (option C, about EUR 25-50 a month, estimate), API on `api.<domain>` over https only. Provider, region, budget ceiling and domain name are not chosen yet. An architect writes the ADR.

## Still open
Parent portal stack (paper 01), Oak (D5), the guide names (the existing "1000 Why" guides or datasets the content plan in PR 87 may draw on; not the mascot names), email provider, offline (paper 02), payments (deferred), reviewer names (safety, lawyer, native Macedonian).
