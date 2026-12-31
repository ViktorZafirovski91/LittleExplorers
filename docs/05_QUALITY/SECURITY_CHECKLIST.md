# Security checklist
Apply the sections that fit the change. Mark each item Pass / Fail / N/A (why) / Not executed, with evidence. Decisions live in the ADRs linked per section.

## 1. Authentication and sessions (ADR-0003)
- [ ] Passwords use the ASP.NET Identity hasher (standard slow hash); no custom crypto, no plaintext or reversible storage.
- [ ] Login, registration, reset and PIN verification are rate limited or locked out; the limit is configurable and covered by a test.
- [ ] Registration and reset responses do not reveal whether an email exists (enumeration safety); tested.
- [ ] Access tokens stay short-lived; refresh tokens are opaque, stored as SHA-256 only, single-use with reuse detection (ADR-0010 S1), re-checked against lockout/email confirmation on every refresh and capped at 20 live families per user; logout, password reset, deletion request and account purge revoke/delete every family and also change the security stamp. Any change to token lifetime or rotation is an ADR-level change.
  - [x] S2 wired and tested with fakes (developer run): web portal tab ownership (`WebTokenStore` + `TabOwnership`, duplicated tab starts signed out, local clear only), refreshes under `RefreshLock`, landing routes unaffected (`mobile/test/portal/tab_startup_test.dart`).
  - [x] Run live in headless Chromium against the real API (developer run, not independently verified): reload keeps session, sign-out revokes (old refresh token then 401), duplicated tab simulated by copying sessionStorage, CMS parallel 401s share one refresh.
  - [ ] Only compile-checked or untested: the `navigator.locks` implementation in other browsers (Safari, Firefox), the browser's real "Duplicate tab" action, bfcache restores, reload racing the old page's lock release under load, `LegacyRefreshTickets` switch-off ~30 days after deploy.
- [ ] Email confirmation is required before sign-in where ADR-0003 says so; the development email sender is registered only in Development and startup fails elsewhere.
- [ ] Parent PIN: stored as a slow hash only, verified server-side, attempts limited, how a PIN change is protected is verified against ADR-0003 (current PIN or account password) and the code, not assumed.

## 2. Authorisation (every endpoint)
- [ ] The endpoint has an explicit auth attribute/policy; anonymous endpoints are listed on purpose (public release catalog, report intake) and nothing else is anonymous.
- [ ] Family and profile ids are derived from the authenticated user, never trusted from the client (ADR-0003). A negative test shows family A cannot read or change family B (IDOR check) for every new resource.
- [ ] Staff actions check the role server-side (Author, Reviewer, Publisher, Admin as in ADR-0004); UI hiding is not an access control. The independence rule (author of the current revision cannot approve while another reviewer exists; self-approval recorded when the founder is the only reviewer) still holds.
- [ ] Premium content and Admin grants go through the entitlement service (ADR-0009); no client-supplied "is premium" flag is trusted; grants are audited.
- [ ] A parent-gated action (settings, deletion, export, any future purchase) is enforced on the server where it matters, not only by the mobile gate dialog. *Known (D7, option A chosen 2026-12-30):* profile add/edit (profiles screen and dashboard)/delete are gated on the client only; a server-enforced gate token (option D) was not chosen.

## 3. Input, output and injection
- [ ] Request bodies are validated (length, enum, GUID, range); unknown properties are rejected on closed-schema endpoints (events, reports).
- [ ] Body size caps exist on anonymous endpoints (report intake: 1 KB per ADR-0005).
- [ ] Queries use EF Core parameters; no string-built SQL. Raw SQL (migrations, triggers) is reviewed by hand and run against real PostgreSQL (CI job `migrations-postgres`).
- [ ] Angular templates bind text, never `innerHTML`/`bypassSecurityTrust*` without a written reason; Flutter does not render server HTML.
- [ ] Error responses return a problem code, never stack traces, SQL or internal ids of other families.

## 4. Secrets and configuration
- [ ] The bootstrap Admin password (`Identity:BootstrapAdmin:*`) comes from an environment variable or user-secrets, never a committed file.
- [ ] No secret, key, connection string or token in the repository, logs, test fixtures or reports (hooks scan written files; still check the diff).
- [ ] Release signing key comes only from `Content:Signing:PrivateKeyPem` (env/secret store); `Content:Signing:Required=true` in production (ADR-0004 addendum).
- [ ] New config keys have a safe default and are documented where they are read; production-only requirements fail at startup, not at first request.
- [ ] CORS origins, forwarded-headers and HTTPS/HSTS are set per environment. IP-based rate limits need forwarded-headers config behind a proxy (`ForwardedHeaders` section, see SCAFFOLD.md; mechanism done and tested, ADR-0003/0005). **[open decision]** hosting not chosen, so the real per-environment values are still to be set.

## 5. Data protection
- [ ] Personal data is minimised: no field added "just in case". Each new column states owner module, purpose and retention.
- [ ] Deletion paths cover new data: profile delete, account delete, the 30-day purge, and the device queue (see `CHILD_PRIVACY_CHECKLIST.md`).
- [ ] Modules do not read each other's tables; cross-module needs use SharedKernel ports (`ModuleBoundaryTests` stays green).
- [ ] Migrations are reversible or have a documented rollback; destructive migrations need Viktor's approval. Migrations are not applied at startup (known).
- [ ] Data at rest/in transit: TLS everywhere outside local dev; on-device secrets use secure storage (tokens, PIN state), not plain preferences.

## 6. Content integrity (releases)
- [ ] Releases stay immutable (DB trigger on `content_release`), have a checksum, and are ES256-signed when a key is configured.
- [ ] Client checksum verification is not weakened. Signature verification on the device is **[open decision]** (needs crypto package and shipped public key); until decided the signature is stored, not verified. Do not describe unsigned or unverified releases as tamper-proof.

## 7. Dependencies and supply chain
- [ ] A new package is justified in the PR and, if it is a new dependency class (crypto, analytics, SDK), covered by an ADR first (CLAUDE.md routing). No analytics/ad SDK in the MVP.
- [ ] Version pinned via lock file; no packages from unofficial sources; license acceptable.
- [ ] Known-vulnerability check run for the changed ecosystem (`dotnet list package --vulnerable`, `npm audit`, `flutter pub outdated`) and results recorded; not run = Not executed.

## 8. Logging and monitoring
- [ ] Logs carry event type, ids and status codes only. No email, password, token, PIN, names, free text or IPs in logs (IPs live in memory only for rate limiting).
- [ ] Security-relevant events (failed login lockout, role change, entitlement grant/revoke) are auditable; entitlement grants are audited in the Billing audit table. Audit retention is pending legal.
- [ ] No duplicate logging of the same error per layer.

## 9. Known accepted trade-offs (re-check, do not silently widen)
CMS tokens in `sessionStorage`; refresh tokens rotate on use (ADR-0010: S1 backend and S2 clients, CMS, mobile and web portal, done) but staff-disable revocation waits for the staff endpoint, and legacy stateless tickets are accepted once until `Identity:LegacyRefreshTickets` is turned off (about 30 days after deploy); access tokens valid until expiry (15 min); release checksum is not tamper-proof without signature verification; role removal valid until token expiry; no staff list/disable endpoint; anonymous report spam bounded only by rate limits and collapse. A change that worsens one of these needs an ADR note.

## 10. Reviewer sign-off
- [ ] Sections 1-8 evaluated or marked N/A with reason.
- [ ] Findings recorded with severity; no open Critical/High (merge rule in `CLAUDE.md`).
- [ ] Tests for security behaviour reported as executed-passed / failed / not executed.
