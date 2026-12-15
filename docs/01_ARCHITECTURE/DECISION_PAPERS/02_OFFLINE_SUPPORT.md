# Option paper 02: Offline support (F07)
Status: **Option paper, nothing decided.** Decider: Viktor. Date: 2026-12-15. Prices are rough planning ranges from general knowledge, not quotes: verify before deciding.

## Context
- F07 brief (Approved requirements, open questions): offline in MVP or v1, grace period (e.g. 7 days), pack granularity and size, local DB and encryption ADR.
- Already built: mobile caches the downloaded release (`mobile/lib/features/learning/release_cache.dart`) with checksum check, queues learning events with idempotency keys (`ActivityController`), and falls back to the cache offline. Signature is stored but **not verified** (open decision). Releases are unsigned until a signing key is configured. Only dependencies: `http`, `crypto`, `flutter_secure_storage`, `path_provider`; no SQLite package yet.
- Entitlement grace needs F06 (built) plus server-signed validity so clock changes do not extend premium (F07 business rules).
- Master Brief scope says "basic offline"; the F07 brief says "MVP if feasible".

## Options
**A. Keep what exists (cached whole release plus event queue) and ship that as "basic offline" in MVP.** Pros: nearly free, already meets the core of F07-R2/R3 for the free library; no new dependency. Cons: no per-category packs, no storage screen, no premium grace period, no illustration files; whole release re-downloaded on change (fine at 150-200 questions, text only).

**B. Full F07 in MVP** (signed per-category packs, SQLite, storage manager, server-signed grace period, withdrawn-question removal). Pros: meets all eight requirements. Cons: largest effort (roughly 5-8 weeks, estimate); needs signature verification, signing key, local DB and encryption ADR, media storage decision first; delays launch.

**C. Basic offline in MVP (option A plus a storage screen and a premium grace period), full packs in v1.** Pros: premium users stay covered when travelling, small steps, keeps launch date. Cons: the grace period needs server-signed validity work (small backend change in F06) and a decision on its length.

## Recommendation
**C.** Ship option A now, add the grace period only once premium can be bought (payments are deferred, so premium is Admin-granted only); do packs in v1 when illustrations make the release large. Signature verification should be decided with this (see deferred list), because packs depend on it. Suggested grace length for discussion: 7 days.

## What it unblocks
F07 slices. With A or C nothing new blocks mobile device testing. Pack sizing needs the media/illustration decision.

## Needs from Viktor
MVP vs v1 scope (A/B/C), grace period length, whether illustrations will ship in the app (drives pack size).
