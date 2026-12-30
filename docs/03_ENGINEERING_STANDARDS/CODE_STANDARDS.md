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
