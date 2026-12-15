# Quality checklists
Reusable checklists for review and release. They **link to** the ADRs and briefs that hold the decisions; they do not restate requirements (see the single-source-of-truth table in `CLAUDE.md`). A checklist item says *what to verify*, never *what was decided*.

| Checklist | Use it when | Used by |
|---|---|---|
| [SECURITY_CHECKLIST.md](SECURITY_CHECKLIST.md) | Any change touching auth, data access, endpoints, config, secrets, dependencies, or releases | `developer` (before handoff), `reviewer` (code-review skill), `architect` (ADR security section) |
| [CHILD_PRIVACY_CHECKLIST.md](CHILD_PRIVACY_CHECKLIST.md) | Any change that stores, sends, logs or shows data about a child or family, or adds analytics/events | same, plus Viktor for legal-dependent items |
| [RELEASE_QUALITY_CHECKLIST.md](RELEASE_QUALITY_CHECKLIST.md) | Closing a slice (`QUALITY_GATES.md` gates 4-7) and before any public release or beta | `qa`, `reviewer`, Orchestrator |
| [MOBILE_DEVICE_TEST_PLAN.md](MOBILE_DEVICE_TEST_PLAN.md) | Running the built mobile slices (F01, F03, F04, F05, F02-R8) on real phones; results table to fill | Viktor or a tester, then `qa` for defects |
| [RELEASE_TESTING_OVER_HTTPS_TUNNEL.md](RELEASE_TESTING_OVER_HTTPS_TUNNEL.md) | Testing a **release** mobile build on a phone before hosting exists (https tunnel to the local backend) | Viktor or a tester |

How to apply: copy only the sections that fit the change into the task package or PR description and mark each item **Pass / Fail / N/A (why) / Not executed**. An item is Pass only with evidence (test name, file:line, command output). Findings use the `code-review` severity scale (Critical/High block a merge, see `CLAUDE.md`).

Scope note: these checklists contain no new decisions. Items that depend on open founder decisions (payments, portal stack, offline, signature verification, font, email provider, translation engines, hosting) are tagged **[open decision]** and stay N/A until Viktor decides; see `../06_PROJECT_TRACKING/DEFERRED_AND_POSTPONED.md`.
