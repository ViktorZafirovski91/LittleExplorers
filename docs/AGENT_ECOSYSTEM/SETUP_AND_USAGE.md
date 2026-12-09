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

**Change the ecosystem:** add an agent/skill only with a stated purpose, run both scripts, then record before/after in `EVALUATION.md`. Hook/permission files are protected from agent edits by `guard_paths`; edit them yourself.
**If a hook blocks something legitimate:** read the message; run the command yourself or ask the agent to propose an alternative. Don't weaken the hook silently.
