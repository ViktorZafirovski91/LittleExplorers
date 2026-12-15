# Decision paper C3: release signature verification in the app
Status: **Option paper, not a decision.** Decider: Viktor. Date: 2026-12-15. Context: [ADR-0004](../ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md) addendum (ES256 signing built, served in `X-Release-*` headers, public keys at `/api/v1/content/signing-keys`), [ADR-0007](../ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) S2 notes (app stores the signature, does not verify), [F07 brief](../../02_FUNCTIONALITY/F07_OFFLINE_SYNC/FEATURE_MASTER_BRIEF.md).

## Current state
The backend signs the exact served bytes with ECDSA P-256 (signature is 64 bytes r||s, Base64). The app checks only the SHA-256 checksum against the ETag, which proves transport integrity but not origin, because whoever can alter a payload can alter its checksum. No signing key is generated or configured anywhere yet, and the app ships no public key. Dart has no built-in P-256 verify; the app has `crypto` (hashing only).

## Threat this addresses
A compromised storage bucket, CDN or proxy serving altered content (wrong answers, inappropriate text) to children. Over HTTPS to our own server the risk is small. It grows when content is cached or distributed offline (F07 packs) or served through a CDN.

## Options
| | A. Do nothing until F07 | B. Verify now with `pointycastle` (pure Dart) | C. Verify now with `cryptography` (+ `cryptography_flutter` for native speed) | D. Native verification via platform channels |
|---|---|---|---|---|
| What changes | Keep checksum plus HTTPS; revisit at offline | Add dependency, embed public key, verify on download and on cache read | Same, different package | Kotlin/Swift code |
| Effort | 0 | 2-3 days with tests (valid, tampered, wrong key, unsigned release, rotation) | 2-3 days | 5+ days, two platforms |
| Risk | Content tampering at origin or CDN not detected | New dependency to vet and keep updated; unsigned older releases need a policy | Larger dependency tree | Most code to maintain |
| Needs a key first | No | **Yes**: generate the production key, store the private part in the host's secret store, ship the public part in the build | Yes | Yes |

Shared prerequisites for B-D: hosting decision (where the private key lives), a rule for unsigned or older releases (accept only if `Required` was false in dev, reject in release builds), reject-lower-version replay rule already exists, rotation by app update (ADR-0004).

## Recommendation
**Option A now, with option B planned as the first F07 task and also done before any CDN or offline pack is introduced.** Reason: without a hosting decision there is no real key to ship, so verification today would only test against a development key. Prepare now at no cost: keep storing the signature (already done), and add the key generation steps to the hosting task. If Viktor wants protection earlier, choose B and do key generation first.

## What a decision unblocks
F07 content packs and offline start, a real "signed release" claim for the privacy and security story, closing ADR-0007 S6 item 3.

## What we need from Viktor
A, or B (earlier), plus whether release builds must reject unsigned content (recommended: yes once a key exists).

**Unverified external facts:** licences, prices, free tiers, language support, package suitability and glyph coverage named in this paper come from general knowledge, not from primary pages checked in this session. Confirm them before deciding.
