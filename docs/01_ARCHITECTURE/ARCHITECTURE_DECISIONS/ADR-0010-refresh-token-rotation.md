# ADR-0010: Refresh-token rotation
Status: **Proposed (founder decisions recorded 2026-12-30; approval pending merge)** (S1 backend implemented on branch `feature/token-rotation-backend`, see Implementation notes; S2 clients not started) · Date: 2026-12-15 · Deciders: Founder (Viktor)

## Context
[ADR-0003](ADR-0003-f01-identity-and-family-model.md) accepted a 15-minute bearer access token and a 30-day refresh token that is **not rotated on use**; refresh tokens are revoked only by changing the security stamp (logout, password reset, deletion request). The trade-off is recorded in `docs/05_QUALITY/SECURITY_CHECKLIST.md` and `docs/06_PROJECT_TRACKING/DEFERRED_AND_POSTPONED.md` ("hardening before launch"), and the checklist says a change to token lifetime or rotation is ADR-level. The staff proposal (`docs/02_FUNCTIONALITY/F02_CONTENT_LIBRARY_CMS/STAFF_MANAGEMENT_PROPOSAL.md`, PR 69) shows the same exposure for disabled staff: up to 30 days of refresh unless the stamp changes.

Facts from the code (read, not run): `IdentityModule.cs` configures the ASP.NET Core bearer scheme (`RefreshTokenExpiration` 30 days). `AuthEndpoints.cs` `Refresh` unprotects the refresh ticket, validates the security stamp and re-issues. The refresh token is a **stateless protected ticket**: the server stores nothing, so a stolen token works from any device until it expires or the stamp changes, and the server cannot tell a replayed token from a legitimate one. Mobile `ApiClient` retries once on 401; the CMS `SessionService` uses one shared refresh and keeps tokens in memory + `sessionStorage`.

Threat addressed: refresh-token theft (device backup, XSS in the CMS, malware) going unnoticed for up to 30 days. Children's data is behind parent accounts, so this is a parent/staff account-takeover risk.

## Options considered
1. **Keep as is** (ADR-0003). No work. Theft is undetectable and lasts up to 30 days; mitigated only by logout/password reset.
2. **Stateful rotation with reuse detection.** New table `refresh_session` in Identity: token id, family id, user id, SHA-256 of the token, issued/expires, `used_at`, `replaced_by`. Every refresh marks the old token used and issues a new one in the same family. Presenting a used token revokes the whole family (theft signal) and forces sign-in. A short grace (e.g. 10-30 s) for a just-used token tolerates double refresh from retries and parallel requests. Also enables "sign out this device", revoking one session, and revoking all staff sessions on disable (helps PR 69 without a per-request check).
3. **Rotation without server state** (issue a new ticket each time, no table). Cheap, but the old ticket stays valid, so it detects and prevents nothing. Rejected.
4. **Shorter or absolute refresh lifetime** (e.g. 7-14 days, optionally sliding). Smaller window, no new state, but more frequent sign-ins for parents on mobile and no theft detection. Can be combined with option 2.
5. **Hosted identity provider** (rotation built in). Reopens ADR-0003 option 2 (paid/hosted, child-data processor). Out of scope here.

## Decisions (Founder, 2026-12-30)
1. Do option 2 (stateful rotation with reuse detection). It is a **launch prerequisite for the Flutter web portal** (ADR-0014), not a blocker for building its screens.
2. Refresh lifetime stays **30 days, sliding** (each rotation issues a new 30-day token), **no absolute cap**. Access token stays 15 minutes.
3. Reuse **grace window 20 s**; a reuse after the grace revokes the whole token family. **No parent email** until the email-provider decision.
4. **No "signed-in devices" list** in the first slice (no device label, IP or user agent stored).
5. CMS token storage (HttpOnly cookie vs `sessionStorage`) stays a **separate decision/ADR**.

