---
name: task-package
description: Format for handing work to a subagent (focused task package) and for the report it returns. Use whenever delegating or reporting.
---
# task-package
**Purpose** Give each agent the smallest sufficient context; keep reports compact and comparable.
**Use** Every delegation and every agent report. **Don't use** for direct, trivial edits.
**Inputs** Task intent, relevant brief paths, file paths.

## Task package (Orchestrator → agent) — ≤ 40 lines
```
TASK ID: T-YYYYMMDD-nn        AGENT: <name>
OBJECTIVE: one sentence
SCOPE (files/modules allowed): ...
OUT OF SCOPE: ...
CONTEXT: links to briefs/ADRs (paths + the 3-5 facts that matter; no pasted docs)
CONSTRAINTS: conventions, security/privacy, no-new-deps, etc.
ACCEPTANCE CRITERIA: observable, testable list
SHARED-CODE: yes/no (shared/high-risk per CODE_STANDARDS.md; yes → plan checkpoint, reviewer + security-reviewer, full suites)
DEPENDENCIES / PRIOR RESULTS: compact summaries only
KNOWN RISKS / OPEN QUESTIONS:
EXPECTED OUTPUT: files and/or report
```
## Report (agent → Orchestrator) — ≤ 25 lines
```
TASK ID / AGENT / STATUS (done | ready-for-verification | blocked | needs-decision)
WORK COMPLETED:        FILES MODIFIED:
FINDINGS (facts):      ASSUMPTIONS:      RECOMMENDATIONS:
DECISIONS / DEVIATIONS: RISKS:
TESTS: executed-passed / executed-failed / not executed (+ commands)
NOT CHECKED: what you could not verify (runtime, device, other browsers, backend)
MANUAL CHECK STEPS: 3-5 steps for Viktor to try, each with expected result (developer)
DOCS UPDATED:          BLOCKERS:        NEXT STEP:
```
**Rules** Separate fact / assumption / recommendation. Never include the full brief or reasoning narrative. Developer status is never "verified".
**Validation** Does the package let the agent start without asking? Does it exclude unrelated context?
**Related** code-review, repo-exploration.
