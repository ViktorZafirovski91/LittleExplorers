# Decision option papers
Short papers that lay out options for Viktor's open infrastructure decisions. They are **not ADRs and settle nothing**. When Viktor picks an option, an `architect` writes the ADR (see `../ARCHITECTURE_DECISIONS/`) and the paper is linked from it.

| Paper | Decision | Unblocks |
|---|---|---|
| [01 Parent portal stack](01_PORTAL_STACK.md) | Angular vs Flutter Web (re-opens ADR-0001 option 2) | F01/F05/F03-R9 web |
| [02 Offline support](02_OFFLINE_SUPPORT.md) | MVP, v1 or minimal now; grace period, packs, local DB | F07 |
| [03 Hosting and API address](03_HOSTING_AND_API_ADDRESS.md) | Where it runs, managed PostgreSQL, https | Any deployment, device testing on release builds. Direction decided 2026-12-23; see [ADR-0013](../ARCHITECTURE_DECISIONS/ADR-0013-hosting-cheap-eu-host-managed-postgres.md) (Proposed) |
| [04 Email provider](04_EMAIL_PROVIDER.md) | Provider and sender domain | F01 production, confirmation deep link |
| [05 Question illustrations](05_QUESTION_ILLUSTRATIONS.md) | Art source, licensing, budget, storage/CDN, offline images | F02-R6 media, F04 illustrations, F07 pack size |
| [DP-F01-D6-D7](DP-F01-D6-D7.md) | F01 export/purge completeness (Learning, Billing) and parent gate on profile add/edit/delete | F01 acceptance 5 and 6, privacy text |

Constraints common to all: bootstrapped (about EUR 2.4-4.1k initial, about EUR 300/month, infra target EUR 50-100/month, plan section on hosting), solo founder-developer, North Macedonia first, child-data minimisation. Sources: `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`, `../SYSTEM_ARCHITECTURE.md`, `../../06_PROJECT_TRACKING/DEFERRED_AND_POSTPONED.md`.
