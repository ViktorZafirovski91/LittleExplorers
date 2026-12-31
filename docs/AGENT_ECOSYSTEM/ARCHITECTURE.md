# Agent Ecosystem Architecture (Stage 1, updated after the APS review)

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
| `CLAUDE.md` | Orchestrator rules, SSOT map, routing, gates, safety (~1.8k tokens, always loaded; validator warns > 2.5k) | Main Agent |
| `agents/planner` | Requirements → work packages + acceptance criteria | Planning (spec B) |
| `agents/architect` | Structural impact, trade-offs, ADRs, data/integration/security design | Architecture (A), data modelling (K) |
| `agents/developer` | Implement approved scope | Development (C) |
| `agents/qa` | Independent test design/execution, honest result buckets | Testing (E) |
| `agents/reviewer` | Read-only code/privacy/architecture review; report ends with Looks good / Not checked; blast-radius check for shared code | Review (D) |
| `agents/security-reviewer` | Read-only security review with attacker scenarios, labelled findings, known pre-existing issues, "Not verified" | Security (F), pulled forward for shared/high-risk code |
| `agents/explorer` | Read-only where/how navigator returning file:line call chains | Research (L) |
| `skills/task-package` | Handoff + report formats | Context isolation |
| `skills/repo-exploration` | Cheap, targeted code discovery | Token efficiency |
| `skills/code-review` | Review checklist + severity scale | Review quality |
| `skills/agent-evaluation` | Baseline-vs-ecosystem measurement | Evaluation |
| `skills/finish-task` | End-of-task checklist (checks, per-module tests, review, PR text, status, hygiene); user-invocable | Consistent closure |
| `skills/orchestration` | Briefs, parallel agents in own worktrees, scratch DBs, process hygiene, verify agent reports | Safe multi-agent work |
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
| F Security | `security-reviewer` (+ `reviewer` checklist, `architect`) | — (real auth/payments code now exists) |
| G Logging/Observability | architect decisions + review checklist | Logging standards doc written at Stage 2 (before first service code) |
| H Documentation | Orchestrator + each agent updates its own brief | Doc drift observed (Stage 3) |
| I Performance | review checklist | A measured performance problem exists |
| J DevOps | not needed yet (no pipeline) | CI/CD work begins (Stage 3) |
| K Database | `architect` (design), `developer` (migrations) | Schema/migration volume grows |
| L Research | `explorer` agent / `repo-exploration` skill | Repeated heavy investigations |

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
- Tool allowlists per agent: `reviewer`, `security-reviewer` and `explorer` have no Edit/Write (enforced by `validate_ecosystem.py`); planner/architect have Write/Edit but are instructed to touch docs only; `developer`/`qa` have Bash.
- Hooks (python3): `guard_bash` (force push, hard reset, clean -f, broad rm -rf, destructive SQL, `--no-verify`, curl|sh), `guard_paths` (.env, keys, .git, ecosystem config), `scan_secrets` (post-write scan, never echoes the value), `session_context` (status + git summary). Logs: `.claude/logs/hooks.log` (git-ignored).
- `settings.json` permissions: **ask** before commit/push/merge/rebase; **deny** reading env/key files.
- Known limits: tool allowlists cannot restrict *paths*, so docs-only writers rely on instruction + review; hooks need `python3` on PATH (on Windows use `py`/Git Bash, or edit commands).

## Review of an external setup (APS WebApp, Angular) — what was adopted and what not
Reference ideas only; nothing copied verbatim, no stack specifics (Angular/DevExtreme/CRLF/ticket format).
| Adopted (adapted) | Where | Why |
|---|---|---|
| "Keep it simple" as first rule | `CLAUDE.md`, every agent | Cuts unasked abstractions and diff noise |
| Size table + shared/high-risk definition with plan checkpoint, extra review, full suites | `CLAUDE.md` (pointer), `CODE_STANDARDS.md` | Risk-based effort; the list names this repo's real hot spots |
| Reuse ladder | `CODE_STANDARDS.md` | "No code" and "extend with default" were missing |
| `explorer`, `security-reviewer` agents | `.claude/agents/` | Cheap navigation; security depth beyond the generic reviewer |
| Reviewer "Looks good / Not checked", blast radius; developer plan checkpoint, self-review, manual steps | agents | Honest scope of review; faster human verification |
| `finish-task`, `orchestration` skills; SHARED-CODE / NOT CHECKED / MANUAL STEPS in task-package | skills | Matches how this repo is worked (worktrees, PRs, scratch Postgres) |
| Frontmatter `color:` and `skills:`; validator checks skills exist and read-only agents | agents, `validate_ecosystem.py` | Catches drift; `model` deliberately left unset |
| **Not adopted** | | |
| "Never commit/push", "no worktrees", "tell me to continue in a new chat" | — | Conflict with PR-when-done, merge rules, worktree practice here |
| CRLF, DevExtreme, Angular-specific checks, ticket-id commit format | — | Not this project |
Unverified: whether the runtime honours `skills:` / `color:` / `user-invocable:` frontmatter (the validator only checks they are consistent). Proposed `settings.json`/hook changes (read-only allow-list, `pkill`/`killall` block) are in `PROPOSED_SETTINGS_AND_HOOKS.patch.md`; the user applies them because `guard_paths` protects those files.

## Staged roadmap (each stage gated by evaluation)
| Stage | Adds | Trigger / gate |
|---|---|---|
| 1 (this) | Core above | Validation pass + 3 baseline-vs-ecosystem runs |
| 2 | (`security-reviewer` now exists), logging/observability standards, `.claude/rules/` path-scoped stack rules (dotnet/flutter/angular/postgres), testing & secure-coding skills, test hooks (format/lint check mode) | First real service code; Stage 1 evaluation shows benefit |
| 3 | `docs` agent, `devops` agent, performance & database skills, release gates | CI/CD starts; doc drift or perf issues observed |
| 4 | Parallel execution playbook, API/mobile specialisations | Multiple features in flight |
Spec items intentionally deferred (not forgotten): Stage 2–4 above; unused templates (testing brief, security checklist) are created when first needed, to avoid empty docs.
