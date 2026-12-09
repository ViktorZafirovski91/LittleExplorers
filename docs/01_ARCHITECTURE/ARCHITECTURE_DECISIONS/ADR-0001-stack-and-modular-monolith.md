# ADR-0001: Flutter + Angular + ASP.NET Core modular monolith on PostgreSQL
Status: Accepted (founder decision in business plan §9) · Date: 2026-12-09 · Deciders: Founder
## Context
Solo founder with .NET background, bootstrapped, MK/EN launch, mobile + web + CMS. Source: business plan §9.
## Options considered
1 Flutter + Angular + ASP.NET Core monolith (chosen). 2 Flutter for mobile and web portal, Angular only for CMS/SEO pages (reduces UI stacks). 3 Microservices (rejected: operational cost).
## Decision
Option 1 as the baseline; modules: Identity/Family, Content, Learning, Billing/Entitlements, Media. Server is authoritative for entitlements and progress. Re-open the two-frontend question (option 2) at the start of web-portal work (open question in the Master Brief).
## Consequences
+ Familiar stack, simple ops. − Two UI codebases for one developer; no shared UI code. Mitigation: generated API clients from OpenAPI; keep web surfaces small.
