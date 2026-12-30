# Decision paper 05: an illustration for every question

> **Status (2026-12-30): historical option paper.** Viktor decided scope, online-only, premium titles only, illustrator quotes first and no budget ceiling on 2026-12-23 ([FOUNDER_DECISIONS_2026-12-23.md](../../06_PROJECT_TRACKING/FOUNDER_DECISIONS_2026-12-23.md)); the outcome is [ADR-0012](../ARCHITECTURE_DECISIONS/) (Accepted for I2-I5, placeholder art only). Licensing and AI use for published images stay open. Statements below that say nothing is decided or built are out of date.
Status: **Option paper, not a decision. Docs only, nothing implemented.** Decider: Viktor. Date: 2026-12-18. Context: Viktor wants an illustrative image on every question so the app is attractive to children. Related: [F02 brief](../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md) (R6 media and rights register, open questions "illustration approach and licensing", "hosting/storage for media"), [F04 brief](../../02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/FEATURE_MASTER_BRIEF.md) (illustrations are in scope), [F07 brief](../../02_FUNCTIONALITY/F07_OFFLINE_SYNC/FEATURE_MASTER_BRIEF.md) (R2), [ADR-0004](../ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md), [DP 02 offline](02_OFFLINE_SUPPORT.md), [DP 03 hosting](03_HOSTING_AND_API_ADDRESS.md), concept plan sections 5 (rights register) and localisation ("keep text out of illustrations").

## 1. What exists today (read from the repo)
- `media_asset` is named in the architecture and in F02-R6 (author, licence, territory, expiry, agreement reference; publishing blocked if rights data is missing), but **no table, endpoint or CMS screen exists**. `LittleExplorers.Modules.Media` is an empty stub (`MediaModule.cs`).
- The release payload (ADR-0004) is one signed JSON per language with a SHA-256 checksum; the mobile `Release`/`Question` models and `question_screen.dart` have no image field. The question screen shows title, short answer, level text, goal, quiz button, sources, related.
- Mobile caches the whole release as a file per language and tier (`ReleaseCache`); there is no image cache, and `pubspec.yaml` has no image-caching package.
- No hosting, object storage or CDN exists (DP 03 is undecided). Premium questions are served as title only in the anonymous catalog (ADR-0007 section 2).

## 2. Design proposal (applies to every art-source option)
**Principle: the image is language-neutral and carries no text.** One image per question, shared by Macedonian and English (and any later language). It lives on the `question`, not on a translation, so it needs no translation review. Captions and alt text are per language and are text, so they go through the existing review workflow.

**Data (F02-R6, new migration, Content or Media module; to be settled in an ADR):**
- `media_asset`: id, storage key, content hash, width/height, format, author, licence, territory, expiry, agreement reference, source type (`commissioned` / `licensed` / `ai_assisted`), created/approved by, status. Rights fields required before publish (already F02 acceptance 4).
- `question.hero_media_id` (nullable in the DB so drafts work; the CMS publish check refuses a question without an image once the founder turns the rule on).
- `question_translation.image_alt` and optional `image_caption` (per language, same review states as the text; changing alt text resets approval like any text change).

