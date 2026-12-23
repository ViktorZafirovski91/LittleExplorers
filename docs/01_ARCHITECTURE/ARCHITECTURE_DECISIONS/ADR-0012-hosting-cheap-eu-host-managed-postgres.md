# ADR-0012: Hosting on a cheap EU host with managed PostgreSQL, API on `api.<domain>` over https
Status: **Proposed** (direction decided by Viktor on 2026-12-23; provider, region, budget ceiling and domain are **not** chosen, so this ADR is not Accepted) · Date: 2026-12-23 · Deciders: Founder (Viktor)

## Context
- Nothing is deployed; CI builds and tests only. Source paper: [03 Hosting and API address](../DECISION_PAPERS/03_HOSTING_AND_API_ADDRESS.md) (prices there are planning ranges, not quotes).
- **Decided (Viktor, 2026-12-23, [PR 95](https://github.com/ViktorZafirovski91/littleexplorers/pull/95), `FOUNDER_DECISIONS_2026-12-23.md`):** paper 03 option C: app on a cheap EU host plus a managed PostgreSQL database, about EUR 25-50 a month (estimate), API on `api.<domain>`, https only.
- Constraints: bootstrapped, solo founder, infra target EUR 50-100/month ([master brief](../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md)); children's family accounts, so EU region and a processor agreement; processors must be listed in the privacy policy.
- Facts from the code (read, not run): PostgreSQL 16 target; one connection string per module (`ConnectionStrings:Identity|Content|Learning|Billing`); migrations are **not** applied at startup; in-process background services (`AccountPurgeService`, `EventRetentionService`, `ReportNotePurgeService`, `StaffBootstrapper`) mean the app should run as an always-on instance, not scale-to-zero; outside development, resolving `IEmailSender` throws unless one is registered (paper 04); this fails on the first request that needs it (e.g. registration), not at process start, so a deploy smoke test must exercise it; `ForwardedHeaders` config (PR 80) needs real proxy values; the mobile default API URL is `http://10.0.2.2:5000` and Android blocks cleartext, so a release build needs an https `API_BASE_URL`.

## Decision (proposed)
1. **Topology:** one containerised API instance (the existing modular monolith, [ADR-0001](ADR-0001-stack-and-modular-monolith.md)) on a low-cost EU host (small VM or simple container PaaS), always on; **managed PostgreSQL 16 in the same EU region**, reached over a private network or TLS-required public endpoint. One database, one schema per module as today.
2. **Address and TLS:** one registered domain; the API at `api.<domain>`, certificate from the platform or Caddy/Let's Encrypt, https only, HTTP redirects to https, HSTS once stable. No cleartext exception in the Android manifest. Mobile builds set `--dart-define=API_BASE_URL=https://api.<domain>`.
3. **Config:** secrets (connection strings, token keys, email credentials) as host environment secrets, never in the repo or logs. `ForwardedHeaders:KnownProxies/KnownNetworks` set to the host's real proxy; the API has no CORS today; when an origin needs it, the deployment slice adds an allow-list limited to the CMS/portal origins.
4. **Database operations:** managed backups with point-in-time restore where the plan offers it; a restore tested once before launch; migrations run as an explicit deploy step (a CI job or one-off command), not at app startup; least-privilege app role.
5. **Delivery:** a CD workflow (build image, run migrations, deploy) is a **follow-up slice** after the provider exists; this ADR does not add it. Manual first deploy is acceptable for a beta.
6. **Portability:** stay on plain containers and standard PostgreSQL (no provider-specific services), so the app tier can move later; the database is the sticky part, so dump/restore is the exit path.

## Options considered (from paper 03)
- **A. Single VM with Docker Compose including PostgreSQL** (EUR 5-15): cheapest, but backups and patching are ours; kept only as the fallback if the budget ceiling is lower than option C.
- **B. Managed container platform plus managed PostgreSQL** (EUR 40-100): least ops, uses most of the budget.
- **C. Cheap app host plus managed PostgreSQL only (chosen direction)** (EUR 25-50): the hard part (backups) is handled, the app tier is cheap and movable. Cons: two bills, some cross-provider latency if the two are at different providers (prefer the same provider and region).

## Consequences
+ https unblocks release-build device testing (TC-00), beta, CD and the email domain. + Managed backups protect family accounts. - Recurring cost and a new processor to list in the privacy policy. - Always-on app instance is slightly dearer than scale-to-zero. - Single instance is a single point of failure for the app tier (acceptable pre-launch; revisit with load or paid users).

## Deferral (Viktor, 2026-12-23)
Viktor: "for now it will be run locally". Hosting is **deferred**: no domain, provider, region or budget ceiling is needed now, and nothing is deployed. Development and device testing continue locally (https tunnel per the release-testing doc). This ADR stays **Proposed** and is picked up when a first deployment or beta is planned.

## Not decided here: what Viktor must still supply
1. **Domain name** (shared with the email sender domain, paper 04, and signed links).
2. **Provider and region** (an EU region; same provider for app and database preferred). Shortlisting and quote checks can start once the budget and domain are known; no provider is recommended here without current prices.
3. **Monthly budget ceiling** (paper 03 estimate EUR 25-50; infra target EUR 50-100). Below about EUR 25 the fallback is option A with a tested off-site backup.
4. Account owner for the host and domain (company or personal, payment card).

Also open and linked: [email provider](../DECISION_PAPERS/04_EMAIL_PROVIDER.md), media storage/CDN (F02 R6, see illustration ADR threads), parent portal stack, offline.

## Acceptance (when later implemented)
API reachable at `https://api.<domain>` with a valid certificate; a release APK signs in over it; migrations applied by the deploy step; a backup restored once into a scratch database; database not publicly open except through the provider's controlled endpoint; privacy policy lists the host and database processors.

## Related
Paper 03 · [SECURITY_CHECKLIST](../../05_QUALITY/SECURITY_CHECKLIST.md) · [RELEASE_TESTING_OVER_HTTPS_TUNNEL](../../05_QUALITY/RELEASE_TESTING_OVER_HTTPS_TUNNEL.md) (interim) · PR 80 (ForwardedHeaders)
