# ADR-0009: Provider-agnostic entitlement service for F06 (R1, R2, R8, audited grants R9)
Status: Accepted (Viktor, 2026-12-11, "ok" with the defaults below: Premium 1 profile, Admin-only grants, grants must expire, audit kept while the family exists, legal check pending) · Date: 2026-12-11 · Deciders: Founder

## Context
F06 (`../../02_FUNCTIONALITY/F06_SUBSCRIPTIONS_ENTITLEMENTS/FEATURE_MASTER_BRIEF.md`) needs one place that answers "what can this family access?" (R1) whatever the source. Plan: `ENTITLEMENT_SERVICE_PLAN.md` (slices S1-S3). **Not decided here:** payment provider, checkout route, webhooks, receipts, reconciliation (R3-R7, R10, R11); that is ADR-0008 (Proposed, Viktor's). Providers will later write rows through this service as source adapters; nothing below depends on which one.
Evidence: `IEntitlementReader.HasPremiumAsync` + stub in `SharedKernel/Entitlements.cs`, used by Content (`PublicEndpoints.cs:104`, stub via `TryAddSingleton`, `ContentModule.cs:68`). Profile limit is `IProfileLimitProvider` inside Identity (`Policies.cs`, default 1, `TryAddScoped`, `IdentityModule.cs:76`). `BillingModule` is empty. Modules reference only SharedKernel (ADR-0001). Staff roles: Author, Reviewer, Publisher, Admin (`Staff.cs`). No family-existence port exists.

## Options considered (per question)
1. **Rows.** (a) one row per family, overwritten (loses history, cannot hold two sources); (b) **one row per grant/subscription, plus append-only audit** (chosen: multiple sources coexist per the brief).
2. **Audit.** (a) application log (not queryable, not atomic); (b) **audit table written in the same DB transaction** (chosen).
3. **Precedence.** (a) latest row wins (a manual grant could hide a paid Family plan); (b) **highest plan wins among currently effective rows** (chosen).
4. **Grant role.** (a) Admin only (chosen as default); (b) new `Support` role (the brief names Support; needs Identity to issue it).
5. **Limits port.** (a) Billing references Identity (forbidden); (b) **move `IProfileLimitProvider` to SharedKernel**, Billing implements, Identity keeps `ConfiguredProfileLimitProvider` as `TryAdd` fallback (chosen); (c) general `IPlanLimits` now (speculative; adds downloads before F07).
6. **Cache.** (a) **none** (chosen: one indexed query per request, memoised per request scope); (b) TTL cache (stale premium after revoke, needs invalidation across instances).
7. **DI.** (a) `TryAdd` order luck (silently keeps stub); (b) **Billing registers with `Replace`**, so it wins in any order (chosen).
8. **Limits.** Free 1, Family 4 (brief). Premium is not stated; see Questions.

## Decision
### 1. Tables (schema `billing`, EF Core, own migration; no cross-module FKs, `family_id` is a plain GUID)
`entitlement`: `id`, `family_id`, `plan` (Free|Premium|Family), `source` (web|apple|google|school|promo|manual; text, checked), `status` (active|revoked), `starts_at`, `expires_at` (null = no end, only for provider sources), `provider_reference` (nullable text, opaque), `verified_at` (null), `cancel_at_period_end` (bool), `created_at`, `updated_at`, `row_version`.
Indexes: `(family_id)` (the read path); unique `(source, provider_reference)` where `provider_reference is not null` (later idempotency anchor for provider events). Free is the absence of a row, never stored.
`entitlement_audit` (append-only): `id` (identity), `entitlement_id`, `family_id`, `occurred_at`, `actor_type` (staff|system), `actor_user_id` (nullable GUID), `action` (granted|revoked|expiry_changed|plan_changed|status_changed), `before`/`after` (jsonb, only plan, source, status, starts, expires; never provider payloads), `reason` (text; required for staff). Index `(family_id, occurred_at)`. A DB trigger rejects UPDATE and DELETE. No child names, profile ids, emails or IPs; staff are identified by user id only. Reason is staff free text: shown to staff only, never in logs or analytics, and the form says "no child or parent names".
R2 fields not stored yet (renewal dates, grace, price) arrive with ADR-0008 as additive columns.

### 2. Precedence (single pure function `EntitlementResolver.Resolve(rows, now)`, table-tested)
A row is *effective* iff `status=active` and `starts_at <= now` and (`expires_at` is null or `now < expires_at`). Expired and revoked rows never count; `cancel_at_period_end` rows stay effective until expiry. Winner = highest plan (Family > Premium > Free); ties: later `expires_at` (null = latest), then source order web, apple, google, school, promo, manual. No effective row = Free. Clock is an injected `TimeProvider`.

### 3. Audit atomicity
Grant, revoke and expiry change run in one transaction: row change + exactly one audit row, or neither. A call that changes nothing writes no row. Provider adapters later use the same `EntitlementService` methods with `actor_type=system`.

### 4. SharedKernel port changes (additive)
- `IEntitlementReader` keeps `HasPremiumAsync` and gains `GetAsync(familyId): EffectiveEntitlement(Plan, Status, ExpiresAt, Source, CancelAtPeriodEnd)`.
- `IProfileLimitProvider` moves to SharedKernel (same signature); `PlanLimits` maps plan to profiles: Free 1, Family 4, Premium per Questions. Billing's `PlanLimitProvider` implements it. Identity edits are limited to the using and registration.
- `IFamilyDirectory.ExistsAsync(familyId)` (new, Identity implements) so a grant cannot target an unknown family. Mark: assumption, no existing port found.
- Stub stays for hosts without Billing (tests, dev). A host test resolves both ports from the full host and asserts the Billing types (guards the `TryAdd` risk).

### 5. API (`/api/v1/billing`, bearer)
- `GET /entitlement`: parent token, own family only; returns plan, status, expiresAt, source, cancelAtPeriodEnd, maxProfiles. No provider reference. 401 anonymous.
- `POST /admin/families/{familyId}/grants` `{plan, source: manual|promo, expiresAt, reason}` -> 201. Reason trimmed, non-empty, max 500; expiry required and in the future; plan Premium or Family.
- `POST /admin/entitlements/{id}/revoke` `{reason}` and `PUT /admin/entitlements/{id}/expiry` `{expiresAt, reason}`.
Admin routes need the role policy (Admin by default); wrong role 403, no row written. Server enforcement stays at the existing call sites (content `/full`, profile create); none trusts a client plan.

### 6. Caching and performance
No cross-request cache. Reader does one query by `family_id` (few rows) and resolves in memory; target p95 < 200 ms holds trivially. Per-request memo only. Revisit if measured p95 or load says otherwise; revocation is then immediate, which is the safe side.

### 7. Slices and tests (as plan)
S1 domain, tables, resolver, reader replaces stub (R1, R2). S2 limits port, `GET /entitlement` (R8). S3 grants and audit (R9). S1 first; S2 and S3 parallel. Tests: resolver table (expiry boundary, revoked, ties, null expiry); real-DB integration (migration, atomic audit, trigger blocks update/delete, rollback leaves no half state); API tests per plan acceptance (free 2nd profile refused, Family 5th refused, premium `/full` opens after grant, no reason 400, foreign family never returned); host DI test; architecture tests unchanged.

## Consequences
+ Providers plug in later without touching Content or Identity; premium and limits change from data. + Full audit of every state change. - Identity (F01, Done) gets a small port move. - Dev flag `Learning:AllPremiumOpen` stops working in a host with Billing (assumption; add a dev-only config option if wanted). - Hard-coded plan-to-limit map until pricing tests finish. Would change the decision: TTL cache if p95 fails; separate Support role once staff exist.

## Questions for Viktor (recommended default first)
1. Premium profile count: **1** (individual; Family sells extra profiles) or more? 2. Grant role: **Admin only** now, add Support later, or add Support now? 3. Grant expiry mandatory, and a maximum (default: **mandatory, no maximum set**)? 4. Retention of audit rows: default **keep while the family exists**; on family purge keep rows anonymised only if accounting/legal needs it (confirm). 5. Free-tier size beyond 1 profile stays with F06 open question, unchanged here. 6. Confirm ADR-0008 stays independent (nothing here picks a provider).
