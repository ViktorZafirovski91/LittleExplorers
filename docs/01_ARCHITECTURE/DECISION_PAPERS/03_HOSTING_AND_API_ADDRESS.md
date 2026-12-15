# Option paper 03: Hosting, managed PostgreSQL and the API address (http vs https)
Status: **Option paper, nothing decided.** Decider: Viktor. Date: 2026-12-15. Prices are rough planning ranges from general knowledge, not quotes: verify before deciding.

## Context
- Nothing is deployed. CI builds and tests only (`.github/workflows`: backend, mobile, web, duplication); no CD.
- Plan (hosting section): single small EU region, containers, infra budget about EUR 50-100/month.
- The mobile default API URL is `http://10.0.2.2:5000` (`mobile/lib/main.dart`, emulator loopback). Android 9+ blocks cleartext http by default in every build type, and no manifest or network security config here allows it (inferred from the manifests, not run). With INTERNET now in the release manifest (PR 75), **a release build cannot reach an http address**, and the http default may fail on a modern emulator too; TC-00 of the [device test plan](../../05_QUALITY/MOBILE_DEVICE_TEST_PLAN.md) will fail until the API has an https address. Development needs an https tunnel or an explicit debug-only cleartext exception (a separate developer task).
- Backend configures X-Forwarded-For/Proto handling (`Program.cs`, no known-proxy list); CORS, HSTS and HTTPS redirect are still per-environment open items in the [security checklist](../../05_QUALITY/SECURITY_CHECKLIST.md). Migrations are not applied at startup; PostgreSQL 16 is the target.
- Child data: prefer EU region; processors must be listed in the privacy policy.

## Options
**A. Single small EU VM with Docker Compose** (API, PostgreSQL, reverse proxy with automatic Let's Encrypt, e.g. Caddy). Pros: cheapest (about EUR 5-15/month), full control, fits budget. Cons: you run backups, patching and monitoring; single point of failure; database backups are your job.

**B. Managed container platform plus managed PostgreSQL in the EU** (e.g. Azure App Service/Container Apps, or a similar PaaS). Pros: automatic TLS, backups and point-in-time restore, less ops, natural for ASP.NET Core. Cons: about EUR 40-100/month for the minimum viable setup (estimate), uses most of the infra budget.

**C. Hybrid: app on a small VM or PaaS, database as a managed PostgreSQL only.** Pros: the part that is hard to get right (backups) is handled; app tier stays cheap. Cons: cross-provider latency and two bills; about EUR 25-50/month (estimate).

**Address (applies to all):** register one domain, put the API on `api.<domain>` with a certificate from the platform or Let's Encrypt, and set the mobile build's `API_BASE_URL` to it. https only; no cleartext exception in the Android manifest. A temporary alternative for device testing: a tunnel (e.g. a dev tunnel) gives an https URL without deploying.

## Recommendation
**C for launch, with https via the platform or Caddy on `api.<domain>`**: managed backups matter most when the data is children's family accounts, and the app tier is easy to move later. If budget is the hard limit, A with a nightly encrypted off-site backup and a tested restore is acceptable. For device testing before any hosting is chosen, use an https tunnel to a local API; it needs no decision.

## What it unblocks
Release-build device testing (https), any deployment or beta, CD workflow, email sending domain (paper 04), store listing privacy details.

## Needs from Viktor
Provider/region preference, budget ceiling per month, and a domain name (also needed for email and signed links).
