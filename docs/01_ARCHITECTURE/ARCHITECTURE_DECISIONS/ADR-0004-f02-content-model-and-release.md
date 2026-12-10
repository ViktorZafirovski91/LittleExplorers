# ADR-0004: Content model, review workflow and releases for F02 (slice 1)
Status: Accepted (implemented; merged in PRs 13-15) · Date: 2026-12-09 · Deciders: Founder

## Context
F02 (`../../02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/FEATURE_MASTER_BRIEF.md`) needs a question library with three explanation levels, per-language translations, a review workflow (ADR-0002), and immutable releases the apps download. Founder decisions 2026-12-09: build **slice 1 = R1, R2, R3, R5, R7, R9** (media rights R6, automatic translation checks R4 and error reports R8 are later slices); editors use the **same account system with staff roles**; the **source language is Macedonian** (English is the machine-translated language). Modules may not reference each other (ADR-0001).

## Options considered
1. One generic JSON document per question (flexible, hard to query, weak constraints). 2. Relational tables for the language-neutral question and per-locale translations, plus append-only revision snapshots (chosen). 3. Headless CMS product (extra hosted dependency, conflicts with the review rules we need to enforce).

## Decision
**Content module, schema `content` (PostgreSQL, EF Core):**
- `category` (slug, sort order) + `category_translation(locale, name, status)`.
- `question` (category_id, tags, age bands, `is_free`, `archived`, created_by/at) — language-neutral (F02-R1/R2).
- `question_translation` (question_id, locale, title, short answer, explanation levels 5–7 / 8–10 / 11–12, `status` machine_draft|founder_checked|approved, `method` original|machine|machine_edited, `engine`, author, checked_by/at, approved_by/at, learning objective). One current row per question and locale.
- `question_translation_revision`: append-only snapshot (JSON) + actor + timestamp on every change and every status change → revision history with author/reviewer/dates (F02-R5).
- `source_reference` (question_id, citation, url, date_checked); at least one required before a translation can leave `machine_draft`.
- `quiz_item` (question_id, kind multiple_choice|true_false, correct answer) + `quiz_item_translation` (locale, prompt, options) (F02-R9).
- `content_release` (language, version, created_by/at, payload JSON, SHA-256 checksum): **immutable**, version = previous + 1 per language.

**Workflow rules (enforced in the domain, not only the UI):**
- Status moves only forward one step: `machine_draft → founder_checked → approved`. Any edit to text creates a new revision and resets the status to `machine_draft` (a correction therefore needs review again).
- Approving requires role Reviewer or Admin. The **author of the current revision cannot approve it if another reviewer exists**; while the founder is the only Admin/Reviewer the rule is waived and the approval is recorded as "self-approved" in the revision history.
- Only `approved` translations (and `approved` category names) enter a release. A release for a language contains each non-archived question that has an approved translation in that language; unapproved languages are simply absent (apps fall back per F03).
- Publishing needs role Publisher or Admin. (Media rights check joins in a later slice.)

**Roles and sign-in:** the Identity module gains roles `Author`, `Reviewer`, `Publisher`, `Admin` (ASP.NET Core Identity roles, issued as role claims in the bearer token). Staff accounts are created by an Admin through an Admin endpoint — there is no public staff sign-up; the first Admin is created by a one-time command/configuration. The Content module declares authorization policies by role *name* only (names live in SharedKernel) and does not reference Identity. Staff accounts have no child profiles. Parents have no CMS access.

**API:** staff endpoints under `/api/v1/cms/...` (categories, questions, translations, sources, quiz items, status transitions, publish, revision history). Public read endpoints `GET /api/v1/content/releases/{language}/latest` and `/{version}` (anonymous, cacheable, ETag = checksum); older versions stay available (acceptance 5). Release payload signing was deferred here and is decided in the addendum below; the checksum alone only detects corruption.

**Out of this slice:** Angular CMS screens (next slice, `web/projects/cms`), automatic translation checks and engine integration (R4; until then translations are entered/edited by hand and `engine` is a label), media and rights (R6), reader error reports (R8), full-text/Latin–Cyrillic search (F03/F04).

## Implementation notes (2026-12-09)
- Quiz items live inside each translation (`question_translation.QuizJson`: kind, prompt, options, correct index), not in separate tables, so any quiz edit goes through the same review as the rest of the text. Consequence: the correct-answer index is repeated per language and must be checked by the reviewer.
- Category names are written by Reviewers/Admins and stored as approved directly (no separate workflow).
- Release JSON keeps Macedonian text unescaped (readable, smaller). Releases are stored as text with a SHA-256 checksum.
- Content authorises by role name; `IStaffDirectory` (SharedKernel) lets Content ask whether another reviewer exists without referencing Identity. The first Admin is created at startup from `Identity:BootstrapAdmin:Email/Password` (supply the password by environment variable or user-secrets).
- Changing a question's sources or metadata (category, tags, age bands, free flag) also resets its checked/approved translations to draft and writes a revision (`sources_changed` / `metadata_changed`), because both are part of what the reviewer approved. An update that changes nothing does not reset.
- `Status` and `Revision` of a translation are concurrency tokens: if an approval and an edit race, the later writer gets 409 instead of silently overwriting.
- The bootstrap Admin is created only when no account with that email exists; an existing account is never promoted. Migrations are not applied at startup: deployment must run them before the app starts.
- Known limits: a removed role stays valid until the access token expires; there is no staff list/disable endpoint yet; locked-out reviewers do not count as "another reviewer".

