# ADR-0003: Identity and family model for F01
Status: Accepted (implemented; merged in PRs 10-12) · Date: 2026-12-09 · Deciders: Founder

## Context
F01 (`../../02_FUNCTIONALITY/F01_ACCOUNTS_PROFILES/FEATURE_MASTER_BRIEF.md`) needs parent accounts, child profiles, a parent gate, consent records, deletion and export. Children's data is minimised (F01-R4). Backend is the Identity module of the modular monolith (ADR-0001). Founder decisions 2026-12-09: email+password only; parent PIN gate; email behind an interface with a local fake sender; deleted accounts have a 30-day grace period.

## Options considered
1. **ASP.NET Core Identity (cookie/JWT) inside the Identity module** — standard slow password hashing, lockout, email confirmation and reset tokens built in; EF Core on PostgreSQL.
2. External identity provider (Auth0/Cognito/Keycloak) — less code, but a paid or hosted dependency and child-data processor to assess.
3. Hand-written auth — rejected (security risk).

## Decision
Option 1.
- **Tables (Identity module owns):** `family_account` (ASP.NET Identity user = the parent; email, verified flag, PIN hash, `deletion_requested_at`), `child_profile` (id, family_id, display_name pseudonym, avatar, age_band, app_language, learning_language), `consent_record` (family_id, type, policy_version, agreed_at).
- **Auth:** email+password, email confirmation required, lockout/rate limiting on login and reset, short-lived (15 min) bearer access token + refresh token (30 days) for mobile and web. Refresh tokens are revoked by changing the security stamp (logout, password reset, deletion request); they were **not rotated on each use** in this ADR's first version (**superseded by [ADR-0010](ADR-0010-refresh-token-rotation.md)**: single-use rotating refresh tokens with reuse detection are implemented), and access tokens are valid until they expire (accepted 15-minute window). No social login in the MVP.
- **Parent gate:** parent sets a 4-digit PIN, stored only as a slow hash; verified server-side with attempt limiting (5 failures lock for 15 min; concurrent guesses conflict via a concurrency stamp). Changing an existing PIN requires the current PIN or the account password. Child mode is a client state; switching profiles needs no password (F01-R5).
- **Authorisation:** every profile/family endpoint derives the family from the authenticated user, never from a client-supplied id (tested negatively).
- **Email:** `IEmailSender` interface in the Identity module; the file-writing development sender is registered only in Development and startup fails elsewhere until a real provider is registered; the real provider is chosen later behind the same interface.
- **Deletion:** account/profile deletion sets `deletion_requested_at` and revokes sessions; a background job hard-deletes after 30 days; cancelling within 30 days restores it. Export returns the family's data as JSON.
- **Child data:** no free-text child input; logs contain pseudonymous IDs only.
- **Profile limit:** read from F06 via a contract; until F06 exists, a default limit of 1 is configured.

## Consequences
+ Proven, maintainable auth; no external processor; fits the modular monolith.
− We own the security configuration and must test it (lockout, token rotation, enumeration safety).
− The 30-day grace needs a scheduled purge job and a retention note in the privacy policy (legal review still needed).
Would change if: social login is required (Apple rule) or a hosted IdP is preferred.

## Related
F01 brief · F03 (languages) · F06 (limits) · ADR-0001
