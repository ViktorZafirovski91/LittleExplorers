# Option paper 01: Parent portal stack
Status: **Option paper, nothing decided.** Decider: Viktor. Date: 2026-12-15. Prices are rough planning ranges from general knowledge, not quotes: verify before deciding.

## Context
- ADR-0001 chose Flutter (mobile) plus Angular (CMS, portal, SEO pages) and says to re-open "Flutter for mobile and web portal, Angular only for CMS/SEO" (its option 2) when web-portal work starts. Master Brief lists it as open.
- Today: Angular exists only as the CMS (`web/projects/cms`); the `web/` root app is an SSR shell. Mobile already has F01, F03, F04, F05 parent screens in Flutter.
- Portal scope per briefs: F01 register/verify/sign in/profiles/export/delete on web, F05-R7 dashboard on web, F03-R9 locale routes with `hreflang` (public SEO pages), later F06 plan management (payments deferred).
- Solo founder: every extra UI stack is maintenance cost.

## Options
**A. Angular portal (ADR-0001 baseline).** Pros: real SSR and SEO for public pages (F03-R9), shares tooling and API client with CMS, mature forms/routing. Cons: re-implements every parent screen and its tests a second time in a second framework; two UI codebases to keep consistent (MK/EN labels twice). Effort: highest (roughly 4-6 weeks for F01 and F05 web screens, estimate).

**B. Flutter Web portal, Angular only for CMS and SEO pages.** Pros: reuse the mobile screens, state and API client (`mobile/lib/features/accounts`, dashboard); one language for parent UI; fastest to a working portal (roughly 2-3 weeks to adapt, estimate). Cons: Flutter Web is weak for SEO (canvas rendering, large first load), so public SEO pages still need Angular; some mobile-only parts (secure storage, parent gate) need web variants; heavy bundle on slow connections in the target market.

**C. No portal in MVP; mobile only plus Angular SEO pages.** Pros: least work, nothing new to secure. Cons: parents cannot manage the account from a computer; F01/F05 "mobile and web" acceptance criteria and F05-R7 need amending; web purchase route (when payments return) has nowhere to live.

## Recommendation
**B for the logged-in portal, with Angular kept for the CMS and the public SEO pages**, because SEO matters only on public pages and the logged-in portal gains nothing from SSR. If SEO-quality portal pages or a very light first load matter more than speed, choose A. C is a fine temporary stance: it costs nothing now and keeps B/A open.

## What it unblocks
F01 web screens, F05-R7 web, F03-R9 (public pages stay Angular in every option). Not blocked either way: mobile, backend, CMS.

## Needs from Viktor
Choice of A/B/C, and whether public SEO pages are wanted before launch. If B: confirm Flutter Web bundle size is acceptable for target users (an architect would measure a spike first).
