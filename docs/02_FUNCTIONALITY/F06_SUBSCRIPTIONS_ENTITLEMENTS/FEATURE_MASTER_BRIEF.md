# Feature Master Brief — F06 Subscriptions and Entitlements
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| F06 | 1.0 | Approved (founder, 2026-12-09); items under Open questions stay unresolved until decided | Founder | 2026-12-09 |

Source: pricing and subscriptions document §1–10, financial assumptions §2, legal checklist §9. Context: `../../00_PROJECT_OVERVIEW/PROJECT_MASTER_BRIEF.md`.

## Purpose and value
Lets families try real value free, then pay for the full library and family features. A central entitlement service keeps access rules independent of any payment provider.

## Scope / out of scope
**In:** plans Free, Premium, Family (Future: School); entitlement service; purchase, renewal, cancellation, refund, restore flows; website and Apple/Google sources; promo and manual grants (audited); price/renewal display; server-side verification; reconciliation.
**Out (MVP):** school licences, referral rewards (v1), trials unless deliberately enabled, ads.

## Plans (hypotheses to test, not decisions)
| Plan | North Macedonia | International | Includes |
|---|---|---|---|
| Free | 0 | €0 | Selected questions in all categories, daily question, basic quizzes, 1 profile, basic progress |
| Premium | 199 MKD/mo · 1,990 MKD/yr | €3.99/mo · €39.99/yr | Full library, all levels, unlimited quizzes (fair use), favourites, progress, audio/downloads as released |
| Family | 299 MKD/mo · 2,990 MKD/yr | €5.99/mo · €59.99/yr | Premium + up to 4 profiles and family summary |

## Actors and permissions
Parent (buys, manages, cancels via the right channel) · Child (no purchase access) · Support (manual grants, audited).

## Main user journeys
1. Parent sees plan options (behind the parent gate) → purchases on web or in the app → access unlocks.
2. Renewal succeeds or fails; failed payment → grace period → expiry per provider rules.
3. Parent cancels (access continues to period end) or restores a purchase on a new device.
4. Support grants temporary access with a recorded reason.

## Functional requirements (all Approved)
- **F06-R1** One **entitlement service** answers "what can this family access?"; features never read a payment provider's status directly.
- **F06-R2** Entitlement record: family id, plan, source (web, Apple, Google, school, promo, manual), start, expiry, status, provider reference, verified-at, renewal/cancellation info, audit history.
- **F06-R3** Purchases are verified server-side (Apple/Google receipts/tokens, provider events); raw card data and CVV are never stored.
- **F06-R4** Provider webhooks are processed idempotently; failures are retried and logged.
- **F06-R5** Lifecycle supported: purchase, renewal, upgrade, downgrade, cancel at period end, payment failure and grace where allowed, refund, chargeback, expiry, restore purchases, family changes.
- **F06-R6** Price, currency, renewal period and cancellation terms are shown before purchase; the effective date of cancellation is explained.
- **F06-R7** Commercial actions require the parent gate (mobile) and a logged-in parent; no purchase prompts in child mode.
- **F06-R8** Plan limits (profiles, premium access, downloads) are enforced server-side from the entitlement.
- **F06-R9** Manual/promo grants require a reason and are audited.
- **F06-R10** Periodic reconciliation compares provider records with internal entitlements and reports mismatches.
- **F06-R11** Subscription analytics (starts, renewals, cancellations, failures, refunds) are aggregated at family level and exclude test accounts.

## Business rules and edge cases
Cancellation ≠ immediate loss of access. Multiple sources can coexist (highest applicable entitlement wins; rule to be specified). Annual discount ≈ 17% vs monthly (check before launch). Refund or chargeback revokes per provider rules. Offline access after expiry is bounded (see F07).

## Dependencies and data ownership
Owns `entitlement` and billing records. Used by F01 (profile limits), F04 (content access), F05 (plan display), F07 (offline validity).

## Security, privacy, performance
Hosted/tokenised payment collection only; webhook signature verification; secrets in secure storage; audit log for all state changes. Entitlement check p95 < 200 ms server-side (target). Compliance: consumer subscription and cancellation rules, VAT, store policies (legal checklist §1/§4/§9).

## Acceptance criteria
1. A verified purchase from each supported channel creates the correct entitlement and unlocks premium content; an unverified or replayed event does not.
2. The same webhook delivered twice creates one entitlement change.
3. Cancelling keeps access until the period end, with the date shown to the parent.
4. A refunded or charged-back purchase revokes access according to the rule.
5. A free profile cannot exceed 1 child profile or access premium content (API-level tests).
6. A restored purchase on a new device re-establishes the entitlement.
7. A manual grant without a reason is rejected, and every grant appears in the audit log.
8. The reconciliation report flags a deliberately mismatched test record.

## Related briefs
F01 · F04 · F05 · F07.

## Open questions
- **Payment provider** that supports a North Macedonian entity, recurring billing and international cards (decision record needed).
- Web checkout vs in-app purchase in mobile apps, and how they map to one entitlement (store rules must be confirmed).
- VAT and digital-service tax treatment; invoicing.
- Trial: offer or not; free-tier size.
- Final prices and annual discount after pricing tests.

## Traceability
Status: Not started / In progress / Done. Code and Tests: paths. Updated by `reviewer` at the end of each change; `planner` checks it before writing a task.
| Requirement | Status | Code | Tests |
|---|---|---|---|
| F06-R1 | In progress (S1 resolver + reader, PR 55; S2 read endpoint) | `backend/src/LittleExplorers.Modules.Billing/Services/EntitlementService.cs`, `EntitlementResolver.cs` | `backend/tests/LittleExplorers.Billing.Tests/`, `LittleExplorers.Content.Tests/PremiumGateTests.cs` |
| F06-R2 | In progress (S1: tables + audit, PR 55; sources other than the model are later slices) | `Billing/Domain/Entities.cs`, `Billing/Data/` (migration `InitialBilling`) | `Billing.Tests/EntitlementServiceTests.cs` |
| F06-R3 | Not started | – | – |
| F06-R4 | Not started | – | – |
| F06-R5 | Not started | – | – |
| F06-R6 | Not started | – | – |
| F06-R7 | Not started | – | – |
| F06-R8 | In progress (S2: profile limit + `GET /billing/entitlement`; profile create is concurrency-safe via the family row's concurrency stamp, `Identity/Endpoints/ProfileEndpoints.cs`; downloads limit not started; tests not yet executed, CI) | `backend/src/LittleExplorers.Modules.Billing/Services/PlanLimitProvider.cs`, `Endpoints/EntitlementEndpoints.cs` | `backend/tests/LittleExplorers.Billing.Tests/EntitlementApiTests.cs`, `HostWiringTests.cs` |
| F06-R9 | In progress (S3: Admin-only grant/revoke/expiry endpoints; unknown family refused 404 via `IFamilyDirectory`; expiry capped at 5 years; no-database host logs one startup warning and does not map the billing endpoints) | `Billing/Endpoints/GrantEndpoints.cs`, `BillingModule.cs` | `backend/tests/LittleExplorers.Content.Tests/GrantApiTests.cs` (not yet executed; CI) |
| F06-R10 | Not started | – | – |
| F06-R11 | Not started | – | – |
