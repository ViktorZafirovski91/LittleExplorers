# Decision paper F01-D6 / D7: export and purge completeness; parent gate on profile changes
Status: **Decided in part (Viktor, 2026-12-30): D7 option A, D6a option A. D6b (billing rows and the purge) is NOT decided: pending legal advice.** Implemented in the F01 D6/D7 change (export port `IProfileDataExporter`; `requireParentGate`). Behaviour for Billing is unchanged. Decider: Viktor (D6b also needs legal advice). Date: 2026-12-30. Source: [QA_REPORT_F01.md](../../02_FUNCTIONALITY/F01_ACCOUNTS_PROFILES/QA_REPORT_F01.md) D6 and D7. The option tables below are kept as written. Related: [F01 brief](../../02_FUNCTIONALITY/F01_ACCOUNTS_PROFILES/FEATURE_MASTER_BRIEF.md) R5/R6, [CHILD_PRIVACY_CHECKLIST](../../05_QUALITY/CHILD_PRIVACY_CHECKLIST.md) §3-4, [ADR-0003](../ARCHITECTURE_DECISIONS/ADR-0003-f01-identity-and-family-model.md), [ADR-0009](../ARCHITECTURE_DECISIONS/ADR-0009-f06-entitlement-service.md).

## D6a. Export omits Learning data
Today `GET /family/export` returns account (email, created), profiles and consents only. Per-profile Learning data (progress, favourites, quiz events) is not included, although the checklist says the export includes new data. Profile delete and the 30-day purge **do** erase it (`IProfileDataEraser`), so only the export is incomplete.

| Option | What | Cost | Risk |
|---|---|---|---|
| A. Add an export port (recommended) | `IProfileDataExporter` in SharedKernel, implemented by Learning; Identity merges the result under each profile | about 1-1.5 days incl. tests; export grows (cap or stream if large) | Low; same pattern as the eraser |
| B. Document the gap | State in the privacy text that the export covers account data only | 0.5 day (text; needs legal wording) | Weak for a children's product; access-right requests could not be met |
| C. Separate "learning data" download | Second endpoint | about 1.5 days | Two files for the parent to find |

## D6b. Billing rows survive the purge
After the purge, `billing.entitlement` and `billing.entitlement_audit` rows for the purged `FamilyId` remain (the audit holds a staff free-text reason). No family-level eraser exists.

| Option | What | Cost | Risk |
|---|---|---|---|
| A. Keep, document as retention (needs legal) | Accounting/audit retention for N years; strip free text and keep only ids and dates | 0.5 day + legal | Acceptable only if the law supports the period; the id is a pseudonym once the account is gone |
| B. Erase on purge (recommended unless legal says keep) | `IFamilyDataEraser` port, Billing deletes rows (or anonymises the audit reason) in the purge transaction | about 1 day incl. tests | Payment records, once F06 stores invoices, may have to be kept: then combine with A for those rows only |

## D7. Profile add / edit / delete is not behind the parent gate on mobile
**Verified by code reading and by a widget test** (`mobile/test/features/accounts_flow_test.dart`, "D7: with a PIN set, ..."): with a parent PIN set, Settings and Dashboard ask for the PIN, but the add button, the edit icon (which includes the age band) and delete (a confirm dialog only) open directly. The gate is therefore really missing for these actions. The brief says the age band is changeable by the parent only and CHILD_PRIVACY §3 says a child cannot change the age band or delete a profile. The server does not enforce the gate either (ADR-0003: gate is client state). The portal is unaffected (children do not use it).

| Option | What | Cost | Risk |
|---|---|---|---|
| A. Gate on the client (recommended) | `showParentGate` before add, edit and delete (reuse `pinEnsured`: once verified in a session the gate does not repeat); flip the D7 test | about 0.5 day | A child with the unlocked device can still call the API; same as today for the rest of the gate |
| B. Gate only edit-age-band and delete | Add stays open | 0.25 day | Add can use up the plan limit |
| C. Amend the rule | The signed-in app is a parent device; children only use child mode | 0 (docs) | Contradicts the brief and the checklist; a child in parent mode can delete a profile and its learning data |
| D. Server-enforced gate | Short-lived "gate token" from `/pin/verify`, required on profile writes | about 2 days | New concept; more moving parts; only worth it if the threat is a hostile client, which ADR-0003 excluded |

## What it blocks
- D6a/D6b: F01 acceptance 6 ("export returns the family's data, deletion removes it") cannot be marked Done; a privacy-policy statement about export and retention; launch with real users.
- D7: F01 acceptance 5 and CHILD_PRIVACY §3 for the mobile app; the device test plan for the parent gate.

## Decisions recorded (2026-12-30)
- **D6a: A.** Learning exports its data through `IProfileDataExporter`; Identity merges it under each profile. Cap per list (default 5000, `Learning:ExportMaxRowsPerList`), per-list `ProgressTruncated`/`FavoritesTruncated`/`EventsTruncated` flags (`Truncated` is their OR).
- **D6b: open.** Waits for legal advice on retention. No code change; the Billing rows still survive the purge.
- **D7: A.** Client gate before add, edit (profiles screen and dashboard pencil) and delete, once per session. Detail: nothing is asked while the family has no PIN yet (a PIN is still forced for Settings and child mode); if the account status cannot be read the gate asks.

## What we needed from Viktor
D6a: A, B or C. D6b: A or B, after legal advice on retention. D7: A, B, C or D. With the recommendations (D6a A, D6b B, D7 A) the total is about 2.5-3 days of `developer` work, no new decisions needed afterwards.

**Unverified external facts:** any legal retention period or access-right wording is not stated here; it comes from legal advice, not from this paper.
