# Independent QA: F06 entitlement core on real PostgreSQL 16 (R1, R2, R8, R9)
Date 2026-12-17 · Reviewed: master @ 97cee58 (includes PRs 54-57, 60) · Scope: Billing module, ADR-0009, staff grants, plan-based profile limit, Content premium gate. Payments (R3-R7, R10, R11) are deferred and were not tested. Requirements: `FEATURE_MASTER_BRIEF.md`. First run of the Billing migration and trigger on PostgreSQL (CI uses SQLite).

## Executed
| Check | Result |
|---|---|
| `dotnet build -warnaserror` (test project) | executed-passed, 0 warnings |
| `dotnet test`, SQLite, no `LE_TEST_PG` (CI mode) | executed-passed: Architecture 21, Api 3, Billing 42 (+16 skipped = the new Postgres tests), Identity 26, Learning 40, Content 228 (4 skipped, existing). Failed 0 |
| Same Billing suite before my change | executed-passed: Billing 42 of 42 |
| 16 new tests, `LE_TEST_PG` set, PostgreSQL 16 (private cluster, 127.0.0.1:54399) | executed-passed: 16 of 16 in `BillingPostgresTests` (10) and `BillingPostgresApiTests` (6) |
| Migration `InitialBilling` applied to an empty database; Down to 0 and Up again | executed-passed (function and trigger removed on Down, restored on Up) |
| Model vs migrations (same check as `has-pending-model-changes`, via the EF model differ; the `dotnet ef` tool is not installed here) | executed-passed: no pending changes; 1 migration applied; 0 foreign keys (ADR-0001) |
| Real column types | executed-passed: audit `Before`/`After` are `jsonb`, `ExpiresAt` is `timestamptz` |

## Cases (derived from F06-R1/R2/R8/R9 and ADR-0009), all executed-passed on PostgreSQL
| Area | Cases |
|---|---|
| Audit append-only | UPDATE and DELETE on `entitlement_audit` raise "append-only"; INSERT works |
| Check constraints | plan `Free`/`Gold`/`premium`, source `stripe`, status `paused`, actor `bot`, action `deleted` are all refused (SQLSTATE 23514) |
| Unique index | same (source, reference) twice refused (23505); same reference in another source and many NULL references allowed |
| Audit rows | grant, expiry change, revoke each write exactly one row with actor type/id, trimmed reason, before/after snapshot; no-op calls (same expiry, revoke twice, unknown id) write nothing; provider reference never appears in the audit |
| Reason rules | staff without reason, 501 characters, or plan Free: refused with nothing written; 500 characters accepted |
| Expiry boundary | effective 1 microsecond before `ExpiresAt`, not effective exactly at it or after; not effective before `StartsAt`; local-offset input stored as the same UTC instant |
| Concurrency | two staff revoking one row from two contexts: one wins, loser gets `DbUpdateConcurrencyException`, exactly one `revoked` audit row |
| Profile limit | 5 rounds of 10 parallel creates on a Free family: exactly 1 created, rest 409, never 500; 5 rounds of 12 parallel on a Family plan: created = stored, at most 4, rest 409, then 5th refused |
| Grant API (Admin) | grant 201 (Premium/Family), expiry change 200, revoke 200, repeat revoke `changed:false`; `/billing/entitlement` follows each step; 3 audit rows with reasons |
| Permissions | parent, Author, Reviewer, Publisher: 403; anonymous: 401, on grant, revoke and expiry; counts unchanged after all refusals |
| Not found / input | unknown family 404 (no rows written), unknown entitlement 404 on revoke and expiry; 9 invalid bodies 400 (no/blank/501-char reason, plan Free/Gold, past expiry, > 5 years, source `web`, no expiry) with nothing written; 5-year-minus-1-day expiry accepted |
| Time-based expiry | a row expiring in 3 s: plan `family` then `free` and `maxProfiles` 1 with no job and no other change |
| Premium gate, real Billing DB | published mk release: anonymous 401, free parent 403, granted family 200 with premium text, other family 403, anonymous release has no premium text; revoke closes the gate (403, no text); an expired row closes it |

## Defects and observations
| ID | Sev | Finding | Status |
|---|---|---|---|
| Q1 | Low | The append-only guard is a row-level `BEFORE UPDATE OR DELETE` trigger; `TRUNCATE billing.entitlement_audit` is not blocked (probed on PostgreSQL 16: rows gone). Only a role with TRUNCATE privilege can do it, so it is a hardening point. Fix: add a `BEFORE TRUNCATE` statement trigger and/or revoke UPDATE/DELETE/TRUNCATE from the app role in the deployment. | Fixed: migration `AddEntitlementAuditTruncateGuard` adds a statement-level `BEFORE TRUNCATE` trigger; covered by Postgres tests (revoking privileges from the app role stays a deployment task) |
| Q2 | Info | No CI job runs the Billing migration or trigger; the 16 new tests are skipped in CI. Recommend a PostgreSQL service container with `LE_TEST_PG` (same as F02 L5). | Open (CI change, out of scope) |
| Q3 | Info | .NET ticks are 100 ns, PostgreSQL stores microseconds, so a sub-microsecond `ExpiresAt` is rounded on write. Effect is under 1 microsecond; boundary tests use whole microseconds. | Documented |
| Q4 | Info | The Premium plan has a profile limit of 1, the same as Free (ADR-0009 accepted default); only Family raises it to 4. Matches the ADR; stated here so the product owner is not surprised. | Documented |

No Critical or High defect; no production code was changed.

## Not executed
- Payments, provider adapters, webhooks, refunds, receipts (R3-R7, R10, R11): deferred by scope.
- `dotnet ef migrations has-pending-model-changes` CLI (tool not installed; equivalent model-differ check used).
- Multi-instance or load tests; a deployed role/privilege setup (Q1 depends on it); Flutter app and CMS UI against the live API.
- Sub-microsecond expiry rounding; Editor-like roles beyond Author, Reviewer, Publisher (these are all staff roles that exist).

## How to rerun
Start a scratch PostgreSQL 16, then `LE_TEST_PG="Host=127.0.0.1;Port=<port>;Username=<user>;Database=postgres" dotnet test backend/tests/LittleExplorers.Billing.Tests --filter FullyQualifiedName~Postgres`. Databases named `le_f06_*` are created and dropped by the tests. Files: `backend/tests/LittleExplorers.Billing.Tests/PgSupport.cs`, `BillingPostgresTests.cs`, `BillingPostgresApiTests.cs`.
