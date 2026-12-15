# ADR-0010: Refresh-token rotation
Status: **Proposed** (not approved; nothing here is implemented) · Date: 2026-12-15 · Deciders: Founder (Viktor)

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

## Recommendation (proposal, not a decision)
Option 2, introduced in two slices, keeping the 15-minute access token and the 30-day lifetime unchanged unless Viktor decides otherwise:
- **S1 backend:** `refresh_session` table + migration (own Identity schema, no cross-module FK), custom issuance/validation on login and `/refresh` (the built-in scheme stays for access tokens), family revocation on reuse, revocation of all sessions with the existing stamp changes, hashed storage only, a purge job for expired rows (can share the existing background job), a configurable reuse-grace window, lockout/rate limits unchanged. Response shape of `/auth/login` and `/auth/refresh` stays the same (new refresh token each time), so clients keep working.
- **S2 clients:** mobile `ApiClient` and CMS `SessionService` must persist the new refresh token atomically and keep a single in-flight refresh (the CMS already does; verify mobile). Without this, rotation logs users out.
- **Data and privacy:** store only a hash, ids and timestamps; no IP address or user agent in S1 (add a coarse device label later only if Viktor wants a session list). No child data involved; logs carry pseudonymous ids only.
- **Tests (when built):** rotation issues a new token and the old one is rejected after the grace; reuse revokes the family; grace window allows a parallel retry once; logout/password reset/deletion/disable revoke all sessions; expired and purged rows; migration on PostgreSQL; concurrent refresh race; client tests for atomic persistence. Report only what was executed.
- **Consequences:** + detects theft, enables per-device sign-out and cleaner staff disable; - new table and purge job, a custom flow to own and test, a refresh now writes to the database (load is small at expected scale), and a client bug can sign users out. Rollback: flag off to fall back to stamp-only validation while keeping the table.

## Open questions for Viktor (not decided here)
1. Do this before launch (option 2), do option 4 only, or accept the current risk (option 1)? Recommend option 2.
2. Refresh lifetime: keep 30 days, shorten, or add an absolute cap (e.g. 90 days of sliding use)? Recommend keep 30 days now.
3. Reuse grace window length (recommend 10-30 s) and whether reuse should also email the parent (needs the email decision, still open).
4. Do you want a "signed-in devices" list for parents (needs a device label, a small privacy note)? Recommend not in S1.
5. Should the CMS keep `sessionStorage` tokens (an XSS risk rotation only partly reduces) or move to an HttpOnly cookie? That is a separate decision and ADR.
6. Priority against other work (F04, F06 follow-ups, staff management PR 69).

## Related
ADR-0003 (accepted; this ADR would amend its refresh-token sentence only if approved) · `STAFF_MANAGEMENT_PROPOSAL.md` (PR 69) · `docs/05_QUALITY/SECURITY_CHECKLIST.md`
