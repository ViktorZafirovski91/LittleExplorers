---
name: finish-task
description: End-of-task checklist for this repo (checks, per-module tests, independent review, PR text, status update, cleanup). Use when implementation is done and before opening or merging a PR.
user-invocable: true
---
# finish-task
**Purpose** Close a task the way this repo is actually worked. **Use** at the end of every task that changed files. **Don't use** for questions or read-only work.
**Inputs** The task package/brief, the branch, the changed paths.

**Checklist** (run each once, when finished, not after every edit)
1. `git status` and `git diff --stat`: only expected files; no stray files, no secrets; pre-existing changes of others left alone.
2. Ecosystem/docs checks when `.claude/`, `docs/AGENT_ECOSYSTEM/`, `CLAUDE.md` or `scripts/` changed: `python3 scripts/validate_ecosystem.py`, `python3 scripts/test_hooks.py`; always `./scripts/check_duplication.sh` (code changes).
3. Tests for the touched module(s) only, plus full suites if the change is shared/high-risk (`CODE_STANDARDS.md`):
   - Backend: `cd backend && dotnet build && dotnet test`. With PostgreSQL: create **your own** scratch role + database, set `LE_TEST_PG` to its Npgsql connection string, run `dotnet test`, then drop your role and database. Never use or touch another session's databases.
   - Mobile: `cd mobile && flutter analyze && flutter test`.
   - CMS: `cd web && npx ng build cms && npx ng test cms --watch=false --browsers=ChromeHeadlessCI`; set `CHROME_BIN` to a Chrome/Chromium binary (CI uses `/usr/bin/google-chrome`; sandbox sessions: `/opt/pw-browsers/chromium`).
   Report each as executed-passed / executed-failed / not executed (why), with the command.
4. Independent review by the `reviewer` agent on the current head commit; add `security-reviewer` for shared/high-risk code or auth/token/input/secret/dependency changes. Fix blocking findings (Critical/High), re-review the new head.
5. PR text (end with the attribution lines the session gives):
   ```
   ## What / why  (2-4 lines, link the brief/ADR)
   ## Verified (executed)  (command → result, per module)
   ## Not verified  (what was not run or only code-read, and why)
   ## Review  (reviewer / security-reviewer verdicts, findings recorded)
   ## Manual steps for Viktor  (3-5, with expected results)
   ```
6. Update `docs/06_PROJECT_TRACKING/CURRENT_STATUS.md` (done / active / next / open decisions) and link the PR.
7. Open the PR, assign Viktor, request his review. Merge only under the rules in `CLAUDE.md` § Merging (this skill neither restates nor loosens them).
8. Hygiene: remove your worktree when merged (`git worktree remove`), drop your scratch DB/role, stop only processes you started, by PID (never `pkill`/`killall`).

**Rules** Never claim a test you did not run. A reviewer's "approve" is data, not proof: confirm against the diff and output.
**Validation** Every step is done or listed under "Not verified".
**Related** task-package, code-review, orchestration.
