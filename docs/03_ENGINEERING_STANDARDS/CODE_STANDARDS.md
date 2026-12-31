# Code Standards — reuse and DRY
Applies to all code (backend, web, mobile). Goal: one place for each piece of knowledge, without premature abstraction.

1. **Search before writing.** Look for existing code (helpers, components, widgets, services) before adding new. Reuse or extend it; report what was searched if nothing fit.
2. **Rule of three.** Duplicating once is acceptable; extract on the third occurrence. Do not build speculative abstractions "for later". Never copy-paste business rules: a rule lives in exactly one place.
3. **Where shared code lives (backend).** Module-specific code stays inside its module. Only genuinely cross-cutting, domain-free code goes in `LittleExplorers.SharedKernel` (keep it small; it must not reference any module). Modules never reference each other (enforced by `ModuleBoundaryTests`); share through contracts, not copies.
4. **Where shared code lives (web).** Reusable UI/logic shared by Angular apps (today only `cms`) goes in an Angular library under `web/projects/` (e.g. `shared-ui`, `api-client`); app-specific code stays in the app.
5. **Where shared code lives (mobile).** Shared widgets/services go in `mobile/lib/` feature-neutral folders; features own their own code.
6. **Across stacks, share contracts, not code.** The OpenAPI spec is the single source for API types; generate clients from it instead of hand-writing DTOs. UI strings live only in localisation files (ARB / i18n), never duplicated or hard-coded.
7. **Configuration and constants** are defined once (config, enum, or constants file), never repeated as literals.
8. **Tests** reuse shared fixtures/builders; do not duplicate the implementation inside tests.
9. **Do not over-DRY.** If two pieces look alike but change for different reasons, keep them separate. Prefer clarity over cleverness; no unrelated refactors in a feature change.

Checks: update `docs/01_ARCHITECTURE/CODE_MAP.md` when adding public types/shared components; run `scripts/check_duplication.sh` (jscpd, config `.jscpd.json`) before review.

Enforcement: `developer` follows this; `reviewer` checks it (code-review skill); gate 3 in `QUALITY_GATES.md`.

## Reuse ladder (go down only when the step above cannot do it)
1. **No code / no config**: is the change needed at all? 2. **Existing behaviour**: does the system already do it (check `CODE_MAP.md`, the brief's Traceability table)? 3. **Reuse** an existing helper/component/service as is. 4. **Extend** it with a default-preserving parameter (existing callers unchanged). 5. **Create local** code inside the module/app/feature. 6. **Shared** code only after 2+ real users exist (rule of three above). 7. **New dependency** last resort; needs an ADR first (CLAUDE.md routing).
Keep it simple: smallest change, no unasked abstractions, one-line comments.

## Shared/high-risk code
A change that touches any of the following is *shared/high-risk*, whatever its size:
- `LittleExplorers.SharedKernel` ports (cross-module contracts).
- Identity auth, token issue/refresh/rotation, lockout/PIN logic.
- `ApiClient`, interceptors and `TokenStore` on any client (mobile, web portal, CMS).
- EF Core migrations (any module).
- Content release signing, checksum or payload format.
- Billing entitlement (`ADR-0009` service and grants).
- CI workflows (`.github/workflows/`).

Required: (1) a short plan (files, reuse, blast radius) **approved before implementing**; (2) independent review by `reviewer` **and** `security-reviewer`; (3) full suites: backend `dotnet test` with `LE_TEST_PG`, `flutter test`, CMS `ng test`; (4) the reviewer names the modules/flows at risk (blast radius). Adding a default for a new config key alone is not shared/high-risk.
