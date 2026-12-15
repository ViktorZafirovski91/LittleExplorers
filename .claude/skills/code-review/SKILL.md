---
name: code-review
description: Procedure and severity scale for independent code review incl. security and child-data privacy. Used by the reviewer agent.
---
# code-review
**Purpose** Consistent, evidence-based review. **Use** after implementation + tests. **Don't use** to rewrite code (reviewer is read-only).
**Inputs** Diff range, acceptance criteria, brief/ADR references.

**Procedure** 1 Read criteria. 2 `git diff <range>`; list changed files. 3 For each file check the list below. 4 Verify tests exist for new behaviour and exercise failure paths. 5 Write findings; verdict.
**Checklist** (also apply the relevant sections of `docs/05_QUALITY/SECURITY_CHECKLIST.md` and `CHILD_PRIVACY_CHECKLIST.md`) Correctness vs criteria · edge/boundary cases · error handling (no swallowed exceptions, no duplicate logging per layer) · authn/authz on every protected path (server-side) · input validation · injection/XSS · secrets in code/config/logs · child privacy (no names/free text/location in logs or analytics; parent-gated purchases) · dependency additions justified · concurrency/idempotency (payments, sync) · performance hot spots (N+1, unbounded lists) · convention and ADR compliance · unnecessary complexity · duplicated or reinvented code vs `CODE_STANDARDS.md` (and premature abstraction) · unrelated changes · docs impact.
**Severity** Critical: data loss, security breach, wrong money/entitlement. High: likely functional bug or privacy leak. Medium: maintainability/edge case. Low: minor.
**Finding format** `file:line | severity | problem | impact | fix`.
**Verdict** Request changes if any Critical/High open.
**Validation** Each finding has evidence; no finding is only a preference.
**Related** task-package.
