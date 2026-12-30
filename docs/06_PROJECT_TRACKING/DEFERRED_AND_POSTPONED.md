# Deferred and postponed items
Updated: 2026-12-23 · Source: tracker artifact, ADR-0001..0009, feature briefs, `CURRENT_STATUS.md`, merged PRs up to #97.
Link, don't copy: details live in the linked ADR or brief. Decider is **Viktor** unless stated. Agents do not chase these decisions (see project memory); work on unblocked backlog tasks instead. Option papers (options, cost, recommendation, what each unblocks; none settles anything): translation engines [C1](../01_ARCHITECTURE/DECISION_PAPERS/DP-C1-translation-engines.md), font [C2](../01_ARCHITECTURE/DECISION_PAPERS/DP-C2-font.md), signature verification [C3](../01_ARCHITECTURE/DECISION_PAPERS/DP-C3-signature-verification.md), the nine F04 questions [C4](../01_ARCHITECTURE/DECISION_PAPERS/DP-C4-f04-design-questions.md).

## 1. Deferred by Viktor
| Item | Why deferred | Blocks | Decider |
|---|---|---|---|
| **Payments** (provider, web vs in-app purchase, MKD vs EUR, VAT, trial) | Viktor, 2026-12-15: go without payments for now. [ADR-0008](../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0008-f06-payment-provider.md) stays Proposed; 7 questions open | F06 R3-R7, R10, R11 (provider webhooks, receipts, lifecycle); F05-R4 plan/billing; real premium purchase (only Admin grants unlock premium) | Viktor |
| **Hosting and API address** (provider, region, domain, budget, https) | Viktor, 2026-12-23: for now the app runs locally. Direction (cheap EU host plus managed PostgreSQL) is recorded in [ADR-0013](../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0013-hosting-cheap-eu-host-managed-postgres.md), which stays Proposed | Any deployment or beta, CD workflow, release-build https, real `ForwardedHeaders` values, email sender domain. Local development and testing are not blocked (https tunnel doc) | Viktor |

## 2. Open founder decisions (not yet made)
Option papers with recommendations for portal stack, offline, hosting/API address and email: [DECISION_PAPERS](../01_ARCHITECTURE/DECISION_PAPERS/README.md) (2026-12-15). They settle nothing.