## Design
**Data (Identity schema, no cross-module FK):** `refresh_token(id, family_id, user_id, token_hash, parent_id null, created_at, used_at null, revoked_at null, expires_at)`. `token_hash` = SHA-256 of the raw token (unique index); the raw token (256-bit random, base64url) is never stored or logged. Index on `(user_id)` and `(family_id)`. A login starts a new family.

**Rotation (`/auth/refresh`):** hash the presented token and load the row. Unknown, revoked, expired or stamp-mismatched means 401. Single use is enforced atomically: `UPDATE ... SET used_at=now WHERE id=@id AND used_at IS NULL` and check rows affected = 1 (no read-then-write). The winner inserts the successor (`parent_id` = old id, same family, `expires_at` = now+30d) in the same transaction and returns it. A loser (rows = 0) with `used_at` within 20 s of now gets a clear result, not a 401: the raw successor cannot be re-read (only its hash is stored), so within the grace the server issues **one sibling successor** under the same parent (at most one per parent; the replay is logged); beyond 20 s, or a second grace replay, it is reuse: revoke the family (`revoked_at` on all rows) and return 401. A used token never becomes valid again. Postgres: `READ COMMITTED` plus the conditional update is enough. SQLite (tests): same statement; writes serialize.

**Interaction with existing revocation:** the security stamp stays the global switch. Logout, password reset and deletion request keep updating the stamp (the refresh check also validates the stamp) and additionally set `revoked_at` on the user's rows so they are visible and purgeable. Account deletion purge deletes the user's rows. Staff disable (PR 69) revokes all rows the same way.

**Endpoint contract (unchanged):** `POST /api/v1/auth/refresh {refreshToken}` returns the existing bearer response `{tokenType, accessToken, expiresIn, refreshToken}` (checked in `AuthEndpoints.Refresh`, mobile `ApiClient._refresh`, CMS `auth.interceptor.ts`); 401 for any rejection, which clients already treat as "sign in again". The refresh token is now opaque instead of a protected ticket; clients must not parse it. Login issues the first token of a family.

**Purge and migration:** rows with `expires_at` or `revoked_at` older than 7 days are deleted by the existing background job. Additive EF migration (new table only); on rollout existing stateless tickets are accepted once (flag `Identity:LegacyRefreshTickets`, default on for 30 days) and swapped for a stored token; then removed. Rollback: flag off to stamp-only validation, table kept.

**Tests (S1):** rotation returns a new token and the old one fails after 20 s; 20 parallel refreshes with one token yield one winner and the rest grace or 401, never two live families; reuse after grace revokes the family (successor also fails); grace replay works once; logout, password reset, deletion request revoke; purge removes expired rows; migration on PostgreSQL and SQLite. Report only what was executed.

## Slices
- **S1 backend + tests:** table, migration, issuance on login and refresh, family revocation, purge, flag, tests above.
- **S2 client compatibility:** CMS `SessionService`/interceptor keeps one in-flight refresh and stores the new token before retrying; mobile `ApiClient` already shares one refresh (verify it persists the new token before retrying, and that a network error does not clear it); Flutter web `TokenStore` follows the same rule. Add client tests for parallel 401s.

