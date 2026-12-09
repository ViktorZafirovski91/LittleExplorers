# Agent Ecosystem Architecture (Stage 1)

## Design principles
1. **Orchestrator, not super-developer.** The main session routes work, packages context, enforces gates, and verifies. It does not do specialist work that an agent should do.
2. **Context isolation.** Subagents get a focused *task package*, not the conversation or other agents' context.
3. **Single source of truth.** Requirements → feature briefs; decisions → ADRs; implementation → repo; progress → `CURRENT_STATUS.md`. Everything else links.
4. **Independent verification.** The developer never certifies its own work; `qa` and `reviewer` verify separately.
5. **Incremental generation, measured.** Add components in stages; keep one only if evaluation shows it helps (`EVALUATION.md`).
6. **Smallest workflow that fits the risk.** Trivial → direct; small → dev+qa+review; large → plan+architecture+approval first.

## Stage 1 components (what exists, why)
| Component | Purpose | Responsible for |
|---|---|---|
| `CLAUDE.md` | Orchestrator rules, SSOT map, routing, gates, safety (~1k tokens, always loaded) | Main Agent |
| `agents/planner` | Requirements → work packages + acceptance criteria | Planning (spec B) |
| `agents/architect` | Structural impact, trade-offs, ADRs, data/integration/security design | Architecture (A), data modelling (K) |
| `agents/developer` | Implement approved scope | Development (C) |
| `agents/qa` | Independent test design/execution, honest result buckets | Testing (E) |
| `agents/reviewer` | Read-only code/security/privacy/architecture review | Review (D), security review at Stage 1 (F) |
| `skills/task-package` | Handoff + report formats | Context isolation |
| `skills/repo-exploration` | Cheap, targeted code discovery | Token efficiency |
| `skills/code-review` | Review checklist + severity scale | Review quality |
| `skills/agent-evaluation` | Baseline-vs-ecosystem measurement | Evaluation |
| `hooks/*` | Block destructive commands and secret/config writes; scan written files for secrets; print compact state at session start | Deterministic safety, recovery |
| `scripts/validate_ecosystem.py`, `test_hooks.py` | Static validation + hook tests | Validation |
| `docs/*` | Briefs, ADRs, gates, status (see CLAUDE.md SSOT table) | Planning/continuity |

## Mapping of the spec's agents A–L (nothing dropped, nothing duplicated)
| Spec agent | Stage 1 home | Becomes its own agent when… |
|---|---|---|
| A Architect | `architect` | — |
| B Planner | `planner` | — |
| C Developer | `developer` | Frontend/backend context sizes justify isolation (Stage 3) |
| D Code Review | `reviewer` | — |
| E Testing/QA | `qa` | — |
| F Security | `reviewer` checklist + `architect` | Real auth/payments code exists, or review findings repeatedly miss security issues (Stage 2) |
| G Logging/Observability | architect decisions + review checklist | Logging standards doc written at Stage 2 (before first service code) |
| H Documentation | Orchestrator + each agent updates its own brief | Doc drift observed (Stage 3) |
| I Performance | review checklist | A measured performance problem exists |
| J DevOps | not needed yet (no pipeline) | CI/CD work begins (Stage 3) |
| K Database | `architect` (design), `developer` (migrations) | Schema/migration volume grows |
| L Research | Orchestrator via `repo-exploration`; ad-hoc `Explore` agent | Repeated heavy investigations |

## Context layers and budgets
| Layer | Content | Loaded |
|---|---|---|
| 1 Global | `CLAUDE.md` | Always (~1k tokens; validator warns > 2.5k) |
| 2 Agent | its `.md` file | On delegation (~0.5k) |
| 3 Skills | `SKILL.md` | Only when triggered |
| 4 Master Brief | `PROJECT_MASTER_BRIEF.md` | Orchestrator when needed; agents get a 3–5 fact summary |
| 5 Feature brief | one feature only | Planner/architect; others get package excerpts |
| 6 Task context | files + criteria in the package | Per task |
Guidance (adjust after measuring, not hard caps): task package ≤ 40 lines; agent report ≤ 25 lines; explore with search + line ranges; escalate to full-file reads only with a stated reason. Measure: context per task, invocations, repeated reads, rework (see EVALUATION).

## Safety and permissions (Stage 1)
- Tool allowlists per agent: `reviewer` has no Edit/Write; planner/architect have Write/Edit but are instructed to touch docs only; `developer`/`qa` have Bash.
- Hooks (python3): `guard_bash` (force push, hard reset, clean -f, broad rm -rf, destructive SQL, `--no-verify`, curl|sh), `guard_paths` (.env, keys, .git, ecosystem config), `scan_secrets` (post-write scan, never echoes the value), `session_context` (status + git summary). Logs: `.claude/logs/hooks.log` (git-ignored).
- `settings.json` permissions: **ask** before commit/push/merge/rebase; **deny** reading env/key files.
- Known limits: tool allowlists cannot restrict *paths*, so docs-only writers rely on instruction + review; hooks need `python3` on PATH (on Windows use `py`/Git Bash, or edit commands).

## Staged roadmap (each stage gated by evaluation)
| Stage | Adds | Trigger / gate |
|---|---|---|
| 1 (this) | Core above | Validation pass + 3 baseline-vs-ecosystem runs |
| 2 | `security` agent, logging/observability standards, `.claude/rules/` path-scoped stack rules (dotnet/flutter/angular/postgres), testing & secure-coding skills, test hooks (format/lint check mode) | First real service code; Stage 1 evaluation shows benefit |
| 3 | `docs` agent, `devops` agent, performance & database skills, release gates | CI/CD starts; doc drift or perf issues observed |
| 4 | Parallel execution playbook, API/mobile specialisations | Multiple features in flight |
Spec items intentionally deferred (not forgotten): Stage 2–4 above; unused templates (testing brief, security checklist) are created when first needed, to avoid empty docs.
