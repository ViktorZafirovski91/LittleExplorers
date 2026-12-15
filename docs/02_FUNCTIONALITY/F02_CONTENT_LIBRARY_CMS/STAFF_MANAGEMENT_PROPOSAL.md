# F02 CMS staff management: proposal (Draft, for Viktor)

Status: **Proposal, nothing approved, no code.** Closes the gap named in `docs/06_PROJECT_TRACKING/CURRENT_STATUS.md` (Known issues: "Role removal stays valid until token expiry; no staff list/disable endpoint") and in [ADR-0004](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0004-f02-content-model-and-release.md) "Known limits". Auth model: [ADR-0003](../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0003-f01-identity-and-family-model.md) (15-minute access token, 30-day refresh token, accepted 15-minute window).

## 1. Current behaviour (verified in code)
- Only one staff endpoint exists: `POST /api/v1/admin/staff` (Admin only), `backend/src/LittleExplorers.Modules.Identity/Endpoints/AdminEndpoints.cs`. No list, no role change, no disable, no delete.
- Staff are `FamilyAccount` rows with Identity roles Author/Reviewer/Publisher/Admin (`SharedKernel/Staff.cs`). The first Admin comes from config (`Identity/Services/Staff.cs`, `StaffBootstrapper`).
- Access token is the ASP.NET bearer token, 15 min (`IdentityModule.cs:41-43`); roles are claims inside it and no per-request stamp or lockout check is done, so a removed role or disabled account works until expiry.
- Refresh (`AuthEndpoints.cs:116-124`) validates the security stamp and rebuilds the principal from the database, so role changes apply at the next refresh, and a stamp change blocks refresh. `ValidateSecurityStampAsync` does not check lockout (to be confirmed in a test).
- Lockout (5 failures, 15 min) exists (`IdentityModule.cs:54-56`); `AnotherReviewerExistsAsync` already ignores locked-out reviewers.
- CMS: `/admin` page (`web/projects/cms/src/app/app.routes.ts:19`, `pages/admin.component.ts`) only creates accounts.
- Audit precedent: Content keeps actor + timestamp history (ADR-0004); Billing grants record actor and reason (`Billing/Services/EntitlementChanges.cs`). Identity has no staff audit.

So the real exposure is at most 15 minutes per access token, **plus** up to 30 days for a refresh token of a disabled account unless its stamp is changed.

## 2. Options
**(a) Staff list.** A1 `GET /admin/staff` returning id, email, roles, status (active/disabled), createdAt, lastRoleChange; paged, Admin only. A2 do nothing (Admin uses the database). Recommend A1; no child or family data, no password/PIN fields; exclude parents (list only users holding a staff role).

**(b) Disable an account.** B1 reversible disable: set lockout end to a far-future date (Identity's own mechanism, already respected by login and by `AnotherReviewerExistsAsync`), plus update the security stamp; roles kept so re-enabling restores them. B2 own `IsDisabled` column (migration, duplicates lockout). B3 delete the account (loses attribution in revision history; rejected, history must keep actors). Also: change roles (`PUT /admin/staff/{id}/roles`) with the same stamp update. Guard: an Admin cannot disable or demote themselves, and the last active Admin cannot be removed.

**(c) Make removal effective before token expiry.**
| Option | Effect | Cost |
|---|---|---|
| C1 Do nothing, document the 15 min window (today) | up to 15 min | none; refresh already safe once the stamp changes |
| C2 Stamp check on bearer validation (`OnMessageReceived/OnTokenValidated`-style hook comparing a stamp claim with the database) | immediate | one indexed read per staff request; apply to staff roles only so parent/child traffic is unaffected |
| C3 Shorter access token (e.g. 5 min) | up to 5 min | more refresh traffic for all clients including mobile; changes ADR-0003 |
| C4 Deny-list of user ids (in memory/table) | immediate | new state to expire and sync; more moving parts than C2 |

## 3. Recommendation
A1 + B1 + role-change endpoint, with C1 plus stamp update on every disable/role change (so refresh is blocked) as slice 1, and C2 limited to requests carrying a staff role as slice 2 if Viktor wants "immediate". C3 and C4 rejected (global cost / extra state). Lowest-complexity path; uses existing Identity features only.

## 4. Privacy and audit
Staff are adults; data is email and roles only (already stored). Do not log emails or passwords in application logs; log the user id. Add an append-only `staff_audit` table in Identity (actor id, target id, action: created/roles_changed/disabled/enabled, old/new roles, timestamp; no free text) written in the same transaction as the change, readable by Admin. Content history keeps referencing the user id, so disabling never rewrites past revisions.

## 5. Slices
1. Identity: list endpoint + audit table/migration + audit on existing create. 
2. Disable/enable + role change + stamp update + last-Admin/self guards.
3. CMS: staff list page with disable/enable and role editing on the `/admin` area.
4. (Optional) C2 per-request stamp check for staff roles.

## 6. Tests
Backend (SQLite factory as in `Identity.Tests/F01Tests.cs`): list excludes parents and hides hashes; non-Admin gets 403; disable blocks login, blocks refresh, and a token issued before disable is rejected after slice 4 (and accepted-until-expiry before it, documented); re-enable restores roles; self-disable and last-Admin removal refused (409); audit row per action, same transaction; disabled reviewer does not count for `AnotherReviewerExistsAsync`; history of a disabled author remains readable. CMS: list render, role form, error states, guard. Run once on PostgreSQL for the migration.

## 7. Acceptance criteria
- Admin can list staff and see roles and status; nobody else can.
- Admin can disable/enable and change roles; the user cannot refresh or log in once disabled; the 15-minute residual (or none with slice 4) is stated in the ADR-0004 known limits and CURRENT_STATUS.
- Last active Admin and self-lockout are impossible.
- Every change has an audit row with actor, target, time; no passwords or free text stored.
- Existing F01/F02 tests stay green; tests reported as executed-passed only when run.

## 8. Open questions for Viktor (not decided here)
1. Is the 15-minute residual acceptable (C1), or do you want immediate effect (C2)? Recommend C1 first, C2 only if staff grows beyond the founding team.
2. Disable = reversible lockout (B1) and never delete staff? Recommend yes.
3. May an Admin demote another Admin? Recommend yes, with the last-Admin guard.
4. Audit retention for `staff_audit`: recommend keep for the life of the account plus 12 months, matching the note-retention precedent.
5. If C2 or C3 is chosen, ADR-0003's accepted window changes, so a new ADR (Proposed) is needed before code.
