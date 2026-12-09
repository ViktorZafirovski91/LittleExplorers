# ADR-0002: Free machine-translation drafts with mandatory human review
Status: Accepted (founder decision) · Date: 2026-12-09 · Deciders: Founder
## Context
No budget for paid translators. Children's content must be accurate. Macedonian machine translation is the weak direction.
## Options considered
1 Paid human translation (rejected: cost). 2 Publish raw machine translation (rejected: child-safety/trust). 3 Free machine draft + automatic checks + founder review + free community review (chosen).
## Decision
Content states `machine_draft → founder_checked → approved`; only `approved` is shown to children. Write source in the founder's strongest language, machine-translate the other. Automatic checks: back-translation drift, two-engine disagreement, glossary/number match. Use only tools whose licence permits commercial use (not Meta NLLB); confirm provider terms before building.
## Consequences
Near-zero cash cost; founder review ≈ 20 h for the MVP library; founder is a single point of failure. Pay a native reviewer for top content once revenue exists.