## Implementation notes (S1)
Code: `Modules.Identity/Services/RefreshTokens.cs` (`RefreshTokenService`, `RefreshTokenOptions`), `Domain/Entities.cs` (`RefreshToken`), migration `AddRefreshToken`, `AuthEndpoints` (login/refresh build the unchanged `{tokenType, accessToken, expiresIn, refreshToken}` response themselves; the bearer handler no longer issues refresh tokens). Tests: `Identity.Tests/RefreshRotationTests.cs` (SQLite file DB in WAL mode, plus the same cases on PostgreSQL when `LE_TEST_PG` is set).
Deviations and decisions beyond the text above:
- **Extra columns:** `security_stamp` (stamp at issue; the refresh compares it with the account's current stamp, so any stamp change invalidates tokens, not only the paths that also call revoke) and `grace_replayed_at` (atomic "one grace sibling per parent": a conditional UPDATE on it, so two parallel replays cannot both get a sibling). Timestamps are UTC `DateTime` (not `DateTimeOffset`) so the single-use UPDATE compares in SQL on both PostgreSQL and SQLite. FK to `family_account` with cascade (same module).
- **Parallel replays:** a second replay inside the grace revokes the family as written above, so 20 parallel refreshes with one token end with at most two 200s (winner + one sibling) and then a revoked family; clients must keep one in-flight refresh (S2).
- **Logout / reset / deletion request** revoke all families of the user (the stamp change already signs out every device), not only the presented token's family. No logout body was added.
- **Legacy tickets** (`Identity:LegacyRefreshTickets`, default true; optional `Identity:LegacyRefreshTicketsUntil` UTC cut-off): a valid, unexpired, stamp-matching stateless ticket is stored as an unused root row keyed by its hash and rotated normally. The unique hash index makes the exchange single-use; presenting the same ticket again is a grace replay or reuse, so an old ticket can never be exchanged twice. Set the flag to false (or `...Until`) about 30 days after deploy, when every old ticket has expired anyway. Flag off means legacy tickets are refused (401); stored tokens keep working. There is no switch back to stateless refresh.
- **Purge:** the hourly `AccountPurgeService` also calls `RefreshTokenService.PurgeAsync` (rows expired, revoked or used/rotated longer ago than `Identity:RefreshPurgeRetentionDays`, default 7; replaying a purged used token is a plain 401 without family revocation). Account purge deletes the user's rows.
- **Options** (section `Identity`): `RefreshTokenDays` 30, `RefreshReuseGraceSeconds` 20, `RefreshPurgeRetentionDays` 7, `LegacyRefreshTickets`, `LegacyRefreshTicketsUntil`, `MaxRefreshFamilies` 20.
- **Logging:** grace replay and reuse log row/family/user ids only; tokens, hashes and request bodies are never logged.
- **Review hardening:** rotation and legacy adoption re-check the account like Login (`CanSignInAsync` plus not locked out; a deleted user is a 401 too); a failed check revokes the family. Logins and legacy exchanges cap live families per user at `Identity:MaxRefreshFamilies` (20), revoking the least recently rotated. Legacy adoption only treats a unique-index violation (PostgreSQL 23505 / SQLite UNIQUE) as a lost race; any other database error surfaces as a 5xx and the client keeps its token.
- **Accepted trade-off (grace window):** a thief who replays a just-used token inside the 20 s grace receives a sibling successor and so gets a permanent forked session in the same family; it ends only on the next reuse detection, logout, reset or expiry. A shorter `RefreshReuseGraceSeconds` shrinks this window (founder decision: keep 20 s).
- **S2 client risks (from the security review):**
  - Mobile `_refresh` uses a token read before the request: re-read the stored token inside the refresh and skip it if the access token already changed.
  - A lost response between server rotation and client persist leaves the client with a used token; after 20 s the retry revokes the family (forced sign-in).
  - CMS: a duplicated browser tab shares the `sessionStorage` refresh token, so two tabs can race and trigger reuse detection.
  - Web portal `TokenStore` has the same duplicated-tab behaviour; keep one in-flight refresh and coordinate across tabs.
- **Not done:** staff disable (no endpoint exists yet; call `RefreshTokenService.RevokeAllAsync` there), device list, parent email, cookies.

## Consequences
+ theft detection, family revocation, cleaner staff disable; - a table, a purge and a custom flow to own, refresh now writes to the database, and a client persistence bug can sign users out.

## Related
ADR-0003 (accepted; this ADR would amend its refresh-token sentence only if approved) · `STAFF_MANAGEMENT_PROPOSAL.md` (PR 69) · `docs/05_QUALITY/SECURITY_CHECKLIST.md`
