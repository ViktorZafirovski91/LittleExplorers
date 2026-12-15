# Quality Gates
A significant change is complete only when applicable gates pass. Waiving a gate needs explicit user approval and a note in CURRENT_STATUS.
1. **Requirements** — scope understood, requirements Approved, acceptance criteria testable, dependencies known.
2. **Architecture** (if structural/data/security) — reviewed by `architect`; decisions in ADRs; data ownership and security/privacy implications stated.
3. **Implementation** — approved scope only; conventions followed (incl. `CODE_STANDARDS.md`: reuse/DRY); errors handled; no unrelated changes.
4. **Testing** — `qa` executed relevant tests (results in four buckets); failures fixed or explicitly documented.
5. **Review** — `reviewer` (independent of the author) verdict; Critical/High resolved; security/privacy checked.
6. **Documentation** — affected brief/ADR/architecture/status updated (single source of truth).
7. **Completion** — Orchestrator verifies each acceptance criterion against the real diff and test output; limitations listed.

Checklists for gates 3-7 (security, child privacy, slice-done and release): `../05_QUALITY/README.md`.