**Release bundle (ADR-0004 addendum needed):** each question in the release carries `image: { id, hash, w, h, alt }` (alt is the language's approved text). The release stays small JSON; **image bytes are not inside it**. The hash is inside the signed payload, so a tampered image is detected even if the CDN is compromised (fixes the same weakness the signing addendum addresses for text). Premium questions: catalog release carries no image (title only, as today); the full release carries it. Image URLs must not be guessable for premium: either a signed short-lived URL or an authenticated image endpoint (see 3).

**Delivery and caching:**
- Server stores one master (high resolution PNG/SVG, never served) and generates derivatives at publish time: **WebP, 3 widths (480, 800, 1200 px), 4:3 aspect**, each about 30-80 KB (estimate). Mobile requests the width that fits the screen.
- Free questions: public immutable URLs `/media/{hash}-{w}.webp` served by object storage plus CDN with long cache headers (name contains the hash, so never stale). Premium: authenticated endpoint or short-lived signed URL; not cached by the CDN.
- Mobile: lazy-load on the question screen and list thumbnails (480 px), store on disk by hash, keep an LRU cap (for example 150 MB, assumption), show a flat colour or blurhash placeholder, never block text on the image. Needs one new dependency (an image cache package, or hand-written file cache with `http` and `path_provider`, which are already in the app). A new dependency is an ADR matter.
- **Offline (F07-R2):** the question text works offline today. For images: pre-download images for the questions the child opened and the daily question (small, quiet on Wi-Fi), and "download all" later as part of F07 packs. Rough size check (estimate): 200 questions x 3 widths x ~50 KB is about 30 MB; the 800 px width alone is about 10 MB. Bundling a thumbnail set in the app install is an option if Viktor wants first-run offline. DP 02 already says pack sizing depends on this decision.
- Loading images is an external request to our own CDN only; no third-party image hosts, no tracking parameters, no child identifiers in the URL.

**Style and sizes (recommendation, to be fixed in a one-page style guide before commissioning):**
- One coherent look for all 150-200 images: flat or soft gouache vector style, warm saturated palette with sufficient contrast, a small recurring cast (for example an explorer duo) so the app has a brand, diverse children, no photorealism, nothing frightening for 5-year-olds (for topics such as volcanoes or the body, use friendly cutaway or cartoon).
- Master at 2400 x 1800 px; 4:3 hero on the question screen, 1:1 crop safe area for list cards. Keep important content in the centre 80 percent.
- **No text inside images** (concept plan rule); labels, if ever needed, are overlay widgets so they translate.
- Original to WHY?: nothing copied from the book "1000 зошто - 1000 затоа" (concept plan: do not reuse its illustrations or branding).

**Accessibility:** every image has per-language alt text written for a child who cannot see it (what is shown and why it helps, one short sentence); purely decorative repeats are marked decorative so screen readers skip them. Alt text is reviewed with the translation text (MK is the source language, EN follows the normal flow). Text never depends on the image; contrast of overlays checked; respect the OS reduce-motion setting if any image animation is added later (not proposed). Add to the device test plan: TalkBack/VoiceOver reads alt text, large font scale, slow network, offline.

**Child safety:** no real photographs of children and no identifiable people; reviewer checklist per image (age appropriate, no weapons/violence/fear imagery, no brands or logos, no stereotypes, scientifically consistent with the text, no hidden text); images go through the same independent-review principle as text (author is not the only approver when another reviewer exists); images carry no personal data; strip EXIF/metadata on upload; allowed formats whitelist and size limit on upload; uploads only by staff roles, with the existing rights check. Image requests are not logged against a profile.

## 3. Art-source options
Effort figures are estimates for a solo founder-developer, for about 150-200 images; prices are rough planning ranges to be confirmed with quotes (the concept plan already lists "request quotes: illustrator"), not verified quotes.

| | A. Commissioned illustrator | B. AI-generated, human-curated | C. Licensed library (stock or education vector packs) | D. Hybrid: A for brand and top questions, B or C for the rest |
|---|---|---|---|---|
| Look and brand | Best: one style, own characters, ownable | Possible with a fixed style prompt/reference set, but consistency drifts; recurring characters are hard | Several artists mean mixed styles; generic, not ownable | Strong brand on the most visible screens, acceptable elsewhere |
| Rights | Cleanest: written agreement, assignment or broad licence, fits the rights register | Weakest: tool terms vary, copyright in purely machine-made images is uncertain in several countries, no author to put in the register, risk of resemblance to existing art. **Needs lawyer confirmation.** | Clear if the licence allows commercial app use, apps, derivative crops and perpetual or long term; watch territory, per-seat and "no unlimited copies in apps" clauses | As per part |
| Child safety review | Normal review | Heavy: every image checked for odd anatomy, hidden artefacts, inappropriate details | Normal review | Mixed |
| Cost (planning range, unverified) | Highest: roughly a per-image fee times 150-200, or a retainer; get quotes | Lowest cash: tool subscription plus founder or freelancer curation time | Low to medium: subscription or per-pack licence | Medium |
| Effort for Viktor | Briefing and feedback, about 1-2 hours per batch of ten; lead time weeks to a few months | Prompt design, generation and rejecting bad ones, about 15-30 min per accepted image (estimate), about 50-100 hours total | Searching, matching topics, adapting style, about 10-20 min per image | Sum of parts, less of each |
| Time to first usable set | Slowest | Fastest (days) | Fast (days to weeks) | Fast for placeholders, slow for finals |
| Risk | Cost, schedule, dependency on one person | Legal and quality, reputational if a bad image reaches a child | Style mismatch, licence misreading, gaps for niche topics | Visible style jump between sources |

**Recommendation: D, staged, with C or a small commissioned set as the legal base.**
1. Engineering first (independent of art source): media table, rights register, CMS upload with rights check, release bundle field, mobile image display with placeholder and alt text, CDN decision. Test with clearly marked **placeholder** illustrations that are never published (so no rights issue).
2. Commission a **style guide and 10 to 20 hero images** from an illustrator (the characters, the eight category covers, the daily-question look). This sets the brand and the reference for everything else.
3. For the rest, prefer licensed assets whose licence permits commercial apps (rights register entry per asset) or further commissioned batches as budget allows. Use AI-generated images only for internal mock-ups and drafts, **not for published content**, until Viktor and a lawyer have confirmed the legal position; if Viktor wants AI for published images, treat it as option B with the extra checks above.
Reason: the product's promise is trust for parents; unclear image rights and odd AI artefacts are the two risks most likely to hurt that trust, and the rights register (F02-R6) was designed around documented authorship.

## 4. Engineering effort (estimates, excluding the art itself)
| Slice | Content | Estimate |
|---|---|---|
| I1 | ADR (media, release field, signed hash, delivery) and this decision | 1-2 days |
| I2 | Backend: `media_asset`, upload, derivative generation, rights check on publish, release field, tests | 5-8 days |
| I3 | CMS: upload screen, image + alt text per question, rights fields | 3-5 days |
| I4 | Mobile: image widget, placeholder, disk cache, alt text, list thumbnails, tests | 4-6 days |
| I5 | Storage and CDN setup (needs DP 03) and premium image protection | 2-4 days |
| I6 | Offline prefetch and later packs (with F07) | 3-5 days now, more with F07 |
Total about 3-5 weeks of founder-developer time for I1-I5 (estimate). Art effort per option is in the table in section 3.

## 5. Questions for Viktor (his decisions)
1. **Art source:** A, B, C or D? Recommended: D, staged.
2. **Budget:** how much for illustration (one-off and per month)? Are quotes from an illustrator wanted first?
3. **Licensing:** are AI-generated images acceptable for published content, subject to a lawyer's confirmation? Which licence terms are required (perpetual, worldwide or North Macedonia first, apps, resale, derivative crops)? Who is the legal reviewer?
4. **Scope:** an image on every question before launch, or the 150-200 MVP questions only, or categories first? May a question be published without an image during a transition?
5. **Brand:** recurring characters yes or no, and who approves the style guide and each image (child-safety and accuracy reviewer)?
6. **Hosting:** object storage and CDN follow DP 03 (hosting); until then images are served by the API only for local testing. Confirm that is acceptable.
7. **Offline:** should images work offline from the first release (bundle or prefetch), or online-only at first? Drives app size and F07 pack sizing.
8. **Premium:** may free users see images of premium questions in the catalog, or title only as today?

## 6. What this paper does not do
No code, no schema, no ADR, no dependency added, the local demo app is untouched. When Viktor answers section 5, an `architect` writes the ADR and a `planner` slices I1-I6. Facts about the repo were checked by reading; costs, sizes and times are estimates; legal points are not legal advice.
