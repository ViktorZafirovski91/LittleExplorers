# F06 Entitlement Service — Implementation Plan (Draft)
Brief: [FEATURE_MASTER_BRIEF.md](FEATURE_MASTER_BRIEF.md). Status: Draft, awaiting ADR-0009 (Proposed, architect). ADR-0008 (PR 53) is separate.

## Scope
**In:** F06-R1, R2, R8; R9 only the audited manual/promo grant. **Out (stay Not started):** R3-R7, R10, R11, any payment provider (Paddle, Apple, Google), webhooks, receipts, checkout. The provider choice is Viktor's and this plan does not settle it. The model must be provider-agnostic: source is a value, `provider reference` is a nullable string.

## Existing code (do not rebuild)
- Port `IEntitlementReader.HasPremiumAsync` + `StubEntitlementReader`: `SharedKernel/Entitlements.cs`. Caller: `Content/Endpoints/PublicEndpoints.cs:104`. Stub registered via `TryAddSingleton` in `ContentModule.cs:68`.
- `IProfileLimitProvider` + `ConfiguredProfileLimitProvider` (default 1): `Identity/Services/Policies.cs`; used in `ProfileEndpoints.cs:62`; registered `TryAddScoped` in `IdentityModule.cs:76`.
- `BillingModule` is empty (`AddBillingModule`, `MapBillingEndpoints`). Staff roles: `SharedKernel/Staff.cs` (`StaffRoles`).
- Modules must not reference each other (architecture tests); cross-module only via SharedKernel ports.

## Open questions for ADR-0009 (architect)
1. Tables: `entitlements` (R2 fields) and an append-only `entitlement_audit`; one row per source per family?
2. Audit: same-transaction write, fields (actor, action, before/after, reason, time), retention, no child data.
3. Source precedence ("highest wins", brief: rule to be specified): rank of plans (Family > Premium > Free) and tie-break between sources; does an expired or revoked row count?
4. Grant authorisation role: Admin only, or a new Support role in `StaffRoles`? (Brief names "Support".)
5. Profile-limit port location: move/add `IProfileLimitProvider` (or a general `IPlanLimits`) in SharedKernel so Billing can implement it; Identity keeps the config provider as fallback.
6. Caching: none vs short in-memory TTL; invalidation on grant; p95 < 200 ms target.
7. DI order: Billing must override the stubs (`Replace`, or register before the `TryAdd`s). Which wins when both are present?
8. Plan-to-limits mapping (Free 1 profile, Family 4, Premium ?). The brief table says Premium has no profile count, so confirm the Premium limit. Also confirm Family API shape.

## Slices
### S1 Domain, tables, migration, reader replaces stub (R1, R2)
Files: new `Billing/Domain/` (Entitlement, Plan, Source, Status), `Billing/Data/BillingDb` + migration, `Billing/Services/EntitlementService : IEntitlementReader`, `BillingModule.AddBillingModule` DI, host wiring.
Acceptance:
- A family with no row, or only expired/revoked rows, gets `HasPremiumAsync == false`; an active Premium or Family row gives true.
- With two active sources, the higher plan wins (per ADR-0009).
- API: `/content/releases/{language}/latest/full` returns the premium denial for a free family and the full release for a family with an active row. Existing `PremiumGateTests` still pass.
- The stub is not selected when Billing is registered; the config flags still work when it is not (dev).
- Architecture tests pass: Billing references only SharedKernel.

### S2 Plan limits and family read endpoint (R1, R8)
Depends on S1 and ADR-0009 Q5. Files: SharedKernel port, `Billing/Services/PlanLimitProvider`, `Billing` endpoint `GET /api/v1/billing/entitlement` (parent auth, own family only), small touch in `IdentityModule.cs` and `Policies.cs`.
Acceptance:
- API: a free family creating a 2nd profile gets the existing limit error (409/validation as now); the 1st succeeds.
- A Family-plan family can create up to 4 and is refused the 5th.
- Changing the entitlement changes the limit with no Identity code change.
- GET returns plan, status, expiry and source, but no provider internals; 401 anonymous; another family's data is never returned.
- Existing profile tests still pass with config default 1.

### S3 Audited manual/promo grants (R9, partial R2 audit)
Depends on S1 (can run in parallel with S2 on disjoint files). Files: `Billing/Endpoints/GrantEndpoints.cs`, `Billing/Services/GrantService`, audit table writes, role policy per Q4.
Acceptance:
- API: a grant without a reason (empty, whitespace) is rejected 400; with a reason and an authorised staff role it creates an entitlement (source manual or promo, start and expiry set) and exactly one audit row (actor, reason, before/after).
- Revoke or expiry change also writes one audit row; no change leaves no row.
- Non-staff and wrong-role callers get 403, and no row is written.
- After a grant, S1/S2 behaviour (premium content open, profile limit) reflects it.
- Reason is free text from staff only; it is never logged to analytics.

## Parallelism and order
S1 first (blocks both). S2 and S3 then in parallel (disjoint files, except for the shared DI/host wiring, so merge S1 first). Start nothing before ADR-0009 is approved.

## Risks
- DI override order with `TryAdd` can silently keep the stub in production. Add a test that resolves the reader in the full host.
- Precedence rule drift: a single pure function, unit-tested with a table of cases.
- Moving the profile-limit port touches Identity (F01, Done); keep the change small and the tests green.
- A premium flag stuck on after expiry: reader must compare expiry with the clock (inject `TimeProvider`).

## Tests needed
Unit: precedence, expiry, status. Integration (Testcontainers/real DB as existing suites): migration applies, grant and audit transaction atomicity. API: criteria above (brief acceptance 5 and 7). Report tests as executed-passed/failed/not executed. On completion `reviewer` updates the Traceability rows (R1, R2, R8 Done; R9 partial) and `CODE_MAP.md`.