| Item | Why open | Blocks | Source |
|---|---|---|---|
| **Parent portal stack** (Angular vs Flutter Web) | Re-opens ADR-0001 question | F01 web UI, F05 web, F03-R9 web | ADR-0001, Master Brief |
| **Offline in MVP or v1** (grace period, pack size, local DB and encryption ADR) | Founder decision after sizing | F07 (R1-R8) | [F07 brief](../02_FUNCTIONALITY/F07_OFFLINE_SYNC/FEATURE_MASTER_BRIEF.md) |
| **Translation engines and commercial terms** | Not chosen | F02-R4 back-translation and two-engine checks (rule-based part is done, PR #46) | F02 brief, ADR-0006 |
| **Email provider and sender domain** | Local fake sender only | F01 production, email confirmation deep link | F01 brief |
| **Font** for Cyrillic/Latin glyphs, with licence | Not picked, by instruction | F03-R8 search quality, F04 | PR #37, ADR-0007 S6 notes |
| **Release signature verification in the app** (needs crypto package and shipped public key) | Signature stored, not verified, by instruction | On-device release integrity, F07 content packs | PR #34, ADR-0007 S6 notes |
| **F04 design questions** (ADR-0007, 9 questions: "meaningfully viewed", free-tier size, locked-item teaser, quiz rules, related logic, rewards, fallback-demand signal, 13-month event retention, daily question scope) | ADR-0007 still Proposed; slices S1-S6 were built on its recommended answers | ADR-0007 acceptance; answers could change built F04 behaviour; fallback-demand signal also blocks F03-R6 | [ADR-0007](../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md) |

## 3. Other decisions waiting on Viktor
| Item | Blocks | Source |
|---|---|---|
| Illustration approach, media storage and CDN, licensing | F02-R6 media and rights register, F04 illustrations | F02 brief |
| Store accounts, CI/CD deployment (hosting itself is deferred, see section 1) | Any deployment or launch (nothing deploys automatically) | CURRENT_STATUS |
| First subject reviewers and Macedonian language reviewers | B5 content authoring (150-200 questions) | ADR-0002, CURRENT_STATUS |
| Account-status endpoint (so "Cancel deletion" only shows when pending) | F01-R6 mobile polish | PR #32 |
| Export file save/share (package choice; today copy as text) | F01-R6 mobile | PR #32 |
| Staff note retention policy (reader notes purge at 12 months) | F02-R8 policy wording | ADR-0005 |
| Legal: consent method per market, privacy policy with retention periods, trademark "WHY?", legal entity, third language | Public launch, expansion | Master Brief |

## 4. Postponed work (scoped out for now, not decision-blocked)
| Item | Why postponed | Depends on |
|---|---|---|
| F07 offline and sync (not started) | "MVP if feasible" | Offline decision, signature verification, F06 core |
| ~~F05-R5 report-from-dashboard~~ | Built 2026-12-15 (PR 63), pending device check | none |
| F03-R6 demand logging | Needs backend endpoint (ADR-0007 Q7) | Viktor's answer |
| F03 side-by-side bilingual layout | Needs UX testing | Real users or device |
| F02-R4 time-unit check gap | Known gap, follow-up | Developer task, unblocked |
| F06 follow-ups: atomic profile-limit check, family-existence check on grants, expiry cap, startup guard without Billing DB, audit retention | Left from PRs #55-#57; audit retention needs legal | Mostly unblocked |
| Per-profile bilingual setting | Device-wide by assumption; per-profile needs a backend field | Product call |
| Known trade-offs: CMS tokens in sessionStorage, refresh-token rotation S1 backend implemented (ADR-0010; client slice S2 and turning off `Identity:LegacyRefreshTickets` ~30 days after deploy pending), checksum not tamper-proof, IP rate limit behind proxy needs per-environment `ForwardedHeaders` values (config mechanism implemented; values wait for hosting) | Accepted for now | Hardening before launch |
| ~~Security checklist and quality docs (`docs/05_QUALITY`)~~ | Written 2026-12-15 (`docs/05_QUALITY/`) | none |
| Agent ecosystem evaluation (Stage 2) | EVALUATION log empty | After code exists |
| Beta with real families, pricing validation | After child and parent basics | Payments deferred, so pricing tests wait too |

## 5. Verification debt (not decisions, but not done)
- No device or emulator has run the Flutter UI (widget tests only). A step-by-step plan with devices, 70+ cases and a results table is ready: [MOBILE_DEVICE_TEST_PLAN.md](../05_QUALITY/MOBILE_DEVICE_TEST_PLAN.md) (not executed yet). Plan finding TC-00: the missing Android INTERNET permission is fixed ([PR 75](https://github.com/ViktorZafirovski91/littleexplorers/pull/75)); the API default is still plain http, so a release build still cannot use an http address until hosting/https is decided (Viktor). Open: mid-range Android performance (< 2 s), TalkBack and accessibility check (ADR-0007 S6).
- Macedonian labels (report button, bilingual view, and all other mobile labels) need a native-speaker check. Review sheet and instructions are ready: [MK_LABEL_REVIEW](../05_QUALITY/MK_LABEL_REVIEW/README.md) (170 rows). Waiting for a reviewer; corrections are applied in a separate change.
- F02-R8 not independently re-QA'd. Release signing key not configured, so releases are unsigned until it is.
- Many backend changes were authored without a .NET SDK; CI is the only evidence.

## Out of scope for MVP (Master Brief)
AI chat, school accounts, extra languages, ads.
