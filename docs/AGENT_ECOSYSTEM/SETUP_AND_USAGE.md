# Setup and Usage
**Requirements:** Claude Code opened at the repository root; `python3` on PATH (hooks, validators); git.

**Setup:** commit this folder as-is. Claude Code loads `CLAUDE.md` and `.claude/` automatically; approve project hooks when prompted. Hooks run only with `CLAUDE_PROJECT_DIR` set by Claude Code. Review `.claude/settings.json` once.

**Daily use:** describe the task; the Orchestrator picks the workflow (CLAUDE.md routing table). You can force an agent: "use the planner agent to …". Expect: task package → agent report (≤ 25 lines) → independent qa/review → status update. Approve ADRs and requirements yourself (Draft → Approved).

**Check health:**
```bash
python3 scripts/validate_ecosystem.py
```
```bash
python3 scripts/test_hooks.py
```

**Agents (7):** planner, architect, developer, qa, reviewer, security-reviewer, explorer. Read-only: reviewer, security-reviewer, explorer. **Skills (6):** task-package, repo-exploration, code-review, agent-evaluation, finish-task (`/finish-task` at the end of a task), orchestration (before delegating several tasks). Shared/high-risk changes (definition in `docs/03_ENGINEERING_STANDARDS/CODE_STANDARDS.md`) need an approved plan, `reviewer` + `security-reviewer`, and full suites.

**Pending for you:** apply `PROPOSED_SETTINGS_AND_HOOKS.patch.md` (allow-list for read-only commands, `pkill`/`killall` block); agents cannot edit those files.

**Change the ecosystem:** add an agent/skill only with a stated purpose, run both scripts, then record before/after in `EVALUATION.md`. Hook/permission files are protected from agent edits by `guard_paths`; edit them yourself.
**If a hook blocks something legitimate:** read the message; run the command yourself or ask the agent to propose an alternative. Don't weaken the hook silently.