## Consequences
+ Rules the founder cares about (nothing unapproved reaches children, corrections re-enter review, history of who/when) are enforced in code and testable.
+ Releases are simple immutable files, easy to cache and to consume offline (F07).
− More tables than a document store; every text field change writes a revision row.
− Self-approval is allowed while the founder is the only reviewer (single point of failure noted in ADR-0002).
− Roles add a migration to the Identity module and a bootstrap step for the first Admin.
Would change if: a second reviewer joins (the independence rule becomes strict automatically), or release size outgrows one JSON per language (then split per category).

## Addendum 2026-12-10: release payload signing (backlog B4)
**Why:** the checksum travels with the payload, so anyone who can alter the payload (storage, CDN, a proxy) can alter the checksum too. F07 offline packs need content an app can prove came from us.

**Algorithm: ECDSA P-256 with SHA-256 ("ES256"), signature as fixed-size r‖s (64 bytes), Base64.** Options: Ed25519 is simpler and deterministic, but .NET 8 has no built-in Ed25519, so it would add a third-party dependency (NSec or BouncyCastle) for the backend and the apps; RSA-2048/3072 has larger keys and signatures and no advantage here. ES256 is in the .NET base library, is supported by Dart/Flutter crypto packages and by WebCrypto, and "ES256" is the JWS name, so tooling recognises it. Nothing new to install, so no dependency decision is needed.

**What is signed:** the exact UTF-8 bytes of the stored `PayloadJson` (the same bytes the endpoint serves). The payload contains `language` and `version`, so a signature cannot be reused for another language or version. Verification needs no JSON canonicalisation.

**Key handling:**
- One active private key, from configuration `Content:Signing:PrivateKeyPem` (PEM, PKCS#8 or SEC1). It is a secret: environment variable or the host's secret store, never a file in the repository, never logged. Literal `\n` in the value is accepted for single-line environment variables. Generate with `openssl ecparam -name prime256v1 -genkey -noout`.
- `Content:Signing:Required=true` (set in production) makes the app refuse to start without a valid key. Without a key and with `Required` false (local development, tests) releases are published unsigned and the signature fields are empty. A key that is not a P-256 PEM always stops startup.
- Key id = first 16 hex characters of SHA-256 over the public key (SPKI DER); no separate id to configure.
- Rotation: set a new private key and move the old public key into `Content:Signing:RetiredPublicKeysPem`. Old releases keep their stored signature and key id; the old key stays listed so apps can still verify them. Re-signing an immutable release is not supported; a rotation takes effect with the next publish.
- Releases published before this change (and any published unsigned) have no signature. They stay valid for apps that only check the checksum; apps that require a signature must ask for a newer version, so republish each language once after the key is configured.

**Where the signature is served:** the stored columns `content_release.Signature` and `SignatureKeyId` (migration `AddReleaseSignature`, nullable), returned as response headers `X-Release-Signature`, `X-Release-Signature-Alg` and `X-Release-Key-Id` on `GET /content/releases/{language}/latest|{version}` (also on a 304), and as `signature`/`signatureKeyId` in the version list. `GET /api/v1/content/signing-keys` lists the active and retired public keys. The payload body and ETag are unchanged, so existing clients keep working.

**Verification helper:** `ReleaseSignature.Verify` (Content module, `Services/ReleaseSigning.cs`) is what the backend tests use and documents the exact procedure for the apps: verify the received bytes with the public key for the stated key id.

**Trust anchor:** a public key fetched from the same server that serves the payload proves nothing. The apps must ship the active public key inside the app build (F07 task) and use the `signing-keys` endpoint only to learn about rotation, accepting a new key only via an app update or a key list signed by an already-trusted key. The signing key's compromise means: rotate, publish a new release, ship an app update that drops the old key.

**Not covered:** signature does not prove content correctness, only that it was published by this backend; it does not stop replay of an older, genuinely signed release (apps should reject a version lower than the one they hold).

## Related
F02 brief · ADR-0001, ADR-0002, ADR-0003 · F03, F04, F07

## Amendment note (2026-12-10)
ADR-0007 section 2 (slice S1) changes what the anonymous release endpoints serve: a catalog with premium questions reduced to titles; the full payload moved to `/full` behind login and entitlement. Checksums and signatures described above now exist twice (catalog and full). See ADR-0007 "Slice S1 implementation notes".
