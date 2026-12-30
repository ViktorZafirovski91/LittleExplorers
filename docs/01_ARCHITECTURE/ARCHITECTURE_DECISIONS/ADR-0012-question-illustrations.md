# ADR-0012: Illustrations for questions (hybrid, staged)
Status: **Accepted** for the engineering slices I2-I4 with placeholder art only (Viktor, 2026-12-23, docs PR 95). Real art, licensing, brand, hosting and priority stay open (below). · Date: 2026-12-23 · Deciders: Founder (Viktor)

(Numbered ADR-0012: ADR-0011 is [cumulative age layers](ADR-0011-cumulative-age-layers.md), merged first.)

## Context
Viktor wants an illustrative image on questions so the app appeals to children. The options, data model sketch, effort estimates and eight founder questions are in the option paper [DP 05](https://github.com/ViktorZafirovski91/littleexplorers/pull/84) (`docs/01_ARCHITECTURE/DECISION_PAPERS/05_QUESTION_ILLUSTRATIONS.md`, draft PR 84, unmerged; this ADR does not repeat it). Related: F02-R6 (media and rights register), [ADR-0004](ADR-0004-f02-content-model-and-release.md) (signed release), [ADR-0007](ADR-0007-f04-learning-module.md) (premium catalog is title only), F07-R2 (offline).

Facts from the repo (read, not run): `LittleExplorers.Modules.Media` is an empty stub; no `media_asset` table, upload, image field in the release, or image cache in the mobile app exists; no hosting, object storage or CDN is decided (DP 03).

## Decision
Viktor chose **hybrid, staged** (2026-12-23) and answered four of the eight questions (see "Decided" below). The rest are still his.

**Decided (Viktor, 2026-12-23)**
- **Scope:** images for the **categories plus the 150-200 MVP questions** first; later questions may publish without an image (the image stays optional unless the "image required" switch is on).
- **Offline:** **online-only** images at first (no bundling or prefetch; I6 is not started). Text never waits for the image.
- **Premium:** free users see **titles only** for premium questions in the catalog, as today (ADR-0007): **no premium image is shown or served to a user without entitlement.**
- **Budget:** **get illustrator quotes first**; no budget ceiling yet. No commissioning before Viktor approves a quote.

**Art source**
1. Build the engineering first with clearly marked **placeholder** art that is never published (no rights issue).
2. Commission a **style guide and 10 to 20 hero images** (recurring characters, category covers, daily-question look) from an illustrator. This sets the brand and the reference for the rest.
3. License the rest from sources whose terms allow commercial app use (one rights-register entry per asset), or commission further batches as budget allows.
4. **AI-generated images only for internal mock-ups and drafts, not for published content**, until Viktor and a lawyer have confirmed the legal position. Using AI for published images would be a separate decision with extra checks (human review of every image, artefact check, no author for the register).

**Technical design (applies whatever the art source)**
- One language-neutral image per question, **no text inside images**; alt text and optional caption are per language and go through the existing translation review.
- Data: `media_asset` (storage key, content hash, size, format, author, licence, territory, expiry, agreement reference, source type `commissioned` / `licensed` / `ai_assisted`, status) in the Media module with its own schema and no cross-module FK; `question.hero_media_id` nullable; `question_translation.image_alt` / `image_caption`. Publish is blocked without rights data (F02 acceptance); "image required to publish" is a founder-controlled switch.
- Release (addendum to ADR-0004): each question carries `image { id, hash, w, h, alt }`; image bytes are not in the JSON; the hash is inside the signed payload.
- Delivery: master stored, never served; WebP derivatives (480/800/1200 px, 4:3) generated at publish; free images at immutable hash-named public URLs behind a CDN; premium images behind an authenticated or short-lived signed URL; no third-party image hosts, no tracking parameters, no child identifiers in URLs.
- Mobile: lazy load, disk cache by hash with an LRU cap, flat colour or blurhash placeholder, text never waits for the image. A caching package would be a new dependency and needs its own approval; a small hand-written cache on the existing `http` and `path_provider` is the default.
- Safety and privacy: EXIF stripped on upload, format whitelist and size limit, staff roles only, per-image child-safety checklist, no real photographs of children, image requests not logged against a profile.
- Slices (estimates from DP 05): I2 backend (Media module, `media_asset`, upload with placeholder flag, release `image`), I3 CMS (upload/attach/alt text/rights, category covers), I4 mobile (lazy image widget, cache, placeholder, premium titles only). **Not started:** I5 storage/CDN and premium URL protection (needs hosting, DP 03), I6 offline prefetch (offline is online-only for now). Each follows the normal developer, qa, reviewer flow.
- **Placeholder rule:** every asset carries `source_type = placeholder`; a release containing a placeholder image is **blocked from publishing to a production channel** (a configuration switch, default blocking). Placeholder art is generated programmatically in the repo (flat colour and a neutral shape), never real art, never third-party images.

## Consequences
- + Engineering is not blocked by the art; the brand is set by a small commissioned set; rights stay documented per asset; tampered images are detectable.
- - Two or more art sources risk a visible style jump (mitigated by the style guide); budget and illustrator lead time are unknown; a CDN and object storage are needed (DP 03); one more dependency or a hand-written cache to maintain.
- Rollback: the image field is optional in the release and the mobile widget falls back to the placeholder, so the feature can be switched off without breaking questions.

## Implementation notes
- **Rights/expiry review (F02-R6, built, not independently verified):** `GET /api/v1/cms/media/rights-review?withinDays=` (read policy; 1-365, default 60, else 400). Lists active assets with a flag: `expired` (daysLeft < 0), `expiring_soon` (expiry set and daysLeft <= window, UTC date from `TimeProvider`), otherwise `incomplete_rights` (commissioned/licensed missing author, licence, territory or agreement reference, with no expiry or an expiry outside the window). `missingFields` is filled for every item whatever the flag, and the CMS label appends it to EXPIRED / Expiring soon (QA D1, fixed). Withdrawn assets are excluded; ordered by expiry date (no-expiry rows last); SQL filter, capped at 500 with a `truncated` flag; `daysLeft` is negative when expired. Noted, intended: Publisher cannot withdraw (follows the `media.write` policy: Author, Reviewer, Admin); placeholder and `ai_assisted` assets with an expiry are listed; rows with no expiry sort last and are the first cut by the 500 cap (documented, truncation notice shown). Withdraw in the CMS asks for an inline confirmation. Read-only listing: publish rules are unchanged and "used by a published release" is not reported. No schema change. CMS: `/media/rights-review` (windows 30/60/90, Withdraw for write roles).

## Open questions for Viktor (not decided here)
1. **Budget ceiling** (quotes come first; no spend before he approves one).
2. **Licensing:** required licence terms (perpetual, region, apps, derivative crops), the legal reviewer, and confirmation (or not) of AI for published images.
3. **Brand:** recurring characters yes or no; who approves the style guide and each image.
4. **Hosting:** object storage and CDN follow DP 03; until then images are served by the API for local testing only. Acceptable?
5. **Priority** against other work (I5 waits for hosting).

## Related
DP 05 (PR 84) · ADR-0011 (age layers) · ADR-0004 · ADR-0007 · F02 brief R6 · F07 brief R2 · DP 02 (offline) · DP 03 (hosting)
