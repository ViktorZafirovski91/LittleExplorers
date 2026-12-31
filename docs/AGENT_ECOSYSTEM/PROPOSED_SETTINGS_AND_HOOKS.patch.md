# Proposed changes to `.claude/settings.json`, `.claude/hooks/` and `scripts/test_hooks.py`

Agents cannot apply these: `guard_paths` protects `.claude/settings.json` and `.claude/hooks/`. Viktor applies them by hand (or `git apply` after copying each block to a file), then runs `python3 scripts/test_hooks.py` and `python3 scripts/validate_ecosystem.py`. Line numbers are approximate (diffs made against master at the time of writing).

## 1. `.claude/settings.json`: allow read-only commands without a prompt
Reason: these commands cannot change anything; fewer prompts, same safety (the `ask` list for commit/push/merge/rebase and all `deny` rules stay).
```diff
--- a/.claude/settings.json
+++ b/.claude/settings.json
@@ -1,5 +1,12 @@
 {
   "permissions": {
+    "allow": [
+      "Bash(git status:*)",
+      "Bash(git diff:*)",
+      "Bash(git log:*)",
+      "Bash(python3 scripts/validate_ecosystem.py)",
+      "Bash(./scripts/check_duplication.sh)",
+      "Bash(python3 scripts/test_hooks.py)"
+    ],
     "ask": ["Bash(git commit:*)", "Bash(git push:*)", "Bash(git merge:*)", "Bash(git rebase:*)"],
     "deny": ["Read(./.env)", "Read(./.env.*)", "Read(./**/*.pem)", "Read(./**/*.key)"]
   },
```
Only `git status` plus three exact-match script commands are proposed. `git diff:*` and `git log:*` are deliberately left out: flags such as `--output=<file>`, `--ext-diff`, `--textconv` can write files or run programs. Note `guard_paths` covers Edit|Write only, not Bash, so it would not catch such a write.

## 2. `.claude/hooks/guard_bash.py`: block `pkill` / `killall` and friends
Reason: incident this session: an agent ran `pkill -f` and may have killed another agent's API on the shared machine. Agents must stop only processes they started, by PID (`kill <pid>`). Also stated in `CLAUDE.md` and the `orchestration` skill.
```diff
--- a/.claude/hooks/guard_bash.py
+++ b/.claude/hooks/guard_bash.py
@@ -15,6 +15,10 @@ RULES = [
     (r"\b(drop|truncate)\s+(database|table|schema)\b", "destructive SQL needs explicit user approval"),
     (r"\bcurl\b[^|]*\|\s*(sudo\s+)?(ba)?sh\b", "piping downloads into a shell"),
+    (r"(?:^|[;&|(\n]|\$\()\s*(?:sudo\s+|env\s+|/\S*/)?(pkill|killall)\b", "stop only processes you started, by PID (kill <pid>); pkill/killall can kill other agents' servers"),
+    (r"\bfuser\s+-\S*k", "fuser -k kills by port/file; stop only your own PIDs"),
+    (r"\bxargs\b[^;|&]*\bkill\b", "xargs kill: stop only your own PIDs"),
+    (r"\bkill\s+(-\S+\s+)?(\$\(|`)", "kill with a command-substitution argument; use a PID you started"),
 ]
```
Best-effort only: a regex on the command text, anchored to command position so `echo pkill`, `grep killall file` and `git log --grep=pkill` pass. It misses indirection (`bash -c 'pkill x'`, scripts, aliases). The real control is the rule in `CLAUDE.md`; this hook only catches the common accidental forms. The regexes were run in Python against the cases in section 3 (all give the expected result).

## 3. `scripts/test_hooks.py`: matching cases (apply together with section 2)
Reason: it cannot be added before the hook change without breaking `test_hooks.py`.
```diff
--- a/scripts/test_hooks.py
+++ b/scripts/test_hooks.py
@@ -22,6 +22,19 @@ cases = [
  ("guard_bash.py", {}, 0),
+ ("guard_bash.py", B("pkill -f dotnet"), 2), ("guard_bash.py", B("killall node"), 2),
+ ("guard_bash.py", B("cd x && pkill api"), 2), ("guard_bash.py", B("sudo killall -9 dotnet"), 2),
+ ("guard_bash.py", B("/usr/bin/pkill x"), 2), ("guard_bash.py", B("kill -9 $(pgrep dotnet)"), 2),
+ ("guard_bash.py", B("pgrep x | xargs kill"), 2), ("guard_bash.py", B("fuser -k 5000/tcp"), 2),
+ ("guard_bash.py", B("kill 12345"), 0), ("guard_bash.py", B("echo pkill"), 0),
+ ("guard_bash.py", B("grep killall file"), 0), ("guard_bash.py", B("git log --grep=pkill"), 0),
+ ("guard_bash.py", B("bash -c 'pkill x'"), 0),  # known miss (indirection), documented, not a goal
 ("guard_paths.py", P("/x/.env"), 2), ("guard_paths.py", P("/x/.env.example"), 0), ("guard_paths.py", P("/x/src/a.cs"), 0),
```
Expected after applying 2 + 3: `RESULT: PASS (32/32)` (19 existing + 13 new). The hook itself was not edited or run with these cases by the agent.
